using System.Text;
using System.Text.RegularExpressions;

using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Tools;

/// <summary>
/// The things of a window under the names the model reads and says them by. Two of one name are told apart by a number, in the
/// order their program gives them.
/// </summary>
internal sealed partial class OnScreen
{
    /// <summary>The most names the model is given with one picture; the others are found by name all the same.</summary>
    public const int MostListed = 70;

    private const int LongestName = 60;
    private const int LongestValue = 80;

    // What a person adds to a name to say what sort of thing it is.
    private static readonly string[] Sorts = ["button", "folder", "file", "link", "icon", "tab", "field", "box", "menu", "key", "item", "option", "checkbox"];

    // The keys a person says by their sign, and a program by its word.
    private static readonly Dictionary<string, string[]> Signs = new()
    {
        ["0"] = ["zero"], ["1"] = ["one"], ["2"] = ["two"], ["3"] = ["three"], ["4"] = ["four"], ["5"] = ["five"], ["6"] = ["six"], ["7"] = ["seven"],
        ["8"] = ["eight"], ["9"] = ["nine"], ["+"] = ["plus"], ["-"] = ["minus"], ["−"] = ["minus"], ["×"] = ["multiply by", "multiply", "times"],
        ["*"] = ["multiply by", "multiply", "times"], ["÷"] = ["divide by", "divide"], ["/"] = ["divide by", "divide"], ["="] = ["equals"], ["%"] = ["percent"],
    };

    private readonly List<Thing> _things;

    private OnScreen(IEnumerable<Thing>? things = null) => _things = [.. things ?? []];

    /// <summary>A thing and what it is called here.</summary>
    public sealed record Thing(string Called, ControlInfo Control);

    /// <summary>What a name was found to mean: one thing, or several, or none.</summary>
    public sealed record Found(Thing? One, IReadOnlyList<Thing> Several)
    {
        /// <summary>When nothing has the name, what has it as a part of its own.</summary>
        public IReadOnlyList<Thing> Like { get; init; } = [];
    }

    public static OnScreen Nothing { get; } = new();

    public bool IsEmpty => _things.Count == 0;

    /// <summary>How many things have a name.</summary>
    public int Count => _things.Count;

    /// <summary>Whether a page stands in the window, with something on it: a browser names the page itself before what it holds.</summary>
    public bool HasPage { get; private init; }

    /// <summary>Whether a page stands in the window and nothing on it.</summary>
    public bool HasEmptyPage { get; private init; }

    /// <summary>Whether the page in the window is still loading; null when no page stands in it.</summary>
    public bool? Loading { get; private init; }

    /// <summary>Whether the page in the window has more below what is shown.</summary>
    public bool PageGoesOn { get; private init; }

    /// <summary>All that stands in the window, where a menu is open in front of it and these are the menu's names alone; null when none is.</summary>
    public OnScreen? Behind { get; init; }

    /// <summary>The dialogs that are open within the window, by name.</summary>
    public IReadOnlyList<string> Dialogs => [.. _things.Select(t => t.Control.Dialog).OfType<string>().Distinct()];

    /// <summary>What the dialogs that are open within the window cover, as far as what stands in them says; empty when none is.</summary>
    public Area DialogArea => _things.Where(t => t.Control.Dialog is not null).Aggregate(default(Area), (all, t) => all.Around(t.Control.Area));

    /// <summary>Whether the wheel would change what stands at a point, as it does a list of choices, and not scroll.</summary>
    public bool ChangesByWheel(int x, int y) => _things.Any(t => t.Control.Kind is ControlKind.Choice or ControlKind.Slider && t.Control.Area.Contains(x, y));

    // Edge says of a tab what memory it takes, after its title: it changes, and a tab is called by its title.
    [GeneratedRegex(@" - Memory usage - [\d.,]+ [KMGT]?B$")]
    private static partial Regex MemoryOfTab();

