using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Clipboards;
using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Windows;

/// <summary>
/// Windows' clipboard, worked by a window nobody sees on a thread of its own. What is offered there is promised and not given: Windows asks this window for
/// it the moment a program reads it, and that is how it is known that a paste arrived.
/// </summary>
[SupportedOSPlatform("windows10.0.19041")]
internal sealed unsafe partial class SystemClipboard : IClipboard, IDisposable
{
    private const uint Unicode = 13, Dib = 8, DibV5 = 17, Files = 15;
    private const uint Work = 0x8001, Quit = 0x0012, Render = 0x0305, RenderAll = 0x0306, Emptied = 0x0307;
    private const string Kind = "TksDesktopClipboard";

    // A program that hangs while its content is read holds the thread. Nobody waits for it longer than this.
    private static readonly TimeSpan AnswersWithin = TimeSpan.FromSeconds(2);

    // More than this of one form is not kept to be put back.
    private const int MostBytes = 64 << 20;

    // The window's procedure is a plain function of the process, so what it serves stands beside it.
    private static SystemClipboard? s_one;

    private readonly ConcurrentQueue<Action> _asked = new();
    private readonly ManualResetEventSlim _started = new();
    private readonly Thread _thread;
    private nint _window;
    private uint _threadId;
    private Offered? _offered;

    private readonly uint _png = RegisterClipboardFormatW("PNG"), _effect = RegisterClipboardFormatW("Preferred DropEffect");
    private readonly uint _notKept = RegisterClipboardFormatW("ExcludeClipboardContentFromMonitorProcessing"), _ignored = RegisterClipboardFormatW("Clipboard Viewer Ignore");
    private readonly uint _inHistory = RegisterClipboardFormatW("CanIncludeInClipboardHistory"), _inCloud = RegisterClipboardFormatW("CanUploadToCloudClipboard");

    // These hold what only their own program can use.
    private readonly uint[] _others = [RegisterClipboardFormatW("DataObject"), RegisterClipboardFormatW("Ole Private Data")];

    private sealed class Offered(IReadOnlyDictionary<uint, Func<byte[]?>> forms, uint process) : IClipboardOffer
    {
        private readonly TaskCompletionSource _taken = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _reads;

        public IReadOnlyDictionary<uint, Func<byte[]?>> Forms { get; } = forms;
        public uint Changes { get; set; }
        public Task Taken => _taken.Task;
        public int Reads => Volatile.Read(ref _reads);

        public void Read(uint by)
        {
            Interlocked.Increment(ref _reads);
            // A browser opens the clipboard with no window, and so does not say who it is.
            if (by == process || by == 0)
                _taken.TrySetResult();
        }
    }

    public SystemClipboard()
    {
        s_one = this;
        _thread = new Thread(Listen) { IsBackground = true, Name = "the clipboard" };
        _thread.Start();
        _started.Wait();
    }

    public uint Changes => GetClipboardSequenceNumber();

    public string? Sort
    {
        get
        {
            const uint bitmap = 2;
            static bool Has(uint format) => IsClipboardFormatAvailable(format) != 0;
            return Has(Files) ? "files" : Has(Unicode) ? "a text" : Has(Dib) || Has(bitmap) ? "a picture" : null;
        }
    }

    // ---- the thread ----------------------------------------------------------------------------

    private void Listen()
    {
        const nint messagesOnly = -3;
        _threadId = Native.GetCurrentThreadId();
        fixed (char* name = Kind)
        {
            var type = new App.AppNative.WindowClass { Bytes = (uint)sizeof(App.AppNative.WindowClass), Procedure = &Procedure, Instance = App.AppNative.GetModuleHandleW(0), Name = name };
            App.AppNative.RegisterClassExW(type);
        }

        _window = Native.CreateWindowExW(0, Kind, null, 0, 0, 0, 0, 0, messagesOnly, 0, App.AppNative.GetModuleHandleW(0), 0);
        _started.Set();
        while (Native.GetMessageW(out var message, 0, 0, 0) > 0)
            Native.DispatchMessageW(message);
        // Windows asks for all that is still promised as its window goes.
        Native.DestroyWindow(_window);
    }

    [UnmanagedCallersOnly]
    private static nint Procedure(nint window, uint message, nuint w, nint l)
    {
        try
        {
            return s_one is { } one && one.Answers(window, message, w) ? 0 : App.AppNative.DefWindowProcW(window, message, w, l);
        }
        catch (Exception ex)
        {
            // An exception that leaves here ends the program.
            Console.Error.WriteLine($"The clipboard: {ex.Message}");
            return 0;
        }
    }

