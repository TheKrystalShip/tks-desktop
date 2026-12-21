namespace TheKrystalShip.Desktop.Screen;

/// <summary>Finds a program by the name a person calls it.</summary>
internal static class AppNames
{
    /// <summary>The program named <paramref name="wanted"/>, else one whose name begins with it, else one that holds it; null when none does.</summary>
    public static T? Find<T>(string wanted, IEnumerable<T> programs, Func<T, string> name)
        where T : class
    {
        var text = wanted.Trim();
        if (text.Length == 0)
            return null;
        // The shortest name that matches is the program itself rather than its uninstaller or its help.
        var byLength = programs.OrderBy(p => name(p).Length).ThenBy(name, StringComparer.Ordinal).ToList();
        return byLength.FirstOrDefault(p => name(p).Equals(text, StringComparison.OrdinalIgnoreCase))
            ?? byLength.FirstOrDefault(p => name(p).StartsWith(text, StringComparison.OrdinalIgnoreCase))
            ?? byLength.FirstOrDefault(p => name(p).Contains(text, StringComparison.OrdinalIgnoreCase));
    }
}
