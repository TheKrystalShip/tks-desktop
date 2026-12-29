using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Tools;

/// <summary>
/// Notes on how common things are done, by the kind of window they are done in: a file manager, a browser, a text document. They are the documents of
/// <c>Notes/</c>. A program is known by its name, and an editor nobody named by the large field it is made of.
/// </summary>
internal static class HowTo
{
    private const string Files = "files-and-folders", Web = "web-pages", Text = "text-documents";

    /// <summary>The class of a window of File Explorer that shows a folder. The desktop and the taskbar are the same program's.</summary>
    public const string FolderWindow = "CabinetWClass";

    private static readonly HashSet<string> Browsers = new(StringComparer.OrdinalIgnoreCase) { "msedge", "chrome", "firefox", "brave", "vivaldi", "opera", "librewolf", "waterfox", "zen" };
    private static readonly HashSet<string> Editors = new(StringComparer.OrdinalIgnoreCase) { "notepad", "wordpad", "winword", "soffice", "notepad++" };

    /// <summary>The note for a window, by name; null when there is none.</summary>
    public static string? For(WindowInfo window, OnScreen names)
    {
        if (window.Program == "explorer")
            return window.Class == FolderWindow ? Files : null;
        if (Browsers.Contains(window.Program))
            return Web;
        return Editors.Contains(window.Program) || names.HasFieldOf(window.Bounds) ? Text : null;
    }

    /// <summary>A note as the model reads it, after what stands in the window.</summary>
    public static string Told(string note)
    {
        using var stream = typeof(HowTo).Assembly.GetManifestResourceStream($"{note}.md") ?? throw new InvalidOperationException($"There is no note '{note}'.");
        using var reader = new StreamReader(stream);
        return $"\nHow to do common things in this window:\n{reader.ReadToEnd().ReplaceLineEndings("\n").Trim()}";
    }
}
