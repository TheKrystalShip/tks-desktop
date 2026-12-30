using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Windows;

/// <summary>The windows of the signed-in session, and where they stand.</summary>
[SupportedOSPlatform("windows10.0.19041")]
internal sealed unsafe class OpenWindows : IWindows, IArranger, IDisposable
{
    private static readonly HashSet<string> ShellClasses = new(StringComparer.Ordinal) { "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd" };

    private static readonly uint Mine = (uint)Environment.ProcessId;
    private static readonly uint MyIntegrity = IntegrityOf(Native.GetCurrentProcess()) ?? 0;

    public WindowInfo? Focused() => Native.GetForegroundWindow() is var window and not 0 ? Describe(window) : null;

    public WindowInfo? At(int x, int y) =>
        Native.WindowFromPoint(new Native.Point { X = x, Y = y }) is var window and not 0 ? Describe(Native.GetAncestor(window, 2)) : null;

    public IReadOnlyList<WindowInfo> All() =>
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

    internal static List<nint> PopupsOf(WindowInfo window)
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
            Native.IsZoomed(window) != 0, (Native.GetWindowLongPtrW(window, -16) & SizingFrame) == 0) { Sort = FileExplorer.SortOf(program, type), Process = process };
    }

    private static string ClassOf(nint window) => Text(256, (text, length) => Native.GetClassNameW(window, (char*)text, length));

    private static string Text(int length, Func<nint, int, int> read)
    {
        var buffer = new char[length];
        fixed (char* text = buffer)
            return new string(buffer, 0, Math.Max(0, read((nint)text, length)));
    }

    // Where the window is seen to stand: GetWindowRect counts the invisible border it is resized by.
    internal static Area BoundsOf(nint window)
    {
        Native.Rect rect;
        if (Native.DwmGetWindowAttribute(window, 9, &rect, (uint)sizeof(Native.Rect)) != 0)
            Native.GetWindowRect(window, out rect);
        return rect.Area;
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
        var (whole, seen) = (rect.Area, BoundsOf(window.Id));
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
    internal static void MayComeForward() => Keyboard.Send([new Native.Input { What = { Mouse = { Extra = Native.Marker } } }]);

    public void Dispose() => _watch?.Dispose();
}
