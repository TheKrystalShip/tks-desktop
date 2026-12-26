namespace TheKrystalShip.Desktop.Screen;

/// <summary>A part of a window that scrolls up and down, as its program tells of it.</summary>
/// <param name="Name">Its name, which may be empty.</param>
/// <param name="Area">Where it stands, in the desktop's pixels.</param>
/// <param name="Position">How far down it is, from 0 to 100.</param>
/// <param name="Seen">How much of all that is in it shows at once, of 100.</param>
public sealed record ScrollPart(string Name, Area Area, double Position, double Seen)
{
    // It may stop a hair before its end.
    private const double Hair = 0.02;

    private double Rest => Area.Height * (100 / Seen - 1);

    /// <summary>How many pixels stand above what shows. It holds when more is loaded below, as the share of the whole does not.</summary>
    public double Above => Position / 100 * Rest;

    /// <summary>How many pixels stand below what shows.</summary>
    public double Below => Rest - Above;

    /// <summary>Whether there is more in it that way.</summary>
    public bool Goes(bool down) => (down ? Below : Above) > Area.Height * Hair;
}
