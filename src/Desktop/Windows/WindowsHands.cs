using System.Runtime.Versioning;
using System.Text;

using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Windows;

/// <summary>The pointer and the keyboard, by the input Windows takes for a mouse's and a keyboard's.</summary>
[SupportedOSPlatform("windows10.0.19041")]
internal sealed class WindowsHands : IHands
{
    private readonly Keyboard _keyboard = new();

    public TimeSpan Still() => Waits.Still();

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
}
