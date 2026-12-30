namespace TheKrystalShip.Desktop.Screen;

/// <summary>The programs whose sort is known by their name, on whichever system they run. What shows folders is each desktop's own.</summary>
internal static class Sorts
{
    private static readonly HashSet<string> Browsers = new(StringComparer.OrdinalIgnoreCase) { "msedge", "chrome", "firefox", "brave", "vivaldi", "opera", "librewolf", "waterfox", "zen" };
    private static readonly HashSet<string> Editors = new(StringComparer.OrdinalIgnoreCase) { "notepad", "wordpad", "winword", "soffice", "notepad++" };

    // Those that write a download into a file such as Chrome's, as people call them.
    private static readonly Dictionary<string, string> Chromelike = new(StringComparer.OrdinalIgnoreCase)
        { ["msedge"] = "Edge", ["microsoft-edge"] = "Edge", ["chrome"] = "Chrome", ["google-chrome"] = "Chrome", ["chromium"] = "Chromium", ["brave"] = "Brave", ["brave-browser"] = "Brave", ["vivaldi"] = "Vivaldi", ["vivaldi-stable"] = "Vivaldi", ["opera"] = "Opera" };

    /// <summary>The open browsers that are made of Chrome's parts, as people call them.</summary>
    public static IReadOnlyList<string> Chromes(IEnumerable<WindowInfo> open) => [.. open.Select(w => Chromelike.GetValueOrDefault(w.Program)).OfType<string>().Distinct()];

    public static WindowSort Of(string program) =>
        Browsers.Contains(program) ? WindowSort.Browser : Editors.Contains(program) ? WindowSort.Editor : WindowSort.Other;
}
