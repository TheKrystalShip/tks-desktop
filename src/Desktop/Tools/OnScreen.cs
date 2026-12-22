using System.Text;

using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Tools;

/// <summary>
/// The things of a window under the names the model reads and says them by. Two of one name are told apart by a number, in the
/// order their program gives them.
/// </summary>
internal sealed class OnScreen
{
    /// <summary>The most names the model is given with one picture; the others are found by name all the same.</summary>
    public const int MostListed = 70;

    private const int LongestName = 60;
    private const int LongestValue = 80;

    // What a person adds to a name to say what sort of thing it is.
    private static readonly string[] Sorts = ["button", "folder", "file", "link", "icon", "tab", "field", "box", "menu", "key", "item", "option", "checkbox"];

    private readonly List<Thing> _things = [];

    private OnScreen() { }

    /// <summary>A thing and what it is called here.</summary>
    public sealed record Thing(string Called, ControlInfo Control);

    /// <summary>What a name was found to mean: one thing, or several, or none.</summary>
    public sealed record Found(Thing? One, IReadOnlyList<Thing> Several);

    public static OnScreen Nothing { get; } = new();

    public bool IsEmpty => _things.Count == 0;

    /// <summary>Takes what a program says stands in its window, as far as it is within <paramref name="shown"/>.</summary>
    public static OnScreen Of(IReadOnlyList<ControlInfo> controls, Area shown)
    {
        var seen = new List<ControlInfo>();
        foreach (var control in controls)
        {
            var name = OneLine(control.Name, LongestName);
            var area = control.Area.Within(shown);
            if (!area.IsEmpty && (name.Length > 0 || control.Kind is ControlKind.Field or ControlKind.Page))
                seen.Add(control with { Name = name.Length > 0 ? name : "unnamed", Area = area });
        }

        // A program says most things more than once: a link and the line it stands on, a button and the words on it.
        var pages = seen.Where(c => c.Kind == ControlKind.Page).Select(c => c.Area).ToList();
        var usable = seen.Where(c => c.Kind is not (ControlKind.Text or ControlKind.Page)).Distinct().ToList();
        usable.RemoveAll(c => c.Kind == ControlKind.Item && usable.Any(
            other => other.Kind is ControlKind.Link or ControlKind.Button && Holds(c.Area, other.Area) && c.Name.StartsWith(other.Name, StringComparison.Ordinal)));
        var words = seen.Where(c => c.Kind == ControlKind.Text && !pages.Any(p => Holds(p, c.Area)) && !usable.Any(u => u.Kind != ControlKind.Field && Holds(u.Area, c.Area))).Distinct();

        var screen = new OnScreen();
        var all = usable.Concat(words).ToList();
        var alike = all.GroupBy(c => c.Name, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
        foreach (var control in all)
            screen._things.Add(new Thing(alike.TryGetValue(control.Name, out var these) ? $"{control.Name} #{these.FindIndex(c => ReferenceEquals(c, control)) + 1}" : control.Name, control));
        return screen;
    }

    private static bool Holds(Area outer, Area inner) => outer.Contains(inner.X + inner.Width / 2, inner.Y + inner.Height / 2) && outer.Width >= inner.Width && outer.Height >= inner.Height;

    /// <summary>The names by sort, for the model to read beside the picture; empty when there are none.</summary>
    public string List()
    {
        var listed = _things.Where(t => t.Control.Enabled).Take(MostListed).ToList();
        if (listed.Count == 0)
            return "";
        var text = new StringBuilder("\n<on_screen>");
        foreach (var sort in listed.GroupBy(t => t.Control.Kind).OrderBy(g => g.Key))
            text.Append('\n').Append(Plural(sort.Key)).Append(": ").AppendJoin("; ", sort.Select(Written));
        var more = _things.Count(t => t.Control.Enabled) - listed.Count;
        if (more > 0)
            text.Append($"\n{more} more are on it and not listed.");
        return text.Append("\n</on_screen>").ToString();
    }

    private static string Written(Thing thing)
    {
        var control = thing.Control;
        var state = control switch
        {
            { On: { } on } => on ? " (on)" : " (off)",
            { Selected: true } => " (selected)",
            { Kind: ControlKind.Field, Focused: true } => " (has the cursor)",
            _ => "",
        };
        var value = control.Value is null ? "" : OneLine(control.Value, LongestValue) is { Length: > 0 } held ? $" = \"{held}\"" : " = empty";
        return thing.Called + state + value;
    }

    private static string Plural(ControlKind kind) => kind switch
    {
        ControlKind.Button => "Buttons",
        ControlKind.Link => "Links",
        ControlKind.Item => "Items",
        ControlKind.Tab => "Tabs",
        ControlKind.Menu => "Menus",
        ControlKind.Check => "Switches",
        ControlKind.Radio => "Options",
        ControlKind.Field => "Fields",
        ControlKind.Choice => "Choices",
        ControlKind.Slider => "Sliders",
        _ => "Text",
    };

    /// <summary>
    /// The thing a name means: the name itself, then one with a sort added or a part of it said. Of several, the one nearest
    /// <paramref name="near"/>.
    /// </summary>
    public Found Find(string name, (int X, int Y)? near = null)
    {
        var wanted = OneLine(name, 200).Trim('\'', '"');
        var bare = Bare(wanted);
        Func<Thing, bool>[] ways =
        [
            t => Same(t.Called, wanted),
            t => Same(t.Control.Name, wanted),
            t => Same(t.Control.Name, bare),
            t => Same(Bare(t.Control.Name), bare),
            t => bare.Length > 2 && Words(t.Control.Name).StartsWith(Words(bare), StringComparison.OrdinalIgnoreCase),
            t => bare.Length > 2 && Words(t.Control.Name).Contains(Words(bare), StringComparison.OrdinalIgnoreCase),
        ];
        foreach (var way in ways)
        {
            var found = _things.Where(way).ToList();
            // Words are clicked only when nothing that can be used has the name.
            if (found.Any(t => t.Control.Kind != ControlKind.Text))
                found.RemoveAll(t => t.Control.Kind == ControlKind.Text);
            if (found.Count == 1)
                return new Found(found[0], []);
            if (found.Count > 1)
                return near is { } at ? new Found(found.MinBy(t => Distance(t.Control.Area, at)), []) : new Found(null, found);
        }

        return new Found(null, []);
    }

    /// <summary>The thing that can be used at a point: the smallest, when one stands in another.</summary>
    public Thing? At(int x, int y) =>
        _things.Where(t => t.Control.Kind is not (ControlKind.Text or ControlKind.Field) && t.Control.Area.Contains(x, y)).MinBy(t => (long)t.Control.Area.Width * t.Control.Area.Height);

    /// <summary>The same thing as one of another reading.</summary>
    public Thing? Again(Thing thing) => _things.FirstOrDefault(t => t.Called == thing.Called && t.Control.Kind == thing.Control.Kind);

    private static long Distance(Area area, (int X, int Y) at)
    {
        long dx = Math.Max(0, Math.Max(area.X - at.X, at.X - area.Right)), dy = Math.Max(0, Math.Max(area.Y - at.Y, at.Y - area.Bottom));
        return dx * dx + dy * dy;
    }

    private static bool Same(string a, string b) => a.Length > 0 && a.Equals(b, StringComparison.OrdinalIgnoreCase);

    // Without the sort said after it, what stands in brackets, and the dots of a command that asks more.
    private static string Bare(string name)
    {
        var bare = name;
        if (bare.EndsWith(')') && bare.LastIndexOf('(') is var open and > 0)
            bare = bare[..open];
        bare = bare.TrimEnd('.', '…', ':', ' ');
        foreach (var sort in Sorts)
            if (bare.Length > sort.Length + 1 && bare.EndsWith(" " + sort, StringComparison.OrdinalIgnoreCase))
                return bare[..^(sort.Length + 1)].TrimEnd();
        return bare;
    }

    // With a space at each end, so that a part of a name is whole words of it.
    private static string Words(string text) => $" {text} ";

    // A name is the program's or the page's own words: on one line, cut, and without the marks that end the list.
    private static string OneLine(string text, int most)
    {
        var line = new StringBuilder();
        foreach (var c in text)
        {
            if (char.IsControl(c) || char.IsWhiteSpace(c))
            {
                if (line.Length > 0 && line[^1] != ' ') line.Append(' ');
            }
            else if (char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.Format)
            {
                line.Append(c switch { '<' => '‹', '>' => '›', _ => c });
            }
        }

        var one = line.ToString().Trim();
        return one.Length <= most ? one : one[..(char.IsHighSurrogate(one[most - 2]) ? most - 2 : most - 1)].TrimEnd() + "…";
    }
}
