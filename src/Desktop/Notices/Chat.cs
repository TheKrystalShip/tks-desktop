using System.Globalization;
using System.Text;

using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Notices;

/// <summary>
/// The conversation a notification came from, as far as the notification says: what the program calls it, and what was written there. By these a chat that is open
/// is known to be this one or not.
/// </summary>
/// <param name="Program">The program, by the system's id of it.</param>
/// <param name="Who">What the program is called.</param>
/// <param name="Title">The first line of its notifications: the person, with the channel or the group in brackets where it is none of the person's own.</param>
/// <param name="Texts">What came from there, the newest first.</param>
public sealed record Chat(string Program, string Who, string Title, IReadOnlyList<string> Texts)
{
    // A shorter text may stand within many others.
    private const int TellsItself = 12;

    // What stands between the parts of a window's title.
    private static readonly string[] Between = [" - ", " | ", " – ", " — ", " • ", " · "];

    /// <summary>How it is told to the person and named by the model.</summary>
    public string Called => $"{Title} in {Who}";

    /// <summary>What the program calls the conversation: the channel or the group where one is named, else who wrote.</summary>
    public IReadOnlyList<string> Names
    {
        get
        {
            var title = Fold(Title);
            // "Alex (#general, Harbour)" was written in #general, and "Alex (they/them)" is all a name.
            if (title is not [.., ')'] || title.LastIndexOf(" (", StringComparison.Ordinal) is not (var open and > 0))
                return [title];
            var place = title[(open + 2)..^1].Split(", ")[0].Trim();
            return place.StartsWith('#') ? [place[1..].Trim()] : [title, place];
        }
    }

    /// <summary>Whether a window's title says that this conversation is open in it: "@Alex - Discord", and not "Alexandra - Discord".</summary>
    public bool IsTitled(string title)
    {
        var whole = Fold(title);
        return Names.Any(name => Places(whole, name).Any(at => Begins(whole[..at]) && Ends(whole[(at + name.Length)..])));

        static bool Begins(string before) => before.TrimEnd('@', '#') is var bare && (bare.Length == 0 || Between.Any(b => bare.EndsWith(b, StringComparison.Ordinal)) || IsCount(bare));
        static bool Ends(string after) => after.Length == 0 || Between.Any(b => after.StartsWith(b, StringComparison.Ordinal));
        // "(3) Alex": how many are unread.
        static bool IsCount(string text) => text.Trim() is ['(', .. var number, ')'] && number.All(c => char.IsAsciiDigit(c) || c == '+');
    }

    /// <summary>Whether a field is named as the one that writes to this conversation: "Message @Alex", and not "Message Big Alex".</summary>
    public bool IsWrittenIn(string field)
    {
        var whole = Fold(field);
        return Names.Any(name => whole.EndsWith(name, StringComparison.OrdinalIgnoreCase) && whole[..^name.Length] is var before
            && (before.Length == 0 || before[^1] is '@' or '#' || (before[^1] == ' ' && (!before.Trim().Contains(' ', StringComparison.Ordinal) || before.EndsWith(" to ", StringComparison.OrdinalIgnoreCase)))));
    }

    /// <summary>Whether something on the screen is one of the messages that came.</summary>
    public bool IsOneOf(string shown) => Texts.Any(text => Shows(shown, text));

    /// <summary>Whether something on the screen is a text, or holds it where it is long enough to be told from others.</summary>
    public static bool Shows(string shown, string text)
    {
        var (there, wanted) = (Fold(shown), Fold(text));
        // A program may put who wrote before it, and a long one is kept without its end.
        var own = wanted.IndexOf(": ", StringComparison.Ordinal) is var at and > 0 and < 40 ? wanted[(at + 2)..] : wanted;
        return Is(wanted) || Is(own);

        bool Is(string it) => it.TrimEnd('…') is { Length: > 0 } bare && (there.Equals(bare, StringComparison.OrdinalIgnoreCase) || (bare.Length >= TellsItself && there.Contains(bare, StringComparison.OrdinalIgnoreCase)));
    }

    private static IEnumerable<int> Places(string text, string part)
    {
        for (var at = part.Length == 0 ? -1 : text.IndexOf(part, StringComparison.OrdinalIgnoreCase); at >= 0; at = text.IndexOf(part, at + 1, StringComparison.OrdinalIgnoreCase))
            yield return at;
    }

    /// <summary>A text on one line, without the marks nobody sees: an empty field of a chat holds one.</summary>
    internal static string Fold(string text)
    {
        var line = new StringBuilder();
        foreach (var c in text)
        {
            if (char.IsWhiteSpace(c) || char.IsControl(c))
            {
                if (line.Length > 0 && line[^1] != ' ')
                    line.Append(' ');
            }
            else if (char.GetUnicodeCategory(c) != UnicodeCategory.Format)
            {
                line.Append(c);
            }
        }

        return line.ToString().Trim();
    }
}
