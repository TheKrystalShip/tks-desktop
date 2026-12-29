namespace TheKrystalShip.Desktop.Screen;

public enum ShapeKind
{
    Picture,
    Table,

    /// <summary>What holds others that belong together, such as the parts of a chart.</summary>
    Group,
}

/// <summary>A thing of a window that is looked at and not worked with, as its program tells of it, with or without a name.</summary>
/// <param name="Area">Where it stands, in the desktop's pixels, cut to what its window shows of it.</param>
public sealed record ShapeInfo(ShapeKind Kind, Area Area, string Name);
