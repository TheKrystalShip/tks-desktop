using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Clipboards;
using TheKrystalShip.Desktop.Linux.Common;
using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Linux.X11;

/// <summary>
/// The clipboard of X11. Nothing is stored there: the program that copied holds it, and gives it to each that asks, in the form it is asked for. So does this one what is pasted, and by
/// who asks it is known that a paste arrived. It has a connection and a thread of its own, which answers other programs while it waits for them.
/// </summary>
[SupportedOSPlatform("linux")]
internal sealed unsafe class XClipboard : IClipboard, IDisposable
{
    private const int PropertyNotify = 28, SelectionClear = 29, SelectionRequest = 30, SelectionNotify = 31, PropertyDeleted = 1;
    private const int Replaces = 0;
    // A program's windows and its other things have numbers that differ in these bits alone.
    private const nint OfOneProgram = 0x1FFFFF;

    // A program that hangs while its content is read is waited for no longer than this, for all its forms together.
    private static readonly TimeSpan AnswersWithin = TimeSpan.FromSeconds(2);

    // More than this of one form is not kept to be put back, and more than that goes over in pieces.
    private const int MostBytes = 64 << 20, Piece = 256 << 10;

    private readonly XEyes _eyes;
    private readonly ConcurrentQueue<Action> _asked = new();
    private readonly ManualResetEventSlim _started = new();
    private readonly Thread _thread;
    private readonly int[] _wake = new int[2];
    // What goes over in pieces: by the window and the property the next piece is put on.
    private readonly Dictionary<(nint Window, nint Property), (byte[] Data, int At, nint Form)> _sending = [];
    private nint _display, _window;
    private XProperties _properties = null!;
    private int _changedEvent;
    private uint _changes;
    private Given? _given;
    private (uint Changes, string? Sort) _sort = (uint.MaxValue, null);
    private volatile bool _ended;

    private sealed class Given(ClipboardContent content, IReadOnlyDictionary<string, Func<byte[]>> forms, nint to) : IClipboardOffer
    {
        private readonly TaskCompletionSource _taken = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _reads;

        public ClipboardContent Content { get; } = content;
        public IReadOnlyDictionary<string, Func<byte[]>> Forms { get; } = forms;
        public uint Changes { get; set; }
        public Task Taken => _taken.Task;
        public int Reads => Volatile.Read(ref _reads);

        // One that keeps a history reads everything that is put there, and that is no paste.
        public void Read(nint by)
        {
            if (to == 0 || (by & ~OfOneProgram) != (to & ~OfOneProgram))
                return;
            Interlocked.Increment(ref _reads);
            _taken.TrySetResult();
        }
    }

    /// <param name="eyes">By which the windows of the program that copied are found.</param>
    public XClipboard(XEyes eyes)
    {
        _eyes = eyes;
        _thread = new Thread(Listen) { IsBackground = true, Name = "the clipboard" };
        _thread.Start();
        _started.Wait();
    }

    public uint Changes => On(() => _changes, _changes);

    public string? Sort => On(() =>
    {
        if (_sort.Changes != _changes)
            _sort = (_changes, ClipboardForms.SortOf(_given is { } own ? [.. own.Forms.Keys] : Forms(Stopwatch.StartNew())));
        return _sort.Sort;
    }, null);

    // ---- the thread ----------------------------------------------------------------------------

    private void Listen()
    {
        try
        {
            _display = X.Connect();
            _properties = new XProperties(_display);
            const nuint events = 0x800;
            const nint propertyChange = 0x400000;
            const int inputOnly = 2, ownerSetGoneOrClosed = 7;
            var root = X.XDefaultRootWindow(_display);
            _window = X.XCreateWindow(_display, root, -10, -10, 1, 1, 0, 0, inputOnly, 0, events, new X.WindowSettings { Events = propertyChange });
            if (X.XFixesQueryExtension(_display, out _changedEvent, out _) != 0)
                X.XFixesSelectSelectionInput(_display, root, Clipboard, ownerSetGoneOrClosed);
            X.XSync(_display, 0);
            if (X.pipe(_wake) != 0)
                throw new InvalidOperationException("the system has no room for its thread");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"The clipboard cannot be used: {ex.Message}");
            _ended = true;
        }
        finally
        {
            _started.Set();
        }

        while (!_ended)
        {
            while (_asked.TryDequeue(out var ask))
                ask();
            if (!Next(TimeSpan.FromSeconds(5), out var e))
                continue;
            Answer(ref e);
        }

