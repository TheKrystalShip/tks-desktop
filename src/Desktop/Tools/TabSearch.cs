namespace TheKrystalShip.Desktop.Tools;

/// <summary>
/// How a browser is asked, in its address bar, for a tab it has open. The tab is found by its address, wherever it stands and whatever its title
/// says: a page that plays music is titled as the song.
/// </summary>
/// <param name="Words">What is typed first, so that only open tabs are searched.</param>
/// <param name="Tab">Whether the Tab key follows those words.</param>
/// <param name="NamesAddress">Whether what it finds is named by its address. One that is not says so in words when it finds nothing.</param>
internal sealed record TabSearch(string Words, bool Tab, bool NamesAddress)
{
    private static readonly TabSearch Firefox = new("% ", Tab: false, NamesAddress: false), Chromium = new("@tabs", Tab: true, NamesAddress: true);

    /// <summary>The search of a browser by its program's name; null for any other program.</summary>
    public static TabSearch? Of(string program) => program.ToLowerInvariant() switch
    {
        "firefox" => Firefox,
        "msedge" or "chrome" => Chromium,
        _ => null,
    };

    /// <summary>An address as a browser shows it: without what every address has.</summary>
    public static string Short(string address)
    {
        var text = address.Trim();
        if (text.IndexOf("://", StringComparison.Ordinal) is >= 0 and var scheme)
            text = text[(scheme + 3)..];
        if (text.StartsWith("www.", StringComparison.OrdinalIgnoreCase))
            text = text[4..];
        return text.TrimEnd('/');
    }

    /// <summary>
    /// Whether what an address bar shows is the page asked for. A site asked for with no page of it is any of its pages; a page is itself, with
    /// whatever its site has added to the address.
    /// </summary>
    public static bool Shows(string? bar, Uri address)
    {
        if (string.IsNullOrWhiteSpace(bar))
            return false;
        var (shown, wanted) = (Short(bar), Short(address.AbsoluteUri));
        return shown.StartsWith(wanted, StringComparison.OrdinalIgnoreCase)
            && (shown.Length == wanted.Length || shown[wanted.Length] is '/' or '?' or '#' or '&');
    }
}
