using TheKrystalShip.Desktop.Captures;
using TheKrystalShip.Desktop.Clipboards;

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
    /// <summary>Whether its title says that what was written in it is not saved, as editors do with a star before it.</summary>
    public bool Unsaved => Title.Length > 1 && Title[0] == '*' && !char.IsWhiteSpace(Title[1]);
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

/// <summary>The screen, the pointer, the keyboard and the windows of the computer. What it does is done at once and is not asked about.</summary>
public interface IDesktop
{
    IReadOnlyList<MonitorInfo> Monitors();

    /// <summary>The window that has the focus, or null when none has.</summary>
    WindowInfo? Focused();

    /// <summary>The open windows a person could switch to, the front one first.</summary>
    IReadOnlyList<WindowInfo> Windows();

    /// <summary>The top-level window at a point, or null.</summary>
    WindowInfo? At(int x, int y);

    /// <summary>What <paramref name="window"/> has open beside itself (a menu, a drop-down list): the areas they cover.</summary>
    IReadOnlyList<Area> Popups(WindowInfo window);

    /// <summary>
    /// What stands in a window and in the menus it has open, as its program names it, in the program's order. Empty when the
    /// program or the system says nothing of it. It may take a second or two, and nothing is done to the window by asking.
    /// </summary>
    IReadOnlyList<ControlInfo> Controls(WindowInfo window) => [];

    /// <summary>
    /// The parts of a window and of the menus it has open that scroll up and down, as its program tells of them. Empty when the program or
    /// the system says nothing of it. It takes as long as <see cref="Controls"/>.
    /// </summary>
    IReadOnlyList<ScrollPart> Scrolling(WindowInfo window) => [];

    /// <summary>Whether a window is the system's question whether to delete files for good, past the recycle bin.</summary>
    bool AsksToDeleteForGood(WindowInfo window) => false;

    /// <summary>
    /// Whether pressing or clicking <paramref name="what"/> in a window would delete files for good with no question asked, as it does
    /// where the recycle bin is switched off. <paramref name="what"/> is a chord of keys or the name of the thing clicked.
    /// </summary>
    bool DeletesUnasked(WindowInfo window, string what) => false;

    /// <summary>Where the system tells of windows and menus as they come and go; null where it does not, and they have to be looked for.</summary>
    WindowSignals? Signals => null;

    /// <summary>The system's clipboard; null where the assistant has none of its own.</summary>
    IClipboard? Clipboard => null;

    /// <summary>The text that is selected in a window, empty when none is; null when its program does not say, and never what a password field holds. It takes as long as <see cref="Controls"/>.</summary>
    string? Selected(WindowInfo window) => null;

    /// <summary>Whether the cursor of a window stands before the first word of a text that has words, with nothing selected, as it does in a document just opened. It takes as long as <see cref="Controls"/>.</summary>
    bool CursorAtStart(WindowInfo window) => false;

    /// <summary>Whether the system knows what plays on the computer, and can ask it to pause or go on.</summary>
    bool KnowsMedia => false;

    /// <summary>What plays on the computer or is paused, whatever window it is in. It may take as long as <see cref="Controls"/>.</summary>
    IReadOnlyList<Playing> Media() => [];

    /// <summary>Asks a program to do something with what plays in it; false when it cannot. It may take a moment until it has.</summary>
    bool Ask(Playing playing, MediaActs act) => false;

    /// <summary>What an area of the desktop shows, for the model: without this program's own bubble.</summary>
    Frame Capture(Area area);

    /// <summary>What an area shows, to compare with another glance at it. The part the bubble covers is said to be covered.</summary>
    Frame Glance(Area area) => Capture(area);

    /// <summary>Both at once, of one moment: the picture for the model, and the one that later glances are compared with.</summary>
    (Frame Shown, Frame Seen) Look(Area area)
    {
        var one = Capture(area);
        return (one, one);
    }

    /// <summary>The pictures, the tables and the groups of a window, as its program tells of them. Empty when it says nothing. It takes as long as <see cref="Controls"/>.</summary>
    IReadOnlyList<ShapeInfo> Shapes(WindowInfo window) => [];

    /// <summary>Films areas of the desktop as pictures of one size. A film takes many a second, so it keeps what it needs for that.</summary>
    IFilm Film(Area area, int width, int height) => new PlainFilm(this, width, height);

    /// <summary>Writes an MP4 with no sound.</summary>
    /// <exception cref="PlatformNotSupportedException">This system has nothing to write one with; the message says what is missing.</exception>
    IClipWriter Video(string path, int width, int height, int perSecond) => throw new PlatformNotSupportedException("This computer has nothing to write a video with.");

    /// <summary>Asks the system to bring a window to the front, from wherever it is out of sight.</summary>
    void Bring(WindowInfo window);

    /// <summary>Asks a window to close, as its button in the title bar does: its program may ask something first, or stay.</summary>
    void Close(WindowInfo window);

    /// <summary>Whether windows can be minimized, maximized and placed here. A window manager that tiles them does that itself.</summary>
    bool Arranges => false;

    /// <summary>Asks a window to be minimized or maximized, or to come back from it. A dialog is minimized with the window it belongs to.</summary>
    void Stand(WindowInfo window, Standing how)
    {
    }

    /// <summary>Asks a window that is neither minimized nor maximized to stand on an area, which is where it is seen to, without its shadow.</summary>
    void Put(WindowInfo window, Area area)
    {
    }

    /// <summary>The programs of this computer's menu, by name.</summary>
    IReadOnlyList<string> Programs();

    /// <summary>Starts a program by the name a person calls it; false when there is none of that name.</summary>
    bool Open(string program);

    /// <summary>Opens a folder, or a file in the program the system has for it; false when it has none.</summary>
    bool OpenPath(string path);

    /// <summary>Opens an address in the person's browser; false when the system has nothing to open it with.</summary>
    bool OpenAddress(Uri address);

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
}
