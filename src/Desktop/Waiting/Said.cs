using System.Globalization;
using System.Text.RegularExpressions;

using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Waiting;

/// <summary>How the names a person says are held against those that programs give.</summary>
internal static partial class Said
{
    /// <summary>What was said to happen to a thing, at the end of its name: "the budget is closed" is the budget. Null when nothing was.</summary>
    public static string? WithoutWhatHappens(string name) => Happens().Match(name.Trim()) is { Success: true } said && said.Groups["name"].Value.Trim() is { Length: > 0 } rest ? rest : null;

    [GeneratedRegex(@"^(?<name>.+?)\s+((is|are|has|have|was|gets?)\s+)?(closed?s?|open(s|ed)?|end(s|ed)?|finish(es|ed)?|done|over|complete(s|d)?|stop(s|ped)?|ready|begin(s)?|print(s|ed)?|start(s|ed)?)$", RegexOptions.IgnoreCase)]
    private static partial Regex Happens();

    /// <summary>The words of a text.</summary>
    public static List<string> Split(string text) =>
        [.. new string([.. text.Replace("'s ", " ", StringComparison.Ordinal).Select(c => char.IsLetterOrDigit(c) ? c : ' ')]).Split(' ', StringSplitOptions.RemoveEmptyEntries)];

    /// <summary>Whether every word begins one of a text's.</summary>
    public static bool Has(string text, IReadOnlyList<string> words)
    {
        var its = Split(text);
        return words.All(w => its.Exists(i => i.StartsWith(w, StringComparison.OrdinalIgnoreCase)));
    }

    /// <summary>A name as a sentence begins with it.</summary>
    public static string Capital(string text) => ComputerState.Plain(text.Length == 0 ? "" : char.ToUpper(text[0], CultureInfo.CurrentCulture) + text[1..]);

    /// <summary>A length of time, as a person says one.</summary>
    public static string Long(TimeSpan time) => time.TotalMinutes switch
    {
        < 1 => "less than a minute",
        < 2 => "1 minute",
        < 60 => $"{(int)time.TotalMinutes} minutes",
        _ => $"{(int)time.TotalHours} h {time.Minutes} min",
    };
}
