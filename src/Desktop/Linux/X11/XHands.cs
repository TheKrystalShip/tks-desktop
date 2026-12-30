using System.Runtime.Versioning;
using System.Text;

using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Linux.X11;

/// <summary>The pointer and the keyboard of an X11 session, over a connection of their own.</summary>
[SupportedOSPlatform("linux")]
internal sealed unsafe class XHands : IHands, IDisposable
{
    private readonly Lock _hands = new();
    private readonly nint _act = X.Connect();
    private readonly XKeyboard _keyboard;
    private readonly HashSet<MouseButton> _held = [];

    public XHands() => _keyboard = new XKeyboard(_act);

    private void Act(Action input)
    {
        lock (_hands)
        {
            input();
            X.XSync(_act, 0);
        }
    }

    public void MoveTo(int x, int y) => Act(() => X.XTestFakeMotionEvent(_act, -1, x, y, 0));

    private static uint Number(MouseButton button) => button == MouseButton.Left ? 1u : 3u;

    public void Click(MouseButton button, int count) => Act(() =>
    {
        for (var i = 0; i < count; i++)
        {
            X.XTestFakeButtonEvent(_act, Number(button), 1, 0);
            X.XTestFakeButtonEvent(_act, Number(button), 0, 0);
        }
    });

    public void Button(MouseButton button, bool down) => Act(() =>
    {
        if (down ? _held.Add(button) : _held.Remove(button))
            X.XTestFakeButtonEvent(_act, Number(button), down ? 1 : 0, 0);
    });

    // The wheel is two buttons, pressed once a notch.
    public void Wheel(int notches) => Act(() =>
    {
        for (var i = 0; i < Math.Abs(notches); i++)
        {
            X.XTestFakeButtonEvent(_act, notches > 0 ? 4u : 5u, 1, 0);
            X.XTestFakeButtonEvent(_act, notches > 0 ? 4u : 5u, 0, 0);
        }
    });

    public bool HasKey(string key)
    {
        lock (_hands)
            return _keyboard.Has(key);
    }

    public void Key(string key, bool down) => Act(() => _keyboard.Set(key, down));

    public IReadOnlyList<string> Held()
    {
        nint root, child;
        int rootX, rootY, x, y;
        uint mask;
        lock (_hands)
            X.XQueryPointer(_act, X.XDefaultRootWindow(_act), &root, &child, &rootX, &rootY, &x, &y, &mask);
        var held = mask;
        // By X's masks: Mod1 is Alt and Mod4 the Windows key, on every keyboard map a desktop ships.
        return [.. new[] { (4u, "Ctrl"), (8u, "Alt"), (1u, "Shift"), (64u, "the Windows key") }.Where(k => (held & k.Item1) != 0).Select(k => k.Item2)];
    }

    public void Type(Rune character) => Act(() => _keyboard.Type(character));

    public void ReleaseAll() => Act(() =>
    {
        _keyboard.ReleaseAll();
        foreach (var button in _held)
            X.XTestFakeButtonEvent(_act, Number(button), 0, 0);
        _held.Clear();
    });

    public TimeSpan Still()
    {
        lock (_hands)
            return XIdle.Of(_act);
    }

    public void Dispose() => Act(_keyboard.Restore);
}
