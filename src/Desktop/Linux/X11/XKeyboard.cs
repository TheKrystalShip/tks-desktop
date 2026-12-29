using System.Runtime.Versioning;
using System.Text;

namespace TheKrystalShip.Desktop.Linux.X11;

/// <summary>Presses keys through the X server's test device, and remembers which it holds.</summary>
[SupportedOSPlatform("linux")]
internal sealed unsafe class XKeyboard(nint display)
{
    private const nuint Shift = 0xFFE1;

    private static readonly Dictionary<string, nuint> Named = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ctrl"] = 0xFFE3, ["control"] = 0xFFE3, ["alt"] = 0xFFE9, ["shift"] = Shift, ["win"] = 0xFFEB, ["windows"] = 0xFFEB, ["super"] = 0xFFEB, ["meta"] = 0xFFEB,
        ["mod"] = 0xFFEB, ["esc"] = 0xFF1B, ["escape"] = 0xFF1B, ["enter"] = 0xFF0D, ["return"] = 0xFF0D, ["tab"] = 0xFF09, ["backspace"] = 0xFF08, ["space"] = 0x20,
        ["home"] = 0xFF50, ["end"] = 0xFF57, ["insert"] = 0xFF63, ["ins"] = 0xFF63, ["delete"] = 0xFFFF, ["del"] = 0xFFFF,
        ["left"] = 0xFF51, ["up"] = 0xFF52, ["right"] = 0xFF53, ["down"] = 0xFF54,
        ["arrowleft"] = 0xFF51, ["arrowup"] = 0xFF52, ["arrowright"] = 0xFF53, ["arrowdown"] = 0xFF54,
        ["pageup"] = 0xFF55, ["pgup"] = 0xFF55, ["pagedown"] = 0xFF56, ["pgdn"] = 0xFF56, ["printscreen"] = 0xFF61, ["menu"] = 0xFF67, ["capslock"] = 0xFFE5,
    };

    private readonly List<(string Name, byte[] Codes)> _held = [];

    // The spare keys given a character this keyboard lacks, the one given first at the front.
    private readonly List<(byte Code, nuint Symbol)> _lent = [];

    /// <summary>The key a name or a character has in X's own numbering, or null.</summary>
    internal static nuint? Symbol(string key)
    {
        if (Named.TryGetValue(key, out var named))
            return named;
        if (key.Length is 2 or 3 && key[0] is 'f' or 'F' && int.TryParse(key.AsSpan(1), out var number) && number is >= 1 and <= 24)
            return (nuint)(0xFFBD + number);
        return Rune.TryGetRuneAt(key, 0, out var rune) && rune.Utf16SequenceLength == key.Length ? Symbol(rune) : null;
    }

    internal static nuint? Symbol(Rune rune) => rune.Value switch
    {
        < 0x20 or (>= 0x7F and < 0xA0) => null,
        <= 0xFF => (nuint)rune.Value,
        _ => 0x01000000u | (nuint)rune.Value,
    };

    public bool Has(string key) => Symbol(key) is { } symbol && Find(symbol) is not null;

    public void Set(string key, bool down)
    {
        var at = _held.FindIndex(h => h.Name.Equals(key, StringComparison.OrdinalIgnoreCase));
        if (down == at >= 0)
            return;
        if (!down)
        {
            Release(_held[at].Codes);
            _held.RemoveAt(at);
        }
        else
        {
            var codes = Symbol(key) is { } symbol ? Find(symbol) : null;
            if (codes is null)
                throw new ArgumentException($"There is no key '{key}'.", nameof(key));
            _held.Add((key, codes));
            foreach (var code in codes)
                X.XTestFakeKeyEvent(display, code, 1, 0);
        }

        X.XSync(display, 0);
    }

    public void ReleaseAll()
    {
        for (var i = _held.Count - 1; i >= 0; i--)
            Release(_held[i].Codes);
        _held.Clear();
        X.XSync(display, 0);
    }

    private void Release(byte[] codes)
    {
        foreach (var code in codes.Reverse())
            X.XTestFakeKeyEvent(display, code, 0, 0);
    }

    public void Type(Rune character)
    {
        if (Symbol(character) is not { } symbol)
            return;
        var codes = Find(symbol) ?? [Lend(symbol)];
        foreach (var code in codes)
            X.XTestFakeKeyEvent(display, code, 1, 0);
        Release(codes);
        X.XSync(display, 0);
    }

    // The keys that give a symbol: one, or Shift with one.
    private byte[]? Find(nuint symbol)
    {
        byte? plain = null, shifted = null, shift = null;
        Each((code, symbols) =>
        {
            if (symbols[0] == symbol) plain ??= code;
            else if (symbols.Length > 1 && symbols[1] == symbol) shifted ??= code;
            if (symbols[0] == Shift) shift ??= code;
        });
        return plain is { } key ? [key] : shifted is { } with && shift is { } modifier ? [modifier, with] : null;
    }

    private delegate void EachKey(byte code, ReadOnlySpan<nuint> symbols);

    private void Each(EachKey key)
    {
        X.XDisplayKeycodes(display, out var least, out var most);
        var map = X.XGetKeyboardMapping(display, (byte)least, most - least + 1, out var width);
        try
        {
            for (var code = least; code <= most; code++)
                key((byte)code, new ReadOnlySpan<nuint>(map + (code - least) * width, width));
        }
        finally
        {
            X.XFree((nint)map);
        }
    }

    // X sends which key was pressed and not which character, so a character no key has is given to a spare key first. The
    // program that reads it looks the key up when it gets there, so a key keeps its character for as long as others are spare.
    private byte Lend(nuint symbol)
    {
        var spare = new List<byte>();
        Each((code, symbols) =>
        {
            if (symbols.IndexOfAnyExcept((nuint)0) < 0) spare.Add(code);
        });
        byte lent;
        if (spare.Count > 0)
        {
            lent = spare[^1];
        }
        else if (_lent.Count > 0)
        {
            Thread.Sleep(40);
            lent = _lent[0].Code;
            _lent.RemoveAt(0);
        }
        else
        {
            throw new InvalidOperationException("This keyboard has no spare key for a character it lacks.");
        }

        Give(lent, symbol);
        _lent.Add((lent, symbol));
        return lent;
    }

    private void Give(byte code, nuint symbol)
    {
        var both = stackalloc nuint[2] { symbol, symbol };
        X.XChangeKeyboardMapping(display, code, 2, both, 1);
        X.XSync(display, 0);
    }

    /// <summary>Leaves the person's keyboard as it was found.</summary>
    public void Restore()
    {
        foreach (var (code, _) in _lent)
            Give(code, 0);
        _lent.Clear();
    }
}
