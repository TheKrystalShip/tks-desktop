namespace TheKrystalShip.Desktop.Screen;

/// <summary>A side of the screen a tile can have to itself.</summary>
public enum Side
{
    Left,
    Right,
    Top,
    Bottom,
}

/// <summary>How a window stands where a manager gives each a tile.</summary>
/// <param name="Workspace">The workspace it is on; null for one that is kept out of sight.</param>
/// <param name="Alone">No other window has a tile on that workspace, so it has all of it.</param>
/// <param name="Has">The side it has to itself, from one end to the other; null when others share it.</param>
public sealed record TileStand(string? Workspace, bool Full = false, bool Floats = false, bool Alone = false, Side? Has = null);

/// <summary>
/// A window manager that lays the windows out itself: a window is not put on a place but moved among the others, onto another workspace, or taken out of the tiles. Each call
/// is done when it returns. One the manager refuses throws <see cref="InvalidOperationException"/>, with its words.
/// </summary>
public interface ITiles
{
    /// <summary>How a window stands; null for one the manager does not know.</summary>
    TileStand? Of(WindowInfo window);

    /// <summary>The workspaces there are, by the names the person's shortcuts go by, in their order.</summary>
    IReadOnlyList<string> Workspaces();

    /// <summary>The one on the screen.</summary>
    string Shown();

    /// <summary>Shows a workspace, which is made when there is none of that name.</summary>
    void Show(string workspace);

    /// <summary>Moves a window onto a workspace, which is not shown for it.</summary>
    void Send(WindowInfo window, string workspace);

    /// <summary>Moves a window onto the workspace that a monitor shows.</summary>
    void Send(WindowInfo window, MonitorInfo monitor);

    /// <summary>Moves a tile one step to a side, past a neighbour or in among several.</summary>
    void Step(WindowInfo window, Side side);

    /// <summary>Has a tile take a part of the screen, in percent, across or from top to bottom.</summary>
    void Size(WindowInfo window, bool across, int percent);

    /// <summary>Has a window fill the monitor, over the bar and the others, or ends that.</summary>
    void Fill(WindowInfo window, bool on);

    /// <summary>Takes a window out of the tiles, onto an area over them, or into the middle at a size of its own.</summary>
    void Float(WindowInfo window, Area? on);

    /// <summary>Gives a window a tile again.</summary>
    void Tile(WindowInfo window);

    /// <summary>Takes a window out of sight. It stays open, and comes back when it is brought to the front.</summary>
    void Hide(WindowInfo window);
}
