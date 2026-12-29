using System.Globalization;
using System.Text;

namespace TheKrystalShip.Desktop.Screen;

/// <summary>What was open on the computer at one moment.</summary>
/// <param name="Front">The window with the focus, null when none has it but the desktop.</param>
/// <param name="Windows">The open windows, the front one first.</param>
/// <param name="Covered">Those of them that stand on the screen behind others.</param>
/// <param name="Monitors">The computer's monitors.</param>
public sealed record ComputerState(WindowInfo? Front, IReadOnlyList<WindowInfo> Windows, IReadOnlySet<nint> Covered, IReadOnlyList<MonitorInfo> Monitors)
{
    /// <summary>The most windows that are told of at once, and the most characters of a title.</summary>
    private const int Most = 10, LongestTitle = 60;

    // Beside any message, a list of windows sets a small model working the computer, a question about the calendar included. This keeps it from that.
    private const string Meaning = "What is open as the person writes. A question that has nothing to do with it is answered without the computer.\n";

    public static ComputerState Of(Platform desktop)
    {
        var windows = desktop.Windows.All();
        var front = desktop.Windows.Focused() is { Shell: false } focused ? focused : null;
        return new ComputerState(front, windows, windows.Where((w, i) => !w.Minimized && w.Id != front?.Id && IsCovered(w, windows.Take(i))).Select(w => w.Id).ToHashSet(), desktop.Screen.Monitors());
    }

    // A window of which no more than an edge looks out is one a person does not see.
    private static bool IsCovered(WindowInfo window, IEnumerable<WindowInfo> above)
    {
        const int across = 12, seen = across * across / 10;
        var over = above.Where(w => !w.Minimized).Select(w => w.Bounds).ToList();
        var clear = 0;
        for (var row = 0; row < across; row++)
            for (var column = 0; column < across; column++)
            {
                var (x, y) = (window.Bounds.X + (2 * column + 1) * window.Bounds.Width / (2 * across), window.Bounds.Y + (2 * row + 1) * window.Bounds.Height / (2 * across));
                if (!over.Any(a => a.Contains(x, y)))
                    clear++;
            }

        return clear <= seen;
    }

    /// <summary>What a window is called. Of several with one title each has a number, the oldest handle first, so that it stays theirs as they change places.</summary>
    public static string TitleAmong(WindowInfo window, IReadOnlyList<WindowInfo> all)
    {
        var title = window.Title.Length == 0 ? "untitled" : window.Title;
        var alike = all.Where(w => w.Title == window.Title).OrderBy(w => w.Id).ToList();
        return alike.Count > 1 ? $"{title} #{alike.FindIndex(w => w.Id == window.Id) + 1}" : title;
    }

    /// <summary>
    /// A title as it is told: a web page writes its own, and may not end the block it stands in or open another. What cannot be seen, as
    /// Edge has in its name, is left out, since nobody says it back.
    /// </summary>
    public static string Plain(string title) =>
        string.Concat(title.ReplaceLineEndings(" ").Replace('<', '‹').Replace('>', '›').Where(c => char.GetUnicodeCategory(c) is not (UnicodeCategory.Format or UnicodeCategory.Control)));

    private string Named(WindowInfo window)
    {
        var title = Plain(TitleAmong(window, Windows));
        return $"'{(title.Length > LongestTitle ? title[..LongestTitle] + "…" : title)}' ({window.Program})";
    }

    // Which monitor it stands on, where there is more than one.
    private string On(WindowInfo window) =>
        Monitors.Count > 1 && Monitors.FirstOrDefault(m => m.Bounds.Contains(window.Bounds.X + window.Bounds.Width / 2, window.Bounds.Y + window.Bounds.Height / 2)) is { } on ? $", on monitor {on.Number}" : "";

    // One that is on another workspace is out of sight too, and it helps to know where.
    private string Away(WindowInfo window) => window.Workspace is { } its && its != (Front ?? Windows.FirstOrDefault(w => !w.Minimized))?.Workspace ? $", on workspace {its}" : ", out of sight";

    /// <summary>What the model reads of it beside a person's message.</summary>
    /// <param name="playing">What plays, in a sentence; empty when nothing does.</param>
    public string Beside(string playing = "")
    {
        var text = new StringBuilder("<computer>\n").Append(Meaning).Append(Front is null ? "No window is in front." : $"In front: {Named(Front)}{On(Front)}{(Front.Workspace is { } shown ? $", on workspace {shown}" : "")}.");
        // Before the other windows, whose line is lost first when the harness cuts the text.
        if (playing.Length > 0)
            text.Append('\n').Append(playing);
        var others = Windows.Where(w => w.Id != Front?.Id).ToList();
        if (others.Count > 0)
            text.Append("\nAlso open: ").AppendJoin("; ", others.Take(Most).Select(w => Named(w) + (w.Minimized ? Away(w) : Covered.Contains(w.Id) ? $"{On(w)}, behind another window" : On(w))))
                .Append(others.Count > Most ? $"; and {others.Count - Most} more." : ".");
        else
            text.Append(Front is null ? playing.Length > 0 ? "\nNothing is open." : " Nothing is open." : "\nNothing else is open.");
        if (Monitors.Count > 1)
            text.Append('\n').Append(Places.Told(Monitors));
        return text.Append("\n</computer>").ToString();
    }

    /// <summary>
    /// What came since <paramref name="before"/>, in sentences, empty when nothing did: the windows that were closed, and those that opened
    /// behind the one in front, which a picture does not show.
    /// </summary>
    /// <param name="passed">The windows that came and went in between.</param>
    public string Since(ComputerState before, IReadOnlyList<WindowInfo>? passed = null)
    {
        var closed = before.Windows.Where(w => Windows.All(n => n.Id != w.Id)).Select(before.Named);
        var opened = Windows.Where(w => w.Id != Front?.Id && before.Windows.All(b => b.Id != w.Id)).Select(Named);
        var gone = (passed ?? []).Where(w => before.Windows.All(b => b.Id != w.Id)).Select(Named);
        return string.Join(' ', closed.Select(w => $"{w} was closed.").Concat(gone.Select(w => $"{w} opened and is closed again.")).Concat(opened.Select(w => $"{w} opened behind the window in front.")).Take(Most));
    }
}
