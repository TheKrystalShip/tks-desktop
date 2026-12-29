using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Captures;

/// <summary>What is captured, out of what the model gave: a box it read off a picture is seldom exact, and its program knows where the thing stands.</summary>
internal static class CaptureArea
{
    /// <summary>
    /// The thing a box is meant for, or null when it is none that the program tells of. Of a box that is off, mostly one edge alone is wrong, so the thing that
    /// shares three of them is meant; or else the one that covers nearly the same.
    /// </summary>
    public static ShapeInfo? Meant(Area asked, IReadOnlyList<ShapeInfo> shapes)
    {
        const int three = 3;
        const double nearlySame = 0.75;
        var hair = Math.Max(asked.Width, asked.Height) * 3 / 100 + 6;
        return shapes.Where(s => Edges(s.Area) >= three || Alike(s.Area, asked) > nearlySame).OrderByDescending(s => (Edges(s.Area), Alike(s.Area, asked))).FirstOrDefault();

        int Edges(Area a) => new[] { a.X - asked.X, a.Y - asked.Y, a.Right - asked.Right, a.Bottom - asked.Bottom }.Count(d => Math.Abs(d) <= hair);
    }

    /// <summary>The pictures and tables a box goes through, neither holding them whole nor leaving them out.</summary>
    public static IReadOnlyList<ShapeInfo> Cut(Area asked, IReadOnlyList<ShapeInfo> shapes) =>
        [.. shapes.Where(s => s.Kind != ShapeKind.Group && Size(s.Area.Within(asked)) / Math.Max(1, Size(s.Area)) is > 0.08 and < 0.92)];

    /// <summary>How much two areas are one: what they share, out of what they cover together, 0 to 1.</summary>
    public static double Alike(Area a, Area b)
    {
        var shared = Size(a.Within(b));
        return shared == 0 ? 0 : shared / (Size(a) + Size(b) - shared);
    }

    private static double Size(Area a) => a.IsEmpty ? 0 : (double)a.Width * a.Height;

    /// <summary>The one colour nearly all of a picture has, or null when it shows something.</summary>
    public static (byte R, byte G, byte B)? OneColour(Frame frame)
    {
        // A prime, so that the pixels looked at stand in no column.
        const int step = 97;
        const double nearlyAll = 0.985;
        var seen = new Dictionary<int, int>();
        var count = 0;
        for (var at = 0; at + 3 < frame.Pixels.Length; at += step * 4, count++)
        {
            var colour = frame.Pixels[at] >> 3 | frame.Pixels[at + 1] >> 3 << 5 | frame.Pixels[at + 2] >> 3 << 10;
            seen[colour] = seen.GetValueOrDefault(colour) + 1;
        }

        var (most, times) = seen.MaxBy(s => s.Value);
        return times < count * nearlyAll ? null : ((byte)((most >> 10 & 31) << 3), (byte)((most >> 5 & 31) << 3), (byte)((most & 31) << 3));
    }

    /// <summary>The size a clip of an area has: made to fit, and even, as video needs it.</summary>
    public static (int Width, int Height) Fitted(Area area, int longest, int shortest)
    {
        var scale = Math.Min(1, Math.Min((double)longest / Math.Max(area.Width, area.Height), (double)shortest / Math.Min(area.Width, area.Height)));
        return (Math.Max(2, (int)(area.Width * scale) & ~1), Math.Max(2, (int)(area.Height * scale) & ~1));
    }

    /// <summary>A file of its own for a capture, named for what is on it and the moment.</summary>
    public static string PathFor(string folder, string about, DateTimeOffset now, string ending)
    {
        const int longest = 60;
        var name = string.Concat(about.Where(c => char.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.Format).Select(c => char.IsControl(c) || "<>:\"/\\|?*".Contains(c) ? ' ' : c));
        name = string.Join(' ', name.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        name = (name.Length > longest ? name[..longest] : name).Trim(' ', '.');
        var path = Path.Combine(folder, $"{(name.Length == 0 ? "Screen" : name)} {now:yyyy-MM-dd HH.mm.ss}");
        for (var i = 1; ; i++)
        {
            var file = $"{path}{(i == 1 ? "" : $" ({i})")}.{ending}";
            if (!File.Exists(file))
                return file;
        }
    }
}
