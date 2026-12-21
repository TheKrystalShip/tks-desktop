using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace TheKrystalShip.Desktop.Windows;

/// <summary>Presses keys as the keyboard of the focused window has them, and remembers which it holds.</summary>
[SupportedOSPlatform("windows10.0.19041")]
internal sealed unsafe class Keyboard
{
    private const uint Up = 0x2;
    private const uint Extended = 0x1;
    private const uint Unicode = 0x4;

    private static readonly Dictionary<string, ushort> Named = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ctrl"] = 0x11, ["control"] = 0x11, ["alt"] = 0x12, ["shift"] = 0x10, ["win"] = 0x5B, ["windows"] = 0x5B, ["super"] = 0x5B, ["meta"] = 0x5B,
        ["esc"] = 0x1B, ["escape"] = 0x1B, ["enter"] = 0x0D, ["return"] = 0x0D, ["tab"] = 0x09, ["backspace"] = 0x08, ["space"] = 0x20,
        ["home"] = 0x24, ["end"] = 0x23, ["insert"] = 0x2D, ["ins"] = 0x2D, ["delete"] = 0x2E, ["del"] = 0x2E,
        ["left"] = 0x25, ["up"] = 0x26, ["right"] = 0x27, ["down"] = 0x28,
        ["arrowleft"] = 0x25, ["arrowup"] = 0x26, ["arrowright"] = 0x27, ["arrowdown"] = 0x28,
        ["pageup"] = 0x21, ["pgup"] = 0x21, ["pagedown"] = 0x22, ["pgdn"] = 0x22, ["printscreen"] = 0x2C, ["menu"] = 0x5D, ["capslock"] = 0x14,
    };

    // The keys that share a scan code with the number pad and are told apart by a flag.
    private static readonly HashSet<ushort> ExtendedKeys = [0x21, 0x22, 0x23, 0x24, 0x25, 0x26, 0x27, 0x28, 0x2C, 0x2D, 0x2E, 0x5B, 0x5C, 0x5D];

    private readonly Lock _gate = new();
    private readonly List<(string Name, ushort[] Keys, nint Layout)> _held = [];

    public bool Has(string key) => Resolve(key, Layout()) is not null;

    /// <summary>Presses or lets go of a key. One already so is left: a name is held once, whoever lets go of it first.</summary>
    public void Set(string key, bool down)
    {
        lock (_gate)
        {
            var at = _held.FindIndex(h => h.Name.Equals(key, StringComparison.OrdinalIgnoreCase));
            if (down == at >= 0)
                return;
            if (!down)
            {
                Release(_held[at]);
                _held.RemoveAt(at);
                return;
            }

            var layout = Layout();
            var keys = Resolve(key, layout) ?? throw new ArgumentException($"There is no key '{key}'.", nameof(key));
            _held.Add((key, keys, layout));
            Send([.. keys.Select(k => Stroke(k, layout, true))]);
        }
    }

    public void ReleaseAll()
    {
        lock (_gate)
        {
            for (var i = _held.Count - 1; i >= 0; i--)
                Release(_held[i]);
            _held.Clear();
        }
    }

    private static void Release((string Name, ushort[] Keys, nint Layout) held) =>
        Send([.. held.Keys.Reverse().Select(k => Stroke(k, held.Layout, false))]);

    private static nint Layout() => Native.GetKeyboardLayout(Native.GetWindowThreadProcessId(Native.GetForegroundWindow(), out _));

    // The keys a name stands for: one, or with the modifiers its character takes on this keyboard.
    private static ushort[]? Resolve(string key, nint layout)
    {
        if (Named.TryGetValue(key, out var named))
            return [named];
        if (key.Length is 2 or 3 && key[0] is 'f' or 'F' && int.TryParse(key.AsSpan(1), out var number) && number is >= 1 and <= 24)
            return [(ushort)(0x6F + number)];
        if (key.Length != 1 || key[0] < ' ')
            return null;
        if (char.IsAsciiLetterOrDigit(key[0]))
            return [char.ToUpperInvariant(key[0])];
        var code = Native.VkKeyScanExW(key[0], layout);
        if (code == -1)
            return null;
        var keys = new List<ushort>();
        if ((code & 0x100) != 0) keys.Add(0x10);
        if ((code & 0x200) != 0) keys.Add(0x11);
        if ((code & 0x400) != 0) keys.Add(0x12);
        keys.Add((ushort)(code & 0xFF));
        return [.. keys];
    }

    private static Native.Input Stroke(ushort key, nint layout, bool down) => new()
    {
        Type = 1,
        What =
        {
            Key = new Native.KeyInput
            {
                Key = key,
                Scan = (ushort)Native.MapVirtualKeyExW(key, 0, layout),
                Flags = (down ? 0 : Up) | (ExtendedKeys.Contains(key) ? Extended : 0),
                Extra = Native.Marker,
            },
        },
    };

    public static void Type(Rune character)
    {
        Span<char> units = stackalloc char[2];
        var inputs = new List<Native.Input>();
        foreach (var unit in units[..character.EncodeToUtf16(units)])
            foreach (var flags in (ReadOnlySpan<uint>)[Unicode, Unicode | Up])
                inputs.Add(new Native.Input { Type = 1, What = { Key = new Native.KeyInput { Scan = unit, Flags = flags, Extra = Native.Marker } } });
        Send([.. inputs]);
    }

    public static void Send(ReadOnlySpan<Native.Input> inputs)
    {
        fixed (Native.Input* first = inputs)
        {
            if (Native.SendInput((uint)inputs.Length, first, sizeof(Native.Input)) != inputs.Length)
                throw new Win32Exception(Marshal.GetLastPInvokeError(), "Windows did not take the input.");
        }
    }
}
