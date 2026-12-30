using TheKrystalShip.Desktop.Captures;

namespace TheKrystalShip.Desktop.Screen;

/// <summary>A rectangle of the whole desktop, in physical pixels. A monitor left of or above the primary has negative coordinates.</summary>
public readonly record struct Area(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;

    public int Bottom => Y + Height;

    public bool IsEmpty => Width <= 0 || Height <= 0;

    public bool Contains(int x, int y) => x >= X && x < Right && y >= Y && y < Bottom;

    public Area Within(Area other)
    {
        var (x, y) = (Math.Max(X, other.X), Math.Max(Y, other.Y));
        return new Area(x, y, Math.Max(0, Math.Min(Right, other.Right) - x), Math.Max(0, Math.Min(Bottom, other.Bottom) - y));
    }

    public Area Around(Area other)
    {
        if (IsEmpty) return other;
        if (other.IsEmpty) return this;
        var (x, y) = (Math.Min(X, other.X), Math.Min(Y, other.Y));
        return new Area(x, y, Math.Max(Right, other.Right) - x, Math.Max(Bottom, other.Bottom) - y);
    }
}

/// <summary>A monitor, numbered from 1 with the primary first.</summary>
public sealed record MonitorInfo(int Number, Area Bounds, bool Primary, double Scale)
{
    /// <summary>The room it has for windows: without the taskbar.</summary>
    public Area Room { get; init; } = Bounds;
}

/// <summary>An open window.</summary>
/// <param name="Id">The system's handle of it.</param>
/// <param name="Title">What its title bar says.</param>
/// <param name="Program">The file name of its program, without <c>.exe</c>, in lower case.</param>
/// <param name="Class">Its window class.</param>
/// <param name="Bounds">Where it stands, without its shadow.</param>
/// <param name="Minimized">Whether it is out of sight: on the taskbar, or on another workspace.</param>
/// <param name="Elevated">Whether it runs as administrator, or could not be asked: the person's keys cannot be heard while it has the focus.</param>
/// <param name="Shell">Whether it is the desktop itself or the taskbar.</param>
/// <param name="Maximized">Whether it fills its monitor, as its button in the title bar makes it.</param>
/// <param name="KeepsSize">Whether its size cannot be changed, as that of most dialogs.</param>
public sealed record WindowInfo(
    nint Id, string Title, string Program, string Class, Area Bounds, bool Minimized = false, bool Elevated = false, bool Shell = false,
    bool Maximized = false, bool KeepsSize = false)
{
    /// <summary>The process of its program; 0 where nobody asks for it.</summary>
    public uint Process { get; init; }

    /// <summary>The workspace it is on, by the name the person knows it by; null where there are none, and for one that is on none.</summary>
    public string? Workspace { get; init; }

    /// <summary>Where its program draws in it: without the title bar its desktop puts around it.</summary>
    public Area Inside { get => field.IsEmpty ? Bounds : field; init; }

    /// <summary>What sort of window it is, as the desktop it stands on tells one.</summary>
    public WindowSort Sort { get; init; }

    /// <summary>Whether its title says that what was written in it is not saved, as editors do with a star before it.</summary>
    public bool Unsaved => Title.Length > 1 && Title[0] == '*' && !char.IsWhiteSpace(Title[1]);
}

/// <summary>The sorts of windows whose common things are done alike, whichever program they are of.</summary>
public enum WindowSort
{
    Other,

    /// <summary>One that shows what is in a folder.</summary>
    Folder,

    /// <summary>Another one of the program that shows folders.</summary>
    OfFolders,

    Browser,

    Editor,
}

public enum Standing
{
    Minimized,
    Maximized,

    /// <summary>One step back: from the taskbar to how it was, from filling the monitor to its own size.</summary>
    Restored,
}

public enum MouseButton
{
    Left,
    Right,
}

/// <summary>The monitors and what they show. What is asked of it is answered at once.</summary>
public interface IScreen
{
    IReadOnlyList<MonitorInfo> Monitors();

    /// <summary>What an area of the desktop shows, for the model: without this program's own bubble.</summary>
    Frame Capture(Area area);

    /// <summary>What an area shows, to compare with another glance at it. The part the bubble covers is said to be covered.</summary>
    Frame Glance(Area area);

    /// <summary>Both at once, of one moment: the picture for the model, and the one that later glances are compared with.</summary>
    (Frame Shown, Frame Seen) Look(Area area);

    /// <summary>Films areas of the desktop as pictures of one size. A film takes many a second, so it keeps what it needs for that.</summary>
    IFilm Film(Area area, int width, int height);
}

/// <summary>What is open, and which window is in front.</summary>
public interface IWindows
{
    /// <summary>The window that has the focus, or null when none has.</summary>
    WindowInfo? Focused();

    /// <summary>The open windows a person could switch to, the front one first.</summary>
    IReadOnlyList<WindowInfo> All();

    /// <summary>The top-level window at a point, or null.</summary>
    WindowInfo? At(int x, int y);

    /// <summary>What <paramref name="window"/> has open beside itself (a menu, a drop-down list): the areas they cover.</summary>
    IReadOnlyList<Area> Popups(WindowInfo window);

