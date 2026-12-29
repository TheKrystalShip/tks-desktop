using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

using TheKrystalShip.Desktop.Captures;
using TheKrystalShip.Desktop.Clipboards;
using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Windows;

/// <summary>The desktop of the signed-in session, in physical pixels.</summary>
[SupportedOSPlatform("windows10.0.19041")]
public sealed unsafe class WindowsDesktop : IDesktop, IDisposable
{
    private static readonly HashSet<string> ShellClasses = new(StringComparer.Ordinal) { "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd" };

    private static readonly uint Mine = (uint)Environment.ProcessId;
    private static readonly uint MyIntegrity = IntegrityOf(Native.GetCurrentProcess()) ?? 0;

    private readonly Keyboard _keyboard = new();
    private readonly Automation _automation = new();

    /// <summary>Has Windows give this process every size and place in the pixels of the screen, whatever a monitor's scale.</summary>
    static WindowsDesktop() => Native.SetProcessDpiAwarenessContext(-4);

    // ---- monitors ------------------------------------------------------------------------------

    public IReadOnlyList<MonitorInfo> Monitors()
    {
        var handles = new List<nint>();
        var pinned = GCHandle.Alloc(handles);
        try
        {
            Native.EnumDisplayMonitors(0, 0, &Collect, GCHandle.ToIntPtr(pinned));
        }
        finally
        {
            pinned.Free();
        }

        var found = new List<(Area Bounds, Area Room, bool Primary, double Scale)>();
        foreach (var handle in handles)
        {
            var info = new Native.MonitorData { Bytes = (uint)sizeof(Native.MonitorData) };
            if (Native.GetMonitorInfoW(handle, ref info) == 0)
                continue;
            var scale = Native.GetDpiForMonitor(handle, 0, out var dpi, out _) == 0 ? dpi / 96.0 : 1;
            found.Add((AreaOf(info.Monitor), AreaOf(info.Work), (info.Flags & 1) != 0, scale));
        }

        if (found.Count == 0)
            throw new InvalidOperationException("This session has no monitor.");
        return [.. found.OrderByDescending(m => m.Primary).ThenBy(m => m.Bounds.X).ThenBy(m => m.Bounds.Y)
            .Select((m, i) => new MonitorInfo(i + 1, m.Bounds, m.Primary, m.Scale) { Room = m.Room })];
    }

    [UnmanagedCallersOnly]
    private static int Collect(nint monitor, nint dc, Native.Rect* bounds, nint data)
    {
        ((List<nint>)GCHandle.FromIntPtr(data).Target!).Add(monitor);
        return 1;
    }

    private static Area AreaOf(Native.Rect r) => new(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);

    // ---- windows -------------------------------------------------------------------------------

    public WindowInfo? Focused() => Native.GetForegroundWindow() is var window and not 0 ? Describe(window) : null;

    public WindowInfo? At(int x, int y) =>
        Native.WindowFromPoint(new Native.Point { X = x, Y = y }) is var window and not 0 ? Describe(Native.GetAncestor(window, 2)) : null;

    public IReadOnlyList<WindowInfo> Windows() =>
        [.. TopLevel().Where(w => (ExtendedStyle(w) & ToolWindow) == 0 && Native.GetWindowTextLengthW(w) > 0).Select(Describe).Where(w => !w.Shell)];

    private readonly Lock _gate = new();
    private readonly WindowSignals _signals = new();
    private WindowWatch? _watch;

    public WindowSignals? Signals
    {
        get
        {
            lock (_gate)
                _watch ??= new WindowWatch(_signals);
            return _signals;
        }
    }

    // Menus and lists stand before their window, belong to its program, and have no title bar.
    public IReadOnlyList<Area> Popups(WindowInfo window) => [.. PopupsOf(window).Select(BoundsOf)];

    public IReadOnlyList<ControlInfo> Controls(WindowInfo window) => _automation.Read([.. PopupsOf(window), window.Id], BoundsOf);

    public IReadOnlyList<ShapeInfo> Shapes(WindowInfo window) => _automation.Shapes(window.Id);

    public IReadOnlyList<ScrollPart> Scrolling(WindowInfo window) => _automation.Scrolling([.. PopupsOf(window), window.Id]);

    public string? Selected(WindowInfo window) => _automation.SelectedText(window.Id, ClipboardHistory.MostText);

    public bool CursorAtStart(WindowInfo window) => _automation.CursorAtStart();

