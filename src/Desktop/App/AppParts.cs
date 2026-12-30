using System.Diagnostics;

using TheKrystalShip.Desktop.Bubble;
using TheKrystalShip.Desktop.Screen;
using TheKrystalShip.Desktop.Stop;

namespace TheKrystalShip.Desktop.App;

/// <summary>The app's own loop on the thread it was made on, the icon beside the clock, and what is said and asked with no page.</summary>
internal interface IAppWindow : IDisposable
{
    /// <summary>Asked to show the menu.</summary>
    Action? Menu { get; set; }

    /// <summary>Has the app's thread do something, from any thread.</summary>
    void Do(Action what);

    /// <summary>Handles what comes until <see cref="Quit"/>.</summary>
    void Run();

    void Quit();

    /// <summary>Shows a menu where the pointer is and answers the place of what was chosen, or -1. One with no text is a line between the others.</summary>
    int Choose(params (string Text, bool Usable)[] items);

    /// <summary>Says something in a window of its own, and waits until it was read.</summary>
    void Tell(string problem);
}

/// <summary>A page in a web view, which hears and speaks.</summary>
internal interface IPageView : IDisposable
{
    void Tell(string json);
}

/// <summary>The window of the words beside the bubble: see-through where its page draws nothing, over every other window, and no click stops at it.</summary>
internal interface IPageWindow : IDisposable
{
    /// <summary>Where it stands on the desktop.</summary>
    Area Area { get; }

    /// <summary>How many pixels of the desktop one of the page's takes.</summary>
    double Scale { get; }

    /// <summary>Stands it on a monitor; true when its place or its size is another one than before.</summary>
    bool Stand(MonitorInfo monitor);

    /// <summary>Opens a page in it.</summary>
    /// <param name="heard">Told each message of the page, as JSON.</param>
    /// <param name="failed">Told why, when it cannot be shown or its browser has gone.</param>
    IPageView Open(Uri page, Action<string> heard, Action<string> failed);

    /// <summary>Puts a text on the clipboard.</summary>
    void Copy(string text);
}

/// <summary>The app's one ordinary window, with a page of the front's in it.</summary>
internal interface ISettingsWindow : IPageView
{
    /// <summary>Brings it before the person, also when it was minimised.</summary>
    void Front();

    /// <summary>What surrounds the page is dark or light, as the page is.</summary>
    void Dark(bool dark);
}

/// <param name="Title">What its title bar says.</param>
/// <param name="Monitor">The one it opens on.</param>
/// <param name="Heard">Told each message of the page.</param>
/// <param name="Fronted">Told when the person comes back to it.</param>
/// <param name="Closed">Told when the person has closed it; it is to be disposed of then.</param>
internal sealed record SettingsAsked(string Title, MonitorInfo Monitor, Uri Page, Action<string> Heard, Action Fronted, Action Closed);

/// <summary>What the app asks the person with the system's own means, and what it finds of theirs.</summary>
internal interface IPerson
{
    /// <summary>The search path as it is now: this process has the one from its start.</summary>
    string SearchPath { get; }

    /// <summary>Whether the system starts this very program as the person signs in; null where nothing on it does so.</summary>
    bool? StartsAtSignIn { get; set; }

    /// <summary>What to do when the system does not let the app hear.</summary>
    string MicrophoneBlocked { get; }

    void OpenMicrophoneSettings();

    /// <summary>Has the person pick a file of a kind; null when they leave it.</summary>
    string? Pick(ISettingsWindow owner, string title, string kind, string pattern);

    string? PickFolder(ISettingsWindow owner, string title);

    /// <summary>The same for a program's file.</summary>
    string? PickProgram(ISettingsWindow owner);

    /// <summary>What people call the program of a file.</summary>
    string NameOf(string file);

    /// <summary>What people call the program of a window.</summary>
    string NameOf(WindowInfo window);

    /// <summary>The folders most people keep things in, by the name they are called by, wherever they stand.</summary>
    IReadOnlyList<(string Name, string Path)> KnownFolders();

