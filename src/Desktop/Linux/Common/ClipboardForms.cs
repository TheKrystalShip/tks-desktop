using System.Text;

using TheKrystalShip.Desktop.Clipboards;
using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Linux.Common;

/// <summary>The forms programs of Linux give what they copy in, which are the same on X11 and on Wayland, and what is made of them.</summary>
internal static class ClipboardForms
{
    public const string Utf8 = "UTF8_STRING", Plain = "text/plain;charset=utf-8", Png = "image/png", Uris = "text/uri-list";

    // How file managers say beside the files whether they were cut: those of GNOME and most others, and KDE's.
    private const string Gnome = "x-special/gnome-copied-files", Kde = "application/x-kde-cutselection";

    // Managers of passwords mark what they copy, and those that keep a history leave it out.
    private const string Secret = "x-kde-passwordManagerHint";

    private static readonly string[] Texts = [Plain, Utf8, "text/plain;charset=UTF-8", "text/plain", "STRING"];

    // What says something of the clipboard and holds nothing, and older names of a text that is there.
    private static readonly HashSet<string> Left = new(StringComparer.Ordinal) { "TARGETS", "MULTIPLE", "TIMESTAMP", "SAVE_TARGETS", "DELETE", "INCR", "TEXT", "COMPOUND_TEXT" };

    /// <summary>What sort of thing it is, by its forms alone: "a text", "a picture" or "files"; null for nothing of the kind.</summary>
    public static string? SortOf(IReadOnlyCollection<string> forms) =>
        forms.Contains(Uris) || forms.Contains(Gnome) ? "files" : Texts.Any(forms.Contains) ? "a text" : forms.Any(f => f.StartsWith("image/", StringComparison.Ordinal)) ? "a picture" : null;

    /// <summary>Which of the forms are read. A picture is offered in a dozen that its program makes on the spot, and one of them is enough.</summary>
    public static IReadOnlyList<string> Kept(IReadOnlyList<string> forms) =>
        [.. forms.Distinct().Where(f => !Left.Contains(f) && (!f.StartsWith("image/", StringComparison.Ordinal) || f == (forms.Contains(Png) ? Png : forms.First(i => i.StartsWith("image/", StringComparison.Ordinal)))))];

    /// <summary>What was read, put together.</summary>
    /// <param name="program">The program it is from; empty when nobody says.</param>
    public static ClipboardContent Of(IReadOnlyList<ClipboardPart> parts, string program)
    {
        byte[]? Held(string form) => parts.FirstOrDefault(p => p.Form == form)?.Data;
        var (files, cut) = Held(Gnome) is { } gnome ? FilesOf(gnome) : Held(Uris) is { } uris ? FilesOf(uris) : ([], false);
        var text = Texts.Select(Held).FirstOrDefault(t => t is { Length: > 0 }) is { } written ? Encoding.UTF8.GetString(written).TrimEnd('\0') : null;
        return new ClipboardContent
        {
            Text = files.Count > 0 || string.IsNullOrEmpty(text) ? null : text,
            Files = files,
            Cut = files.Count > 0 && (cut || Held(Kde) is [(byte)'1', ..]),
            Picture = files.Count == 0 && string.IsNullOrEmpty(text) && Held(Png) is { } drawn ? PngFile.Read(drawn) : null,
            Private = Held(Secret) is not null,
            Program = program,
            Parts = parts,
        };
    }

    /// <summary>The files of a list, whose first line may say whether they were cut or copied. What is no file of this computer is left out.</summary>
    internal static (IReadOnlyList<string> Files, bool Cut) FilesOf(ReadOnlySpan<byte> data)
    {
        var lines = Encoding.UTF8.GetString(data).Split(['\r', '\n', '\0'], StringSplitOptions.RemoveEmptyEntries);
        return ([.. lines.Where(l => l[0] != '#' && Uri.TryCreate(l, UriKind.Absolute, out var uri) && uri is { IsFile: true, Host: "" or "localhost" }).Select(l => new Uri(l).LocalPath)], lines is ["cut", ..]);
    }

    /// <summary>What is given to a program that asks, by the form it asks for; each is made when it is.</summary>
    /// <param name="lent">It stands there for a paste of the assistant's alone, and no history of the person's is to keep it.</param>
    public static IReadOnlyDictionary<string, Func<byte[]>> Given(ClipboardContent content, bool lent)
    {
        var forms = new Dictionary<string, Func<byte[]>>(StringComparer.Ordinal);
        if (content.Parts.Count > 0)
        {
            foreach (var part in content.Parts)
                forms.TryAdd(part.Form, () => part.Data);
        }
        else
        {
            if (content.Text is { } text)
                foreach (var form in Texts)
                    forms[form] = () => Encoding.UTF8.GetBytes(text.ReplaceLineEndings("\n"));
            if (content.Files.Count > 0)
            {
                var uris = content.Files.Select(f => new UriBuilder("file", "") { Path = Uri.EscapeDataString(f).Replace("%2F", "/", StringComparison.Ordinal) }.Uri.AbsoluteUri).ToList();
                forms[Gnome] = () => Encoding.UTF8.GetBytes($"{(content.Cut ? "cut" : "copy")}\n{string.Join('\n', uris)}");
                forms[Uris] = () => Encoding.UTF8.GetBytes(string.Concat(uris.Select(u => u + "\r\n")));
                forms[Kde] = () => [content.Cut ? (byte)'1' : (byte)'0'];
            }

            if (content.PictureFile is { } picture)
                forms[Path.GetExtension(picture).Equals(".png", StringComparison.OrdinalIgnoreCase) ? Png : "image/jpeg"] = () => File.ReadAllBytes(picture);
        }

        if (lent)
            forms.TryAdd(Secret, () => "secret"u8.ToArray());
        return forms;
    }
}