        if (_display != 0)
            X.XCloseDisplay(_display);
    }

    // The next event, waited for so long at most, or until something is asked for.
    private bool Next(TimeSpan within, out X.Event e)
    {
        e = default;
        if (X.XPending(_display) == 0)
        {
            var waited = stackalloc X.Waited[] { new() { File = X.XConnectionNumber(_display), Wanted = 1 }, new() { File = _wake[0], Wanted = 1 } };
            _ = X.poll(ref waited[0], 2, (int)Math.Max(1, within.TotalMilliseconds));
            if (waited[1].Got != 0)
            {
                var read = stackalloc byte[64];
                _ = X.read(_wake[0], read, 64);
            }

            if (X.XPending(_display) == 0)
                return false;
        }

        X.XNextEvent(_display, out e);
        return true;
    }

    private nint Clipboard => _properties.Atom("CLIPBOARD");

    private void Answer(ref X.Event e)
    {
        if (e.Type == _changedEvent)
        {
            _changes++;
            return;
        }

        switch (e.Type)
        {
            case SelectionClear:
                _given = null;
                break;
            case SelectionRequest:
                Give(ref e);
                break;
            case PropertyNotify when e.PropertyState == PropertyDeleted && _sending.TryGetValue((e.EventWindow, e.PropertyName), out var rest):
                Send((e.EventWindow, e.PropertyName), rest.Data, rest.At, rest.Form);
                break;
        }
    }

    // Runs on the thread; the other value when it does not answer in time.
    private T On<T>(Func<T> what, T otherwise)
    {
        if (_ended)
            return otherwise;
        var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        _asked.Enqueue(() =>
        {
            try
            {
                // What has come by now belongs to what is asked.
                X.XSync(_display, 0);
                while (X.XPending(_display) > 0 && Next(TimeSpan.Zero, out var e))
                    Answer(ref e);
                done.TrySetResult(what());
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"The clipboard: {ex.Message}");
                done.TrySetResult(otherwise);
            }
        });
        byte one = 1;
        _ = X.write(_wake[1], &one, 1);
        return done.Task.Wait(AnswersWithin + TimeSpan.FromSeconds(1)) ? done.Task.Result : otherwise;
    }

    // ---- reading -------------------------------------------------------------------------------

    public ClipboardContent? Read() => On(() =>
    {
        if (_given is { } own)
            return own.Content;
        if (X.XGetSelectionOwner(_display, Clipboard) is var owner && owner == 0)
            return new ClipboardContent();
        var clock = Stopwatch.StartNew();
        var parts = new List<ClipboardPart>();
        foreach (var form in ClipboardForms.Kept(Forms(clock)))
            if (Ask(_properties.Atom(form), clock) is { } data)
                parts.Add(new ClipboardPart(form, data));
        return ClipboardForms.Of(parts, ProgramOf(owner));
    }, null);

    private List<string> Forms(Stopwatch clock) =>
        Ask(_properties.Atom("TARGETS"), clock) is { } names ? [.. MemoryMarshal.Cast<byte, long>(names).ToArray().Where(a => a != 0).Select(a => X.NameOf(_display, (nint)a))] : [];

    // Has the program that holds it put one form on this window.
    private byte[]? Ask(nint form, Stopwatch clock)
    {
        var into = _properties.Atom("TKS_CLIPBOARD");
        X.XDeleteProperty(_display, _window, into);
        X.XConvertSelection(_display, Clipboard, form, into, _window, 0);
        if (!Until(clock, (ref X.Event e) => e.Type == SelectionNotify && e.Form == form, out var answer) || answer.Put == 0)
            return null;
        if (_properties.Whole(_window, into, MostBytes, out var kind) is not { } data)
            return null;
        if (kind != _properties.Atom("INCR"))
            return data;
        // It comes in pieces, each when the one before was taken, and an empty one at the end.
        using var all = new MemoryStream();
        while (true)
        {
            X.XDeleteProperty(_display, _window, into);
            if (!Until(clock, (ref X.Event e) => e.Type == PropertyNotify && e.EventWindow == _window && e.PropertyName == into && e.PropertyState != PropertyDeleted, out _)
                || _properties.Whole(_window, into, MostBytes, out _) is not { } piece || all.Length + piece.Length > MostBytes)
                return null;
            if (piece.Length == 0)
                return all.ToArray();
            all.Write(piece);
        }
    }

    private delegate bool Is(ref X.Event e);

    // Other programs are answered meanwhile: the one that is waited for may be waiting for this one.
    private bool Until(Stopwatch clock, Is wanted, out X.Event e)
    {
        while (AnswersWithin - clock.Elapsed is var left && left > TimeSpan.Zero)
        {
            if (!Next(left, out e))
                continue;
            if (wanted(ref e))
                return true;
            Answer(ref e);
        }

        e = default;
        return false;
    }

    // The window that holds it is one nobody sees, of the same program as one that is open.
    private string ProgramOf(nint owner)
    {
        lock (_eyes.Gate)
            return _eyes.Properties.Numbers(_eyes.Root, "_NET_CLIENT_LIST").Select(w => (nint)w).FirstOrDefault(w => (w & ~OfOneProgram) == (owner & ~OfOneProgram)) is var its and not 0
                ? XWindows.ProgramOf(_eyes.Properties.Text(its, "WM_CLASS").Split('\0', StringSplitOptions.RemoveEmptyEntries).LastOrDefault() ?? "") : "";
    }

    // ---- giving --------------------------------------------------------------------------------

    public IClipboardOffer? Offer(ClipboardContent content, WindowInfo to) => On<IClipboardOffer?>(() => Take(new Given(content, ClipboardForms.Given(content, lent: true), to.Id)), null);

    public bool Restore(ClipboardContent content, uint ifStill) => On(() =>
    {
        if (_changes != ifStill)
            return false;
        if (content.Parts.Count > 0 || content.Text is not null || content.Files.Count > 0)
            return Take(new Given(content, ClipboardForms.Given(content, lent: false), 0)) is not null;
        // There was nothing.
        _given = null;
        X.XSetSelectionOwner(_display, Clipboard, 0, 0);
        Counted();
        return true;
    }, false);

    private Given? Take(Given given)
    {
        X.XSetSelectionOwner(_display, Clipboard, _window, 0);
        if (X.XGetSelectionOwner(_display, Clipboard) != _window)
            return null;
        _given = given;
        Counted();
        given.Changes = _changes;
        return given;
    }

    // The change is told like anybody else's, and is counted before anything is said of it.
    private void Counted()
    {
        var clock = Stopwatch.StartNew();
        if (Until(clock, (ref X.Event e) => e.Type == _changedEvent, out _))
            _changes++;
    }

    private void Give(ref X.Event asked)
    {
        var (by, form, into) = (asked.Requestor, asked.Target, asked.Into == 0 ? asked.Target : asked.Into);
        var given = false;
        if (_given is { } own)
        {
            if (form == _properties.Atom("TARGETS"))
            {
                const nint atoms = 4;
                long[] names = [form, .. own.Forms.Keys.Select(f => (long)_properties.Atom(f))];
                fixed (long* all = names)
                    X.XChangeProperty(_display, by, into, atoms, 32, Replaces, all, names.Length);
                given = true;
            }
            else if (own.Forms.FirstOrDefault(f => _properties.Atom(f.Key) == form).Value is { } made && Made(made) is { } data)
            {
                const nint propertyChange = 0x400000;
                if (data.Length > Piece)
                {
                    // Told that it comes in pieces, the program takes each off its window, which is when the next goes there.
                    X.XSelectInput(_display, by, propertyChange);
                    long size = data.Length;
                    X.XChangeProperty(_display, by, into, _properties.Atom("INCR"), 32, Replaces, &size, 1);
                    _sending[(by, into)] = (data, 0, form);
                }
                else
                    fixed (byte* all = data)
                        X.XChangeProperty(_display, by, into, form, 8, Replaces, (long*)all, data.Length);
                own.Read(by);
                given = true;
            }
        }

        var answer = new X.Event { Type = SelectionNotify, Answered = by, Selection = Clipboard, Form = form, Put = given ? into : 0, When = asked.At };
        X.XSendEvent(_display, by, 0, 0, ref answer);
        X.XFlush(_display);
    }

    private static byte[]? Made(Func<byte[]> how)
    {
        try
        {
            return how();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The file of a picture that has gone since.
            return null;
        }
    }

    private void Send((nint Window, nint Property) to, byte[] data, int at, nint form)
    {
        var length = Math.Min(Piece, data.Length - at);
        fixed (byte* all = data)
            X.XChangeProperty(_display, to.Window, to.Property, form, 8, Replaces, (long*)(all + at), length);
        X.XFlush(_display);
        // The empty one after the last says that it is over.
        if (length == 0)
            _sending.Remove(to);
        else
            _sending[to] = (data, at + length, form);
    }

    public void Dispose()
    {
        _ended = true;
        byte one = 1;
        _ = X.write(_wake[1], &one, 1);
        _thread.Join(TimeSpan.FromSeconds(2));
        _started.Dispose();
    }
}