    /// <summary>Where the system tells of windows and menus as they come and go; null where it does not, and they have to be looked for.</summary>
    WindowSignals? Signals { get; }

    /// <summary>Asks the system to bring a window to the front, from wherever it is out of sight.</summary>
    void Bring(WindowInfo window);

    /// <summary>Asks a window to close, as its button in the title bar does: its program may ask something first, or stay.</summary>
    void Close(WindowInfo window);
}

/// <summary>The pointer and the keyboard. What is asked of it is done at once.</summary>
public interface IHands
{
    void MoveTo(int x, int y);

    /// <summary>Presses and releases a button where the pointer is, <paramref name="count"/> times as one multiple click.</summary>
    void Click(MouseButton button, int count);

    void Button(MouseButton button, bool down);

    /// <summary>Turns the wheel: up for a positive number of notches.</summary>
    void Wheel(int notches);

    /// <summary>Whether a key of this name exists on the keyboard of the focused window.</summary>
    bool HasKey(string key);

    void Key(string key, bool down);

    /// <summary>The keys held now that turn others into shortcuts, by name: the person's, while this program holds none.</summary>
    IReadOnlyList<string> Held();

    /// <summary>Types one character, whatever the keyboard's layout.</summary>
    void Type(System.Text.Rune character);

    /// <summary>Releases every key and button this program holds down.</summary>
    void ReleaseAll();

    /// <summary>How long nobody has used the mouse or the keyboard, this program among them.</summary>
    TimeSpan Still();
}

/// <summary>The programs of the computer, and the opening of things.</summary>
public interface IPrograms
{
    /// <summary>The programs of this computer's menu, by name.</summary>
    IReadOnlyList<string> Names();

    /// <summary>Starts a program by the name a person calls it; false when there is none of that name.</summary>
    bool Open(string program);

    /// <summary>Opens a folder, or a file in the program the system has for it; false when it has none.</summary>
    bool OpenPath(string path);

    /// <summary>Opens an address in the person's browser; false when the system has nothing to open it with.</summary>
    bool OpenAddress(Uri address);
}

/// <summary>What stands in a window, as its program names it. Each question may take a second or two, and nothing is done to the window by asking.</summary>
public interface INames
{
    /// <summary>What stands in a window and in the menus it has open, in the program's order. Empty when the program says nothing of it.</summary>
    IReadOnlyList<ControlInfo> Controls(WindowInfo window);

    /// <summary>The words of a page that <see cref="Controls"/> leaves out and where they stand, one text for each part of it; empty where it leaves none out.</summary>
    IReadOnlyList<ControlInfo> Written(WindowInfo window);

    /// <summary>The pictures, the tables and the groups of a window. Empty when its program says nothing of them.</summary>
    IReadOnlyList<ShapeInfo> Shapes(WindowInfo window);

    /// <summary>The parts of a window and of the menus it has open that scroll up and down. Empty when the program says nothing of it.</summary>
    IReadOnlyList<ScrollPart> Scrolling(WindowInfo window);

    /// <summary>The text that is selected in a window, empty when none is; null when its program does not say, and never what a password field holds.</summary>
    string? Selected(WindowInfo window);

    /// <summary>Whether the cursor of a window stands before the first word of a text that has words, with nothing selected, as it does in a document just opened.</summary>
    bool CursorAtStart(WindowInfo window);
}

/// <summary>The size and the place of windows. A window manager that tiles them sees to that itself.</summary>
public interface IArranger
{
    /// <summary>Asks a window to be minimized or maximized, or to come back from it. A dialog is minimized with the window it belongs to.</summary>
    void Stand(WindowInfo window, Standing how);

    /// <summary>Asks a window that is neither minimized nor maximized to stand on an area, which is where it is seen to, without its shadow.</summary>
    void Put(WindowInfo window, Area area);
}

/// <summary>What plays on the computer, whatever window it is in.</summary>
public interface IMedia
{
    /// <summary>What plays or is paused. It may take a second or two.</summary>
    IReadOnlyList<Playing> Now();

    /// <summary>Asks a program to do something with what plays in it; false when it cannot. It may take a moment until it has.</summary>
    bool Ask(Playing playing, MediaActs act);
}

/// <summary>Writes films into files.</summary>
public interface IVideo
{
    /// <summary>Begins an MP4 with no sound.</summary>
    /// <exception cref="PlatformNotSupportedException">This computer has nothing to write one with; the message says what is missing.</exception>
    IClipWriter Begin(string path, int width, int height, int perSecond);
}

/// <summary>What the system knows of files that are about to be deleted past the recycle bin.</summary>
public interface IBin
{
    /// <summary>Whether a window is the system's question whether to delete files for good.</summary>
    bool AsksToDeleteForGood(WindowInfo window);

    /// <summary>
    /// Whether pressing or clicking <paramref name="what"/> in a window would delete files for good with no question asked, as it does
    /// where the recycle bin is switched off. <paramref name="what"/> is a chord of keys or the name of the thing clicked.
    /// </summary>
    bool DeletesUnasked(WindowInfo window, string what);
}
