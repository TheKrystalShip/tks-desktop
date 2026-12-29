using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Tools;

/// <summary>
/// Notes on how common things are done, by the kind of window they are done in: a file manager, a browser, a text document. They are the documents of
/// <c>Notes/</c>. The desktop says what sort a window is, and an editor nobody named is known by the large field it is made of.
/// </summary>
internal static class HowTo
{
    private const string Files = "files-and-folders", Web = "web-pages", Text = "text-documents";

    /// <summary>The note for a window, by name; null when there is none.</summary>
    public static string? For(WindowInfo window, OnScreen names)
    {
        return window.Sort switch
        {
            WindowSort.Folder => Files,
            WindowSort.OfFolders => null,
            WindowSort.Browser => Web,
            WindowSort.Editor => Text,
            _ => names.HasFieldOf(window.Bounds) ? Text : null,
        };
    }

    /// <summary>A note as the model reads it, after what stands in the window.</summary>
    public static string Told(string note)
    {
        using var stream = typeof(HowTo).Assembly.GetManifestResourceStream($"{note}.md") ?? throw new InvalidOperationException($"There is no note '{note}'.");
        using var reader = new StreamReader(stream);
        return $"\nHow to do common things in this window:\n{reader.ReadToEnd().ReplaceLineEndings("\n").Trim()}";
    }
}
