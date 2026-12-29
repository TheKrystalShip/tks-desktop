using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Clipboards;

/// <summary>One form of what stands on the system's clipboard, as its program gave it.</summary>
/// <param name="Form">What this system calls the form.</param>
public sealed record ClipboardPart(string Form, byte[] Data);

/// <summary>What stands on the system's clipboard, or is to stand there.</summary>
public sealed record ClipboardContent
{
    public string? Text { get; init; }

    /// <summary>The files and folders, by their whole paths.</summary>
    public IReadOnlyList<string> Files { get; init; } = [];

    /// <summary>Whether the files are to be moved where they are pasted, and not copied.</summary>
    public bool Cut { get; init; }

    /// <summary>A picture that was read, where there is neither a text nor a file.</summary>
    public Frame? Picture { get; init; }

    /// <summary>The file of a picture that is given, for a program that takes no files.</summary>
    public string? PictureFile { get; init; }

    /// <summary>Whether its program asked that nobody keeps it, as one that holds passwords does.</summary>
    public bool Private { get; init; }

    /// <summary>The program that put it there; empty when the system does not say.</summary>
    public string Program { get; init; } = "";

    /// <summary>All of it as its program gave it, where that is known: it is given again just so.</summary>
    public IReadOnlyList<ClipboardPart> Parts { get; init; } = [];
}

/// <summary>Something that stands on the clipboard until a program has taken it.</summary>
public interface IClipboardOffer
{
    /// <summary>The clipboard's count with this on it.</summary>
    uint Changes { get; }

    /// <summary>Done once the program it is meant for has read it, or one that does not say which it is.</summary>
    Task Taken { get; }

    /// <summary>How often it was read, by whichever program.</summary>
    int Reads { get; }
}

/// <summary>The one clipboard the system has, which is the person's. Each call may wait for the program whose content stands there.</summary>
public interface IClipboard
{
    /// <summary>A count that goes up with every change of it.</summary>
    uint Changes { get; }

    /// <summary>What sort of thing stands there, without reading it: "a text", "a picture" or "files"; null for nothing, or nothing of the kind.</summary>
    string? Sort { get; }

    /// <summary>What stands there; null when it cannot be read now.</summary>
    ClipboardContent? Read();

    /// <summary>Puts something there for a window to take, kept out of the system's own history. Null when another program holds the clipboard.</summary>
    IClipboardOffer? Offer(ClipboardContent content, WindowInfo to);

    /// <summary>Puts back what stood there, if nothing else was put there since the count was this; false when something was.</summary>
    bool Restore(ClipboardContent content, uint ifStill);
}