    private SystemClipboard? _clipboard;

    public IClipboard Clipboard
    {
        get
        {
            lock (_gate)
                return _clipboard ??= new SystemClipboard();
        }
    }

    public bool AsksToDeleteForGood(WindowInfo window) => RecycleBin.Asks(window, () => _automation.Read([window.Id], BoundsOf));

    // Files are listed by File Explorer, the desktop, and every program's dialog to open or save one.
    public bool DeletesUnasked(WindowInfo window, string what) =>
        (window.Program == "explorer" || window.Class == "#32770") && (what is "delete" or "del" or "ctrl+d" || RecycleBin.Deletes(what)) && RecycleBin.IsOff();

    private static List<nint> PopupsOf(WindowInfo window)
    {
        Native.GetWindowThreadProcessId(window.Id, out var process);
        var popups = new List<nint>();
        foreach (var other in TopLevel())
        {
            if (other == window.Id)
                break;
            Native.GetWindowThreadProcessId(other, out var its);
            var style = Native.GetWindowLongPtrW(other, -16);
            // File Explorer's program is the taskbar's too.
            if (its == process && !ShellClasses.Contains(ClassOf(other)) && (style & Popup) != 0 && (style & Caption) != Caption && (ExtendedStyle(other) & Transparent) == 0)
                popups.Add(other);
        }

        return popups;
    }

    private const long Popup = 0x80000000;
    private const long Caption = 0x00C00000;
    private const long SizingFrame = 0x00040000;
    private const long ToolWindow = 0x80;
    private const long Transparent = 0x20;

    private static long ExtendedStyle(nint window) => Native.GetWindowLongPtrW(window, -20);

    // The windows on show, the front one first, this program's own and the app's left out. A cloaked one is there for Windows alone.
    private static List<nint> TopLevel()
    {
        var all = new List<nint>();
        var pinned = GCHandle.Alloc(all);
        try
        {
            Native.EnumWindows(&CollectWindow, GCHandle.ToIntPtr(pinned));
        }
        finally
        {
            pinned.Free();
        }

        return [.. all.Where(w =>
        {
            Native.GetWindowThreadProcessId(w, out var process);
            uint cloaked = 0;
            Native.DwmGetWindowAttribute(w, 14, &cloaked, sizeof(uint));
            return Native.IsWindowVisible(w) != 0 && cloaked == 0 && process != Mine && ClassOf(w) != App.AppWindow.Kind;
        })];
    }

    [UnmanagedCallersOnly]
    private static int CollectWindow(nint window, nint data)
    {
        ((List<nint>)GCHandle.FromIntPtr(data).Target!).Add(window);
        return 1;
    }

    private static WindowInfo Describe(nint window)
    {
        Native.GetWindowThreadProcessId(window, out var process);
        var (program, above) = ProgramOf(process);
        var type = ClassOf(window);
        return new WindowInfo(
            window,
            Text(Native.GetWindowTextLengthW(window) + 1, (text, length) => Native.GetWindowTextW(window, (char*)text, length)),
            program, type, BoundsOf(window), Native.IsIconic(window) != 0, above,
            // A notification is the shell's too, though it takes the keyboard as a window does.
            ShellClasses.Contains(type) || program == "shellexperiencehost",
            Native.IsZoomed(window) != 0, (Native.GetWindowLongPtrW(window, -16) & SizingFrame) == 0);
    }

    private static string ClassOf(nint window) => Text(256, (text, length) => Native.GetClassNameW(window, (char*)text, length));

    private static string Text(int length, Func<nint, int, int> read)
    {
        var buffer = new char[length];
        fixed (char* text = buffer)
            return new string(buffer, 0, Math.Max(0, read((nint)text, length)));
    }

    // Where the window is seen to stand: GetWindowRect counts the invisible border it is resized by.
    private static Area BoundsOf(nint window)
    {
        Native.Rect rect;
        if (Native.DwmGetWindowAttribute(window, 9, &rect, (uint)sizeof(Native.Rect)) != 0)
            Native.GetWindowRect(window, out rect);
        return AreaOf(rect);
    }

