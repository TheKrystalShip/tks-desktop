namespace TheKrystalShip.Desktop.Screen;

/// <summary>Where a window can be put.</summary>
public enum Place
{
    Minimized,
    Maximized,

    /// <summary>At its own size again, up from the taskbar or down from filling the screen.</summary>
    Restored,

    Center,
    Left,
    Right,
    Top,
    Bottom,
    TopLeft,
    TopRight,
    BottomLeft,
    BottomRight,
}

/// <summary>The places of a screen and the way from one screen to another, for any number of them.</summary>
public static class Places
{
    /// <summary>The names the model gives them by.</summary>
    public const string Names = "minimized, maximized, restored, center, left, right, top, bottom, top left, top right, bottom left or bottom right";

    /// <summary>The place a name means, however it is written; null when it means none.</summary>
    public static Place? Read(string name) => string.Join(' ', name.ToLowerInvariant().Split([' ', '-', '_'], StringSplitOptions.RemoveEmptyEntries).Where(w => w is not ("half" or "side" or "quarter" or "corner"))) switch
    {
        "minimized" or "minimize" or "minimised" or "minimise" => Place.Minimized,
        "maximized" or "maximize" or "maximised" or "maximise" => Place.Maximized,
        "restored" or "restore" => Place.Restored,
        "center" or "centre" or "middle" => Place.Center,
        "left" => Place.Left,
        "right" => Place.Right,
        "top" => Place.Top,
        "bottom" => Place.Bottom,
        "top left" => Place.TopLeft,
        "top right" => Place.TopRight,
        "bottom left" => Place.BottomLeft,
        "bottom right" => Place.BottomRight,
        _ => null,
    };

    /// <summary>What a window at a place is said to be in, on a screen.</summary>
    public static string Called(Place place) => place switch
    {
        Place.Left or Place.Right or Place.Top or Place.Bottom => $"the {place.ToString().ToLowerInvariant()} half",
        Place.TopLeft => "the top left quarter",
        Place.TopRight => "the top right quarter",
        Place.BottomLeft => "the bottom left quarter",
        Place.BottomRight => "the bottom right quarter",
        _ => "the middle",
    };

    /// <summary>The half or the quarter of a screen's room that is a place; null for a place that is none.</summary>
    public static Area? Part(Place place, Area room)
    {
        var (left, top) = (room.Width / 2, room.Height / 2);
        // The second half takes the pixel that is left over.
        var (right, bottom) = (room.Width - left, room.Height - top);
        return place switch
        {
            Place.Left => room with { Width = left },
            Place.Right => room with { X = room.X + left, Width = right },
            Place.Top => room with { Height = top },
            Place.Bottom => room with { Y = room.Y + top, Height = bottom },
            Place.TopLeft => new Area(room.X, room.Y, left, top),
            Place.TopRight => new Area(room.X + left, room.Y, right, top),
            Place.BottomLeft => new Area(room.X, room.Y + top, left, bottom),
            Place.BottomRight => new Area(room.X + left, room.Y + top, right, bottom),
            _ => null,
        };
    }

    /// <summary>
    /// The middle of <paramref name="room"/> for a window of a size, no larger than the room. One whose size cannot change keeps it, and
    /// its title bar stays in reach.
    /// </summary>
    public static Area Middle(Area window, Area room, bool keepsSize = false)
    {
        var (width, height) = keepsSize ? (window.Width, window.Height) : (Math.Min(window.Width, room.Width), Math.Min(window.Height, room.Height));
        return new Area(room.X + Math.Max(0, room.Width - width) / 2, room.Y + Math.Max(0, room.Height - height) / 2, width, height);
    }

    /// <summary>A window of the size it is, moved no further than it takes to stand within <paramref name="room"/>.</summary>
    public static Area Inside(Area window, Area room) => window with
    {
        X = Math.Max(room.X, Math.Min(window.X, room.Right - window.Width)),
        Y = Math.Max(room.Y, Math.Min(window.Y, room.Bottom - window.Height)),
    };

    /// <summary>
    /// The screen that is meant, seen from the one a window is on: a number, <c>main</c>, <c>other</c> where there are two, or a side, which
    /// is the next screen that way. Null when there is none.
    /// </summary>
    public static MonitorInfo? Screen(string name, MonitorInfo from, IReadOnlyList<MonitorInfo> all)
    {
        var word = name.Trim().ToLowerInvariant();
        foreach (var filler in (string[])["the ", "monitor ", "screen "])
            word = word.StartsWith(filler, StringComparison.Ordinal) ? word[filler.Length..] : word;
        foreach (var filler in (string[])[" monitor", " screen", " one"])
            word = word.EndsWith(filler, StringComparison.Ordinal) ? word[..^filler.Length] : word;
        if (int.TryParse(word, System.Globalization.CultureInfo.InvariantCulture, out var number))
            return all.FirstOrDefault(m => m.Number == number);
        return word switch
        {
            "main" or "primary" => all.FirstOrDefault(m => m.Primary),
            "other" or "second" or "next" => all.Count == 2 ? all.First(m => m.Number != from.Number) : null,
            "left" => Next(-1, 0),
            "right" => Next(1, 0),
            "above" or "top" or "up" or "upper" => Next(0, -1),
            "below" or "bottom" or "down" or "lower" => Next(0, 1),
            _ => null,
        };

        // Those that lie more to that side than to another, the nearest first.
        MonitorInfo? Next(int across, int down) => all.Where(m => m.Number != from.Number)
            .Select(m => (Monitor: m, X: Middle2(m).X - Middle2(from).X, Y: Middle2(m).Y - Middle2(from).Y))
            .Where(m => across != 0 ? m.X * across > 0 && Math.Abs(m.X) >= Math.Abs(m.Y) : m.Y * down > 0 && Math.Abs(m.Y) > Math.Abs(m.X))
            .OrderBy(m => Math.Abs(m.X) + Math.Abs(m.Y)).Select(m => m.Monitor).FirstOrDefault();

        // Twice the middle, which is always a whole number.
        static (int X, int Y) Middle2(MonitorInfo m) => (2 * m.Bounds.X + m.Bounds.Width, 2 * m.Bounds.Y + m.Bounds.Height);
    }

    /// <summary>The screens as they stand, from left to right, for whoever has to name one; empty where there is one alone.</summary>
    public static string Told(IReadOnlyList<MonitorInfo> all) => all.Count < 2 ? "" :
        $"There are {all.Count} monitors, from left to right: {string.Join(", ", all.OrderBy(m => m.Bounds.X).ThenBy(m => m.Bounds.Y).Select(m => m.Primary ? $"{m.Number} (the main one)" : $"{m.Number}"))}.";
}