    private bool Answers(nint window, uint message, nuint w)
    {
        switch (message)
        {
            case Work:
                while (_asked.TryDequeue(out var ask))
                    ask();
                return true;
            case Render:
                // The program that reads it has the clipboard open.
                uint by = 0;
                if (GetOpenClipboardWindow() is var reader and not 0)
                    Native.GetWindowThreadProcessId(reader, out by);
                if (_offered is { } offered && offered.Forms.TryGetValue((uint)w, out var form))
                {
                    if (form() is { } data)
                        Give((uint)w, data);
                    offered.Read(by);
                }

                return true;
            case RenderAll:
                if (_offered is { } all && Open())
                {
                    if (GetClipboardOwner() == window)
                        foreach (var (format, made) in all.Forms)
                            if (made() is { } data)
                                Give(format, data);
                    App.AppNative.CloseClipboard();
                }

                return true;
            case Emptied:
                _offered = null;
                return true;
            default:
                return false;
        }
    }

    // Runs on the thread; the other value when it does not answer in time.
    private T On<T>(Func<T> what, T otherwise)
    {
        var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        _asked.Enqueue(() =>
        {
            try
            {
                done.TrySetResult(what());
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"The clipboard: {ex.Message}");
                done.TrySetResult(otherwise);
            }
        });
        Native.PostMessageW(_window, Work, 0, 0);
        return done.Task.Wait(AnswersWithin) ? done.Task.Result : otherwise;
    }

    // Another program has it open for a moment, every time something changes there.
    private bool Open()
    {
        const int tries = 25;
        for (var i = 0; i < tries; i++)
        {
            if (App.AppNative.OpenClipboard(_window) != 0)
                return true;
            Thread.Sleep(20);
        }

        return false;
    }

    private static void Give(uint format, byte[] data)
    {
        const uint movable = 2;
        var memory = App.AppNative.GlobalAlloc(movable, (nuint)Math.Max(1, data.Length));
        if (memory == 0)
            return;
        data.CopyTo(new Span<byte>(App.AppNative.GlobalLock(memory), data.Length));
        App.AppNative.GlobalUnlock(memory);
        // From here on the memory is the clipboard's.
        if (App.AppNative.SetClipboardData(format, memory) == 0)
            App.AppNative.GlobalFree(memory);
    }

    // ---- reading -------------------------------------------------------------------------------

    public ClipboardContent? Read() => On(() =>
    {
        if (!Open())
            return null;
        try
        {
            uint owner = 0;
            if (GetClipboardOwner() is var its and not 0)
                Native.GetWindowThreadProcessId(its, out owner);
            var formats = new List<uint>();
            for (var format = EnumClipboardFormats(0); format != 0; format = EnumClipboardFormats(format))
                formats.Add(format);
            var parts = formats.Where(f => IsKept(f, formats)).Select(f => (Format: f, Data: Held(f))).Where(p => p.Data is not null).ToList();
            byte[]? Of(uint format) => parts.FirstOrDefault(p => p.Format == format).Data;
            var text = Of(Unicode) is { } written ? TextOf(written) : null;
            var files = Of(Files) is { } dropped ? FilesOf(dropped) : [];
            return new ClipboardContent
            {
                Text = files.Count > 0 || string.IsNullOrEmpty(text) ? null : text,
                Files = files,
                Cut = files.Count > 0 && Of(_effect) is [var how, ..] && (how & 3) == 2,
                Picture = string.IsNullOrEmpty(text) && files.Count == 0 && (Of(Dib) ?? Of(DibV5)) is { } drawn ? PictureOf(drawn) : null,
                Private = formats.Contains(_notKept) || formats.Contains(_ignored) || Of(_inHistory) is [0, ..],
                Program = owner == 0 ? "" : OpenWindows.ProgramNamed(owner),
                Parts = [.. parts.Select(p => new ClipboardPart(Called(p.Format), p.Data!))],
            };
        }
        finally
        {
            App.AppNative.CloseClipboard();
        }
    }, null);

    // Windows calls a form by a number.
    private static string Called(uint format) => format.ToString(CultureInfo.InvariantCulture);

    private static uint FormatOf(ClipboardPart part) => uint.Parse(part.Form, CultureInfo.InvariantCulture);

    // Left out is what is no plain memory, and what Windows makes by itself of another form that is there.
    private bool IsKept(uint format, List<uint> all) => format switch
    {
        1 or 7 => !all.Contains(Unicode),
        Dib => !all.Contains(DibV5) || all.IndexOf(Dib) < all.IndexOf(DibV5),
        DibV5 => !all.Contains(Dib) || all.IndexOf(DibV5) < all.IndexOf(Dib),
        2 or 3 or 9 or 14 or (>= 0x80 and <= 0x8E) or (>= 0x200 and <= 0x3FF) => false,
        _ => !_others.Contains(format),
    };

    private static byte[]? Held(uint format)
    {
        var memory = GetClipboardData(format);
        if (memory == 0 || GlobalSize(memory) is var size && (size == 0 || size > MostBytes))
            return null;
        var from = App.AppNative.GlobalLock(memory);
        if (from == null)
            return null;
        var data = new Span<byte>(from, (int)size).ToArray();
        App.AppNative.GlobalUnlock(memory);
        return data;
    }

    // It ends at its first zero, wherever its memory does.
    private static string TextOf(ReadOnlySpan<byte> data)
    {
        var text = MemoryMarshal.Cast<byte, char>(data);
        return new string(text.IndexOf('\0') is >= 0 and var end ? text[..end] : text);
    }

    private static List<string> FilesOf(ReadOnlySpan<byte> data)
    {
        const int header = 20, wide = 16;
        var files = new List<string>();
        if (data.Length < header || data[wide] == 0)
            return files;
        var names = MemoryMarshal.Cast<byte, char>(data[MemoryMarshal.Read<int>(data)..]);
        while (names.IndexOf('\0') is > 0 and var end)
        {
            files.Add(new string(names[..end]));
            names = names[(end + 1)..];
        }

        return files;
    }

    private static Frame? PictureOf(byte[] data)
    {
        const uint copy = 0x00CC0020;
        const int most = 16_384;
        fixed (byte* header = data)
        {
            var (bytes, width, height) = (*(int*)header, *(int*)(header + 4), Math.Abs(*(int*)(header + 8)));
            var (bits, packed, used) = (*(ushort*)(header + 14), *(int*)(header + 16), *(int*)(header + 32));
            var from = bytes + (bytes == 40 && packed == 3 ? 12 : 0) + 4 * (used > 0 ? used : bits <= 8 ? 1 << bits : 0);
            if (width is <= 0 or > most || height is <= 0 or > most || from >= data.Length)
                return null;
            using var bitmap = new Bitmap(width, height);
            if (StretchDIBits(bitmap.Dc, 0, 0, width, height, 0, 0, width, height, header + from, header, 0, copy) == 0)
                return null;
            Native.GdiFlush();
            return new Frame(width, height, bitmap.Pixels.ToArray());
        }
    }

    // ---- giving --------------------------------------------------------------------------------

    public IClipboardOffer? Offer(ClipboardContent content, WindowInfo to) => On<IClipboardOffer?>(() =>
    {
        Native.GetWindowThreadProcessId(to.Id, out var process);
        var offered = new Offered(FormsOf(content), process);
        if (!Open())
            return null;
        try
        {
            App.AppNative.EmptyClipboard();
            _offered = offered;
            foreach (var format in offered.Forms.Keys)
                App.AppNative.SetClipboardData(format, 0);
            Give(_notKept, [0]);
            NotInHistory();
        }
        finally
        {
            App.AppNative.CloseClipboard();
        }

        offered.Changes = Changes;
        return offered;
    }, null);

    public bool Restore(ClipboardContent content, uint ifStill) => On(() =>
    {
        if (!Open())
            return false;
        try
        {
            if (Changes != ifStill)
                return false;
            App.AppNative.EmptyClipboard();
            foreach (var part in content.Parts)
                Give(FormatOf(part), part.Data);
            // It stands in Windows' history from the first time.
            if (content.Parts.Count > 0)
                NotInHistory();
            return true;
        }
        finally
        {
            App.AppNative.CloseClipboard();
        }
    }, false);

    private void NotInHistory()
    {
        Give(_inHistory, new byte[4]);
        Give(_inCloud, new byte[4]);
    }

    // Each form is made when a program asks for it.
    private Dictionary<uint, Func<byte[]?>> FormsOf(ClipboardContent content)
    {
        if (content.Parts.Count > 0)
            return content.Parts.Where(p => FormatOf(p) is var format && format != _notKept && format != _ignored && format != _inHistory && format != _inCloud).ToDictionary(FormatOf, p => (Func<byte[]?>)(() => p.Data));
        var forms = new Dictionary<uint, Func<byte[]?>>();
        if (content.Text is { } text)
            forms[Unicode] = () => [.. MemoryMarshal.AsBytes($"{text.ReplaceLineEndings("\r\n")}\0".AsSpan())];
        if (content.Files.Count > 0)
        {
            forms[Files] = () => Dropped(content.Files);
            forms[_effect] = () => [content.Cut ? (byte)2 : (byte)1, 0, 0, 0];
        }

        if (content.PictureFile is { } picture)
        {
            if (Path.GetExtension(picture).Equals(".png", StringComparison.OrdinalIgnoreCase))
                forms[_png] = () => File.ReadAllBytes(picture);
            forms[Dib] = () => DibOf(picture);
        }

        return forms;
    }

    private static byte[] Dropped(IReadOnlyList<string> files)
    {
        const int header = 20, wide = 16;
        var names = MemoryMarshal.AsBytes($"{string.Join('\0', files)}\0\0".AsSpan());
        var data = new byte[header + names.Length];
        data[0] = header;
        data[wide] = 1;
        names.CopyTo(data.AsSpan(header));
        return data;
    }

    // A picture of a file as programs have taken one since the first Windows: three bytes a pixel, the bottom row first.
    private static byte[]? DibOf(string file)
    {
        const int threeBytes = 0x21808, header = 40, read = 1;
        var start = new GdiPlusStart { Version = 1 };
        if (GdiplusStartup(out var token, start, 0) != 0)
            return null;
        try
        {
            if (GdipCreateBitmapFromFile(file, out var bitmap) != 0)
                return null;
            try
            {
                GdipGetImageWidth(bitmap, out var width);
                GdipGetImageHeight(bitmap, out var height);
                var all = new Native.Rect { Right = (int)width, Bottom = (int)height };
                GdiPlusBits bits = default;
                if (GdipBitmapLockBits(bitmap, all, read, threeBytes, ref bits) != 0)
                    return null;
                var stride = ((int)width * 3 + 3) & ~3;
                var data = new byte[header + stride * (int)height];
                MemoryMarshal.Write(data, new Native.BitmapHeader { Bytes = header, Width = (int)width, Height = (int)height, Planes = 1, Bits = 24 });
                for (var row = 0; row < height; row++)
                    new Span<byte>((byte*)bits.First + (long)row * bits.Stride, (int)width * 3).CopyTo(data.AsSpan(header + ((int)height - 1 - row) * stride));
                GdipBitmapUnlockBits(bitmap, ref bits);
                return data;
            }
            finally
            {
                GdipDisposeImage(bitmap);
            }
        }
        finally
        {
            GdiplusShutdown(token);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct GdiPlusStart { public uint Version; public nint Told; public int NoThread, NoCodecs; }

    [StructLayout(LayoutKind.Sequential)]
    private struct GdiPlusBits { public uint Width, Height; public int Stride, Format; public nint First, Reserved; }

    [LibraryImport("user32")] private static partial uint GetClipboardSequenceNumber();
    [LibraryImport("user32")] private static partial nint GetClipboardData(uint format);
    [LibraryImport("user32")] private static partial int IsClipboardFormatAvailable(uint format);
    [LibraryImport("user32")] private static partial nint GetClipboardOwner();
    [LibraryImport("user32")] private static partial nint GetOpenClipboardWindow();
    [LibraryImport("user32")] private static partial uint EnumClipboardFormats(uint after);
    [LibraryImport("user32", StringMarshalling = StringMarshalling.Utf16)] private static partial uint RegisterClipboardFormatW(string name);
    [LibraryImport("kernel32")] private static partial nuint GlobalSize(nint memory);
    [LibraryImport("gdi32")] private static partial int StretchDIBits(nint dc, int x, int y, int width, int height, int fromX, int fromY, int fromWidth, int fromHeight, void* bits, void* header, uint usage, uint how);
    [LibraryImport("gdiplus")] private static partial int GdiplusStartup(out nint token, in GdiPlusStart start, nint output);
    [LibraryImport("gdiplus")] private static partial void GdiplusShutdown(nint token);
    [LibraryImport("gdiplus", StringMarshalling = StringMarshalling.Utf16)] private static partial int GdipCreateBitmapFromFile(string file, out nint bitmap);
    [LibraryImport("gdiplus")] private static partial int GdipGetImageWidth(nint image, out uint width);
    [LibraryImport("gdiplus")] private static partial int GdipGetImageHeight(nint image, out uint height);
    // A rectangle of GDI+ is its corner and its size. From 0, 0 on that is what Windows' own holds too.
    [LibraryImport("gdiplus")] private static partial int GdipBitmapLockBits(nint bitmap, in Native.Rect part, uint how, int format, ref GdiPlusBits bits);
    [LibraryImport("gdiplus")] private static partial int GdipBitmapUnlockBits(nint bitmap, ref GdiPlusBits bits);
    [LibraryImport("gdiplus")] private static partial int GdipDisposeImage(nint image);

    public void Dispose()
    {
        Native.PostThreadMessageW(_threadId, Quit, 0, 0);
        _thread.Join(TimeSpan.FromSeconds(2));
        _started.Dispose();
    }
}