    /// <summary>Has the system open a file, a folder or an address with what the person uses for it; false when it knows no way to.</summary>
    bool Open(string what);

    /// <summary>Shows a file in its folder.</summary>
    void Show(string file);

    /// <summary>How long nobody has used the mouse or the keyboard.</summary>
    TimeSpan Still();
}

/// <summary>What the computer has for a model.</summary>
internal interface IMachine
{
    /// <summary>The card a model would run on; null when there is none.</summary>
    GraphicsCard? Card();

    /// <summary>The bytes of the computer's memory that nothing uses.</summary>
    long FreeMemory();

    /// <summary>Where the models go when nobody says otherwise.</summary>
    string ModelsFolder();
}

/// <summary>A secret of the person's in a file that nobody else on this computer reads.</summary>
internal interface ISecrets
{
    void Write(string file, string secret);

    /// <summary>Null where there is none, or it cannot be read by this person any more.</summary>
    string? Read(string file);
}

/// <summary>What the programs the app starts hang on: the system ends every one of them with this process, however it ends. What they start themselves does not.</summary>
internal interface ITether : IDisposable
{
    /// <summary>Starts a program that ends with this one.</summary>
    void Start(Process process);

    /// <summary>Ends them all.</summary>
    void EndAll();
}

/// <summary>A system, as the list of the parts the app needs of it.</summary>
internal sealed record AppParts : IDisposable
{
    /// <summary>The system as people call it, which the settings name.</summary>
    public required string System { get; init; }

    public required IAppWindow Window { get; init; }

    public required IPageWindow Page { get; init; }

    public required Func<SettingsAsked, ISettingsWindow> OpenSettings { get; init; }

    public required IScreen Screen { get; init; }

    public required IWindows Windows { get; init; }

    public required IBubbleSurface Bubble { get; init; }

    /// <summary>
    /// Hears the person's own mouse at the bubble and the words, never the agent's, and takes their press there before a window under them has it: told what the mouse is on, and on which
    /// cross of the card, each time that changes, and of a press, whether it was the right button's, and where.
    /// </summary>
    public required Func<Func<PointerPlaces>, Action<PointerOver, int>, Action<PointerOver, bool, int, int>, IDisposable> WatchMouse { get; init; }

    /// <summary>Hears the person's double Escape.</summary>
    public required Func<EmergencyStop, IDisposable> WatchKeys { get; init; }

    /// <summary>Has the agent, a program of its own, take the emergency stop as pulled.</summary>
    public required Action GiveStop { get; init; }

    public required IPerson Person { get; init; }

    public required IMachine Machine { get; init; }

    /// <summary>The system's notifications; null where it has none.</summary>
    public Notices.INoticeSource? Notices { get; init; }

    public required ISecrets Secrets { get; init; }

    public required Func<ITether> Tether { get; init; }

    /// <summary>What this system runs beside the programs every system has.</summary>
    public IReadOnlyList<StackProgram> Beside { get; init; } = [];

    /// <summary>What the parts hold between them, let go of in this order after the window and the page.</summary>
    public IReadOnlyList<IDisposable> Holds { get; init; } = [];

    public void Dispose()
    {
        Page.Dispose();
        Window.Dispose();
        foreach (var held in Holds)
            held.Dispose();
    }
}

/// <summary>How the app begins on a system.</summary>
/// <param name="Alone">Takes the app's one place in this session, until it is disposed; null when another has it.</param>
/// <param name="Make">Makes the parts, on the app's own thread. It is given the folder of what the app keeps.</param>
/// <param name="Tell">Says why the app cannot begin, where there are no parts yet.</param>
/// <param name="Install">Starts the setup program of a newer version, which closes the app, takes its place and starts it again; null where something else keeps the app up to date.</param>
internal sealed record AppStart(Func<IDisposable?> Alone, Func<string, string, AppParts> Make, Action<string> Tell, Action<string>? Install = null);
