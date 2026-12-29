namespace TheKrystalShip.Desktop.Screen;

/// <summary>The programs whose sort is known by their name, on whichever system they run. What shows folders is each desktop's own.</summary>
internal static class Sorts
{
    private static readonly HashSet<string> Browsers = new(StringComparer.OrdinalIgnoreCase) { "msedge", "chrome", "firefox", "brave", "vivaldi", "opera", "librewolf", "waterfox", "zen" };
    private static readonly HashSet<string> Editors = new(StringComparer.OrdinalIgnoreCase) { "notepad", "wordpad", "winword", "soffice", "notepad++" };

    public static WindowSort Of(string program) =>
        Browsers.Contains(program) ? WindowSort.Browser : Editors.Contains(program) ? WindowSort.Editor : WindowSort.Other;
}
