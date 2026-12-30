using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Waiting;

namespace TheKrystalShip.Desktop.Linux.X11;

/// <summary>The windows that ask for attention on X11: they say so in their hints until they are looked at, so they are read as they are asked for.</summary>
[SupportedOSPlatform("linux")]
internal sealed class XAttention(XEyes eyes, XWindows windows) : IAttention
{
    private readonly Dictionary<nint, DateTimeOffset> _wanting = [];

    // They are looked for, and nothing tells of them.
    public event Action? Stirred { add { } remove { } }

    public IReadOnlyDictionary<nint, DateTimeOffset> Now()
    {
        const long urgent = 1 << 8;
        lock (eyes.Gate)
        {
            var asks = windows.All().Select(w => w.Id)
                .Where(w => (eyes.Properties.Numbers(w, "WM_HINTS") is [var flags, ..] && (flags & urgent) != 0) || eyes.Properties.Numbers(w, "_NET_WM_STATE").Contains(eyes.Properties.Atom("_NET_WM_STATE_DEMANDS_ATTENTION"))).ToHashSet();
            foreach (var gone in _wanting.Keys.Where(w => !asks.Contains(w)).ToList())
                _wanting.Remove(gone);
            foreach (var window in asks)
                _wanting.TryAdd(window, DateTimeOffset.UtcNow);
            return new Dictionary<nint, DateTimeOffset>(_wanting);
        }
    }

    public void Dispose()
    {
    }
}
