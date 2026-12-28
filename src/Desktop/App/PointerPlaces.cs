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
}

/// <summary>Where the bubble and the words around it are on the desktop, in its pixels.</summary>
public sealed record PointerPlaces(BubbleSpot? Bubble, IReadOnlyList<Area> Sides, Area Card)
{
    public PointerOver At(int x, int y) =>
        Bubble?.Holds(x, y) == true ? PointerOver.Bubble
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