    /// <summary>Takes what a program says stands in its window, as far as it is within <paramref name="shown"/>.</summary>
    /// <param name="behind">What stands behind them, when they are a menu's.</param>
    public static OnScreen Of(IReadOnlyList<ControlInfo> controls, Area shown, OnScreen? behind = null)
    {
        var seen = new List<ControlInfo>();
        foreach (var control in controls)
        {
            // An older program marks the letter that chooses a thing: &Help.
            var name = OneLine(control.Name, LongestName);
            if (name.Length > 1 && name[0] == '&')
                name = name[1..];
            if (control.Kind == ControlKind.Tab)
                name = MemoryOfTab().Replace(name, "");
            var area = control.Area.Within(shown);
            if (!area.IsEmpty && (name.Length > 0 || control.Kind is ControlKind.Field or ControlKind.Page))
                // A menu is told of by its own window and by the one it is open in, and is one all the same.
                seen.Add(control with { Name = name.Length > 0 ? name : "unnamed", Area = area, Menu = null });
        }

        // A program says most things more than once: a link and the line it stands on, a button and the words on it.
        var pages = seen.Where(c => c.Kind == ControlKind.Page).Select(c => c.Area).ToList();
        var usable = seen.Where(c => c.Kind is not (ControlKind.Text or ControlKind.Page)).Distinct().ToList();
        usable.RemoveAll(c => c.Kind == ControlKind.Item && usable.Any(
            other => other.Kind is ControlKind.Link or ControlKind.Button && Holds(c.Area, other.Area) && c.Name.StartsWith(other.Name, StringComparison.Ordinal)));
        // What a list of choices or a line of a list is made of is that one thing: its arrow, its field, the columns of a file. The
        // arrow of a button that has one says the button's own name.
        for (var i = 0; i < usable.Count; i++)
            if (usable[i].Kind == ControlKind.Choice && usable.FirstOrDefault(c => c.Kind == ControlKind.Field && Holds(usable[i].Area, c.Area)) is { } inner)
                usable[i] = usable[i] with { Focused = usable[i].Focused || inner.Focused, Value = string.IsNullOrEmpty(usable[i].Value) ? inner.Value : usable[i].Value };
        usable.RemoveAll(c => usable.Any(other => !ReferenceEquals(other, c) && Holds(other.Area, c.Area) && other.Area != c.Area && (other.Kind, c.Kind) switch
        {
            (ControlKind.Choice, ControlKind.Button or ControlKind.Field) => true,
            // The box a file's name is changed in stands in its line too, and has the keyboard.
            (ControlKind.Item, ControlKind.Field) => other.Opens && !c.Focused,
            (ControlKind.Button, ControlKind.Button) => Same(other.Name, c.Name),
            _ => false,
        }));
        var words = seen.Where(c => c.Kind == ControlKind.Text && !pages.Any(p => Holds(p, c.Area)) && !usable.Any(u => Same(u.Name, c.Name) || (u.Kind != ControlKind.Field && Holds(u.Area, c.Area)))).Distinct();

        var filled = pages.Any(p => seen.Any(c => c.Kind != ControlKind.Page && Holds(p, c.Area)));
        // A page holds others, such as its advertisements, that may load for ever.
        var main = seen.Where(c => c.Kind == ControlKind.Page).MaxBy(c => (long)c.Area.Width * c.Area.Height);
        var screen = new OnScreen
        {
            Behind = behind, HasPage = filled, HasEmptyPage = pages.Count > 0 && !filled,
            Loading = main?.Busy, PageGoesOn = main?.GoesOn == true,
        };
        // What stands in a dialog is in front of the rest, wherever its program has it.
        var all = usable.Concat(words).OrderBy(c => c.Dialog is null).ToList();
        var alike = all.GroupBy(c => c.Name, StringComparer.OrdinalIgnoreCase).Where(g => g.Count() > 1).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.OrdinalIgnoreCase);
        foreach (var control in all)
            screen._things.Add(new Thing(alike.TryGetValue(control.Name, out var these) ? $"{control.Name} #{these.FindIndex(c => ReferenceEquals(c, control)) + 1}" : control.Name, control));
        return screen;
    }

    private static bool Holds(Area outer, Area inner) => outer.Contains(inner.X + inner.Width / 2, inner.Y + inner.Height / 2) && outer.Width >= inner.Width && outer.Height >= inner.Height;

    /// <summary>The names by sort, for the model to read beside the picture; empty when there are none.</summary>
    /// <param name="ofPage">What is to be known of a page that goes on, beside that it does.</param>
    public string List(string ofPage = "")
    {
        var listed = _things.Where(t => t.Control.Enabled).Take(MostListed).ToList();
        if (listed.Count == 0)
            return "";
        var text = new StringBuilder("\n<on_screen>");
        var dialogs = listed.GroupBy(t => t.Control.Dialog).ToList();
        foreach (var layer in dialogs)
        {
            if (layer.Key is { } dialog)
                text.Append("\nIn front, ").Append(OneLine(dialog, LongestName) is { Length: > 0 } name ? $"the dialog \"{name}\":" : "a dialog:");
            else if (dialogs.Count > 1)
                text.Append("\nBehind it:");
            foreach (var sort in layer.GroupBy(t => t.Control.Kind).OrderBy(g => g.Key))
                text.Append('\n').Append(Plural(sort.Key)).Append(": ").AppendJoin("; ", sort.Select(Written));
        }

        var more = _things.Count(t => t.Control.Enabled) - listed.Count;
        if (more > 0)
            text.Append($"\n{more} more are on it and not listed.");
        if (PageGoesOn)
            text.Append("\nYou have read this page only to here, and it goes on. What is asked for and not here is further down: scroll.").Append(ofPage);
        return text.Append("\n</on_screen>").ToString();
    }

    private static string Written(Thing thing)
    {
        var control = thing.Control;
        var state = control switch
        {
            { On: { } on } => on ? " (on)" : " (off)",
            { Selected: true } => " (selected)",
            { Kind: ControlKind.Field or ControlKind.Choice, Focused: true } => " (has the cursor)",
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
    /// The thing a name means: the name itself, or the name without what a person or a program adds to it. A name that is only a
    /// part of another means nothing here: "Save" is not "Don't Save". Of several, the one nearest <paramref name="near"/>. Where text is
    /// to go, <paramref name="fields"/>, a field of the name comes before anything else that has it. What stands in a dialog comes before what is behind it.
    /// </summary>
    public Found Find(string name, (int X, int Y)? near = null, bool fields = false)
    {
        if (fields && new OnScreen(_things.Where(t => TakesText(t.Control))).Find(name, near) is { } field && (field.One is not null || field.Several.Count > 0))
            return field;
        var wanted = Plain(OneLine(name, 200));
        var bare = Bare(wanted);
        Func<Thing, bool>[] ways =
        [
            t => Same(t.Called, wanted),
            t => Same(t.Control.Name, wanted),
            t => Same(t.Control.Name, bare),
            t => Same(Bare(t.Control.Name), bare),
            t => bare.Length > 0 && t.Control.Name.StartsWith(bare, StringComparison.OrdinalIgnoreCase) && t.Control.Name[bare.Length..].TrimStart() is ['(' or '"' or '“', ..],
            t => Signs.TryGetValue(bare, out var words) && words.Contains(t.Control.Name, StringComparer.OrdinalIgnoreCase),
        ];
        foreach (var way in ways)
        {
            var found = _things.Where(way).ToList();
            // Words are clicked only when nothing that can be used has the name.
            if (found.Any(t => t.Control.Kind != ControlKind.Text))
                found.RemoveAll(t => t.Control.Kind == ControlKind.Text);
            if (found.Any(t => t.Control.Dialog is not null))
                found.RemoveAll(t => t.Control.Dialog is null);
            if (found.Count == 1)
                return new Found(found[0], []);
            if (found.Count > 1)
                return near is { } at ? new Found(found.MinBy(t => Distance(t.Control.Area, at)), []) : new Found(null, found);
        }

        return new Found(null, [])
        {
            Like = bare.Length < 2 ? [] : [.. _things.Where(t => t.Control.Enabled && t.Control.Kind != ControlKind.Text && Words(t.Control.Name).Contains(Words(bare), StringComparison.OrdinalIgnoreCase))],
        };
    }

    /// <summary>The thing that can be used at a point: the smallest, when one stands in another.</summary>
    public Thing? At(int x, int y) =>
        _things.Where(t => t.Control.Kind is not (ControlKind.Text or ControlKind.Field) && t.Control.Area.Contains(x, y)).MinBy(t => (long)t.Control.Area.Width * t.Control.Area.Height);

    // What says where a thing stands and how it looks, and not what it is.
    private static readonly HashSet<string> Beside = new(StringComparer.OrdinalIgnoreCase)
    {
        "a", "an", "and", "at", "big", "bottom", "by", "for", "from", "green", "in", "is", "large", "left", "middle", "of", "on", "or", "right", "second", "sidebar", "small", "that", "the",
        "third", "first", "this", "to", "top", "under", "with", "your",
    };

    // What turns the meaning of a name round: "Don't Save".
    private static readonly HashSet<string> Turns = new(StringComparer.OrdinalIgnoreCase) { "don't", "don’t", "not", "no", "never", "without" };

    /// <summary>
    /// Whether <paramref name="there"/>, which stands where a box was drawn, is what a description means that is nobody's name: "Pause button in the bottom
    /// bar" is "Pause". They have a word in common, and nothing else here has as much in common with it.
    /// </summary>
    public bool Describes(string description, Thing there)
    {
        var said = Telling(description);
        var share = Share(there);
        return share > 0 && !Telling(there.Control.Name).Except(said, StringComparer.OrdinalIgnoreCase).Any(Turns.Contains)
            && _things.Where(t => t.Control.Enabled && t.Control.Kind != ControlKind.Text).All(t => Share(t) <= share);

        double Share(Thing thing) => Telling(thing.Control.Name) is { Count: > 0 } words ? 2.0 * words.Count(said.Contains) / (words.Count + said.Count) : 0;
    }

    // The words that tell one thing from another.
    private static HashSet<string> Telling(string name)
    {
        var words = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var word in name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            if (word.Trim('(', ')', '[', ']', '"', '\'', '“', '”', ',', '.', ':', ';', '!', '?', '…', '-', '–', '—', '#') is { Length: > 1 } bare && !Beside.Contains(bare) && !Sorts.Contains(bare, StringComparer.OrdinalIgnoreCase))
                words.Add(bare);
        return words;
    }

    /// <summary>What has the keyboard, when its program says.</summary>
    public Thing? WithKeyboard => _things.FirstOrDefault(t => t.Control.Focused);

    /// <summary>Whether a field that can be written in takes up most of a window, as in an editor.</summary>
    public bool HasFieldOf(Area window) =>
        _things.Any(t => t.Control is { Kind: ControlKind.Field, Dialog: null } field && (long)field.Area.Width * field.Area.Height * 2 > (long)window.Width * window.Height);

    /// <summary>Whether a thing is one that text is typed into.</summary>
    public static bool TakesText(ControlInfo control) => control.Kind is ControlKind.Field or ControlKind.Choice;

    /// <summary>
    /// The field with the keyboard that a name of another thing means: it stands in that thing, as the box a file's name is changed in
    /// stands in the file's line, or in a line of the column that thing is the title of.
    /// </summary>
    public Thing? FieldIn(Thing thing)
    {
        if (WithKeyboard is not { Control: var field } at || !TakesText(field))
            return null;
        var (title, box) = (thing.Control.Area, field.Area);
        var under = title.Bottom <= box.Y + box.Height / 2 && title.X <= box.X + box.Width / 2 && box.X + box.Width / 2 < title.Right
            && _things.Any(t => t.Control is { Kind: ControlKind.Item, Opens: true } && Holds(t.Control.Area, box));
        return under || Holds(title, box) ? at : null;
    }

    /// <summary>Whether two names a small model gives may well be of one thing: "Name" and "Name input field".</summary>
    public static bool MayBeOne(string a, string b) =>
        (Words(Bare(Plain(a))), Words(Bare(Plain(b)))) is var (one, other) && (one.Contains(other, StringComparison.OrdinalIgnoreCase) || other.Contains(one, StringComparison.OrdinalIgnoreCase));

    /// <summary>What a field holds, on one line and cut as the list has it.</summary>
    public static string Shown(string value) => OneLine(value, LongestValue);

    /// <summary>The same thing as one of another reading.</summary>
    public Thing? Again(Thing thing) => _things.FirstOrDefault(t => t.Called == thing.Called && t.Control.Kind == thing.Control.Kind);

    private static long Distance(Area area, (int X, int Y) at)
    {
        long dx = Math.Max(0, Math.Max(area.X - at.X, at.X - area.Right)), dy = Math.Max(0, Math.Max(area.Y - at.Y, at.Y - area.Bottom));
        return dx * dx + dy * dy;
    }

    private static bool Same(string a, string b) => a.Length > 0 && a.Equals(b, StringComparison.OrdinalIgnoreCase);

    // A small model copies a line of the list whole, its state and what it holds included.
    private static string Plain(string name)
    {
        if (name.IndexOf(" = ", StringComparison.Ordinal) is var held and > 0)
            name = name[..held];
        foreach (var state in (ReadOnlySpan<string>)[" (has the cursor)", " (selected)", " (on)", " (off)"])
            if (name.EndsWith(state, StringComparison.Ordinal))
                name = name[..^state.Length];
        return name.Trim('\'', '"');
    }

    // Without the sort said after it, what stands in brackets, and the dots of a command that asks more.
    private static string Bare(string name)
    {
        var bare = name.Replace("&", "", StringComparison.Ordinal);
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