    /// <summary>What the program of a window calls itself, for a person to know it by; its file's name when it says nothing.</summary>
    internal static string NameOf(WindowInfo window)
    {
        const uint queryLimited = 0x1000;
        Native.GetWindowThreadProcessId(window.Id, out var process);
        var handle = Native.OpenProcess(queryLimited, 0, process);
        if (handle == 0)
            return window.Program;
        try
        {
            var buffer = stackalloc char[1024];
            uint length = 1024;
            return Native.QueryFullProcessImageNameW(handle, 0, buffer, ref length) != 0 ? NameOf(new string(buffer, 0, (int)length)) : window.Program;
        }
        finally
        {
            Native.CloseHandle(handle);
        }
    }

    internal static string NameOf(string file)
    {
        var said = File.Exists(file) ? System.Diagnostics.FileVersionInfo.GetVersionInfo(file).FileDescription?.Trim() : null;
        return string.IsNullOrEmpty(said) ? Path.GetFileNameWithoutExtension(file) : said;
    }

    // The program's name, and whether it stands above this one, so that Windows keeps the person's keys from us while it is in front.
    private static (string Name, bool Above) ProgramOf(uint process)
    {
        const uint queryLimited = 0x1000;
        var handle = Native.OpenProcess(queryLimited, 0, process);
        if (handle == 0)
            return ("unknown", true);
        try
        {
            var buffer = stackalloc char[1024];
            uint length = 1024;
            var name = Native.QueryFullProcessImageNameW(handle, 0, buffer, ref length) != 0
                ? Path.GetFileNameWithoutExtension(new string(buffer, 0, (int)length)).ToLowerInvariant()
                : "unknown";
            return (name, IntegrityOf(handle) is not { } its || its > MyIntegrity);
        }
        finally
        {
            Native.CloseHandle(handle);
        }
    }

    /// <summary>The file name of a process's program, as <see cref="WindowInfo.Program"/> has it.</summary>
    internal static string ProgramNamed(uint process) => ProgramOf(process).Name;

    private static uint? IntegrityOf(nint process)
    {
        const uint query = 8;
        const int integrityLevel = 25;
        if (Native.OpenProcessToken(process, query, out var token) == 0)
            return null;
        try
        {
            var data = stackalloc byte[128];
            if (Native.GetTokenInformation(token, integrityLevel, data, 128, out _) == 0)
                return null;
            var sid = *(nint*)data;
            return *Native.GetSidSubAuthority(sid, (uint)(*Native.GetSidSubAuthorityCount(sid) - 1));
        }
        finally
        {
            Native.CloseHandle(token);
        }
    }

    public void Bring(WindowInfo window)
    {
        const int restore = 9;
        if (Native.IsIconic(window.Id) != 0)
            Native.ShowWindowAsync(window.Id, restore);
        ToFront(window.Id);
    }

    // What the button in the title bar sends, and Alt+F4. A window with a question open before it takes no notice of it, where WM_CLOSE
    // would end it under the question.
    public void Close(WindowInfo window)
    {
        const uint command = 0x0112;
        const nuint close = 0xF060;
        Native.PostMessageW(window.Id, command, close, 0);
    }

    public bool Arranges => true;

    // Asked of the window's own program, and never waited for: one that hangs would hold the emergency stop.
    public void Stand(WindowInfo window, Standing how)
    {
        const int maximize = 3, minimize = 6, restore = 9;
        const uint owner = 3;
        // A dialog minimized by itself becomes a stump of a title bar above the taskbar.
        var which = how == Standing.Minimized && Native.GetAncestor(window.Id, owner) is var its and not 0 ? its : window.Id;
        Native.ShowWindowAsync(which, how switch { Standing.Minimized => minimize, Standing.Maximized => maximize, _ => restore });
    }

    public void Put(WindowInfo window, Area area)
    {
        const uint noOrder = 0x4, noActivate = 0x10, notWaiting = 0x4000;
        Native.GetWindowRect(window.Id, out var rect);
        // The border it is resized by is part of it, and is not seen.
        var (whole, seen) = (AreaOf(rect), BoundsOf(window.Id));
        Native.SetWindowPos(window.Id, 0, area.X - (seen.X - whole.X), area.Y - (seen.Y - whole.Y),
            area.Width + whole.Width - seen.Width, area.Height + whole.Height - seen.Height, noOrder | noActivate | notWaiting);
    }

    /// <summary>Gives a window the keyboard, whichever program the person was in.</summary>
    internal static void ToFront(nint window)
    {
        MayComeForward();
        Native.SetForegroundWindow(window);
    }

