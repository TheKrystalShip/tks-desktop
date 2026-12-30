using TheKrystalShip.Desktop.Bubble;
using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.App;

/// <summary>What of the assistant the person's mouse is on.</summary>
public enum PointerOver
{
    Nothing,
    Bubble,

    /// <summary>The words beside the bubble, which are seen through while the mouse is there.</summary>
    Side,

    /// <summary>The last exchange, which has a button.</summary>
    Card,

    /// <summary>The speaker at the bubble's foot, which takes the voice away and brings it back.</summary>
    Voice,

    /// <summary>The stop at its other foot.</summary>
    Stop,
}

/// <summary>Where the bubble and the words around it are on the desktop, in its pixels.</summary>
/// <param name="Voice">The speaker, with some room around it: the bubble lies behind both, and a press beside them is one on the microphone.</param>
/// <param name="Stop">The stop, the same.</param>
/// <param name="Crosses">Those of the card that end a wait, in their order.</param>
public sealed record PointerPlaces(BubbleSpot? Bubble, IReadOnlyList<Area> Sides, Area Card, Area Voice = default, Area Stop = default, IReadOnlyList<Area>? Crosses = null)
{
    /// <summary>Which cross of the card is at a place; none is -1.</summary>
    public int CrossAt(int x, int y)
    {
        for (var i = 0; i < (Crosses?.Count ?? 0); i++)
            if (Crosses![i].Contains(x, y))
                return i;
        return -1;
    }

    public PointerOver At(int x, int y) =>
        Voice.Contains(x, y) ? PointerOver.Voice
        : Stop.Contains(x, y) ? PointerOver.Stop
        : Bubble?.Holds(x, y) == true ? PointerOver.Bubble
        : Card.Contains(x, y) ? PointerOver.Card
        : Sides.Any(s => s.Contains(x, y)) ? PointerOver.Side
        : PointerOver.Nothing;

    /// <summary>A place of the page as it stands on the desktop.</summary>
    /// <param name="window">The window the page fills.</param>
    /// <param name="scale">How many pixels of the desktop one of the page's takes.</param>
    public static Area OnDesktop(PagePlace? place, Area window, double scale) =>
        place is null
            ? default
            : new Area(window.X + (int)(place.X * scale), window.Y + (int)(place.Y * scale), (int)Math.Ceiling(place.Width * scale), (int)Math.Ceiling(place.Height * scale));
}