    // Windows lets the program that sent the last input choose the front window, so an input that does nothing goes first.
    private static void MayComeForward() => Keyboard.Send([new Native.Input { What = { Mouse = { Extra = Native.Marker } } }]);

    public IReadOnlyList<string> Programs() => [.. Desktop.Windows.Programs.StartMenu().Select(a => a.Name)];

    public bool Open(string program)
    {
        MayComeForward();
        return Desktop.Windows.Programs.Open(program);
    }

    public bool OpenPath(string path)
    {
        MayComeForward();
        return Desktop.Windows.Programs.Start(path);
    }

    public bool OpenAddress(Uri address)
    {
        MayComeForward();
        return Desktop.Windows.Programs.Start(address.AbsoluteUri);
    }

    // ---- the picture ---------------------------------------------------------------------------

    public Frame Capture(Area area)
    {
        using var bitmap = new Bitmap(area.Width, area.Height);
        bitmap.TakeScreen(area.X, area.Y);
        return new Frame(area.Width, area.Height, bitmap.Pixels.ToArray());
    }

    public IFilm Film(Area area, int width, int height) => new ScreenFilm(area, width, height);

    public IClipWriter Video(string path, int width, int height, int perSecond) => new VideoFile(path, width, height, perSecond);

    // ---- the pointer ---------------------------------------------------------------------------

    public void MoveTo(int x, int y)
    {
        const uint move = 0x1, wholeDesktop = 0x4000, absolute = 0x8000;
        var (left, top) = (Native.GetSystemMetrics(76), Native.GetSystemMetrics(77));
        var (width, height) = (Native.GetSystemMetrics(78), Native.GetSystemMetrics(79));

        // The middle of the pixel, on Windows' scale of 65,536 across every monitor together.
        static int Of(int at, int from, int extent) => (int)(((at - from) * 2L + 1) * 32768 / extent);
        Keyboard.Send([Mouse(move | wholeDesktop | absolute, x: Of(x, left, width), y: Of(y, top, height))]);
    }

    public void Click(MouseButton button, int count)
    {
        var (down, up) = Flags(button);
        Keyboard.Send([.. Enumerable.Repeat(new[] { Mouse(down), Mouse(up) }, count).SelectMany(pair => pair)]);
    }

    public void Button(MouseButton button, bool down)
    {
        var (press, release) = Flags(button);
        lock (_held)
        {
            if (down ? _held.Add(button) : _held.Remove(button))
                Keyboard.Send([Mouse(down ? press : release)]);
        }
    }

    private readonly HashSet<MouseButton> _held = [];

    public void Wheel(int notches) => Keyboard.Send([Mouse(0x800, data: unchecked((uint)(notches * 120)))]);

    private static (uint Down, uint Up) Flags(MouseButton button) => button == MouseButton.Left ? (0x2u, 0x4u) : (0x8u, 0x10u);

    private static Native.Input Mouse(uint flags, int x = 0, int y = 0, uint data = 0) =>
        new() { Type = 0, What = { Mouse = new Native.MouseInput { X = x, Y = y, Data = data, Flags = flags, Extra = Native.Marker } } };

    // ---- the keyboard --------------------------------------------------------------------------

    public bool HasKey(string key) => _keyboard.Has(key);

    public void Key(string key, bool down) => _keyboard.Set(key, down);

    public IReadOnlyList<string> Held()
    {
        static bool Down(int key) => Native.GetAsyncKeyState(key) < 0;
        return [.. new[] { (Down(0x11), "Ctrl"), (Down(0x12), "Alt"), (Down(0x10), "Shift"), (Down(0x5B) || Down(0x5C), "the Windows key") }.Where(k => k.Item1).Select(k => k.Item2)];
    }

    public void Type(Rune character) => Keyboard.Type(character);

    public void ReleaseAll()
    {
        _keyboard.ReleaseAll();
        lock (_held)
        {
            foreach (var button in _held)
                Keyboard.Send([Mouse(Flags(button).Up)]);
            _held.Clear();
        }
    }

    // ---- what plays ----------------------------------------------------------------------------

    public bool KnowsMedia => true;

    public IReadOnlyList<Playing> Media() => Desktop.Windows.Media.Now();

    public bool Ask(Playing playing, MediaActs act) => Desktop.Windows.Media.Ask(playing, act);

    public void Dispose()
    {
        _watch?.Dispose();
        _clipboard?.Dispose();
        _automation.Dispose();
    }
}
