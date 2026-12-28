using System.Globalization;

namespace TheKrystalShip.Desktop.Bubble;

/// <summary>What the one in the bubble does.</summary>
public enum AvatarPose
{
    Rests,
    Hears,
    Talks,
    Works,
    Sleeps,
}

/// <summary>One picture of an avatar: rows of squares, set or not.</summary>
public sealed class AvatarFrame(Avatar of, IReadOnlyList<string> rows, double seconds)
{
    private const int Samples = 4;

    public IReadOnlyList<string> Rows => rows;

    public double Seconds => seconds;

    public (byte R, byte G, byte B) Ink => of.Ink;

    /// <summary>How much of a pixel, <paramref name="unit"/> wide, it covers at a place measured from the bubble's centre.</summary>
    public double Cover(double x, double y, double unit)
    {
        var (width, height) = (rows[0].Length * of.Cell.Width, rows.Count * of.Cell.Height);
        if (Math.Abs(x) > width / 2 + unit || Math.Abs(y) > height / 2 + unit)
            return 0;
        var set = 0;
        for (var j = 0; j < Samples; j++)
        {
            for (var i = 0; i < Samples; i++)
            {
                var column = (int)Math.Floor((x + ((i + 0.5) / Samples - 0.5) * unit + width / 2) / of.Cell.Width);
                var row = (int)Math.Floor((y + ((j + 0.5) / Samples - 0.5) * unit + height / 2) / of.Cell.Height);
                if (row >= 0 && row < rows.Count && column >= 0 && column < rows[0].Length && rows[row][column] == '#')
                    set++;
            }
        }

        return set / (double)(Samples * Samples);
    }
}

/// <summary>
/// One who sits in the bubble, moving as the voice does: a text file of small pictures.
/// </summary>
/// <remarks>
/// <c>ink R G B</c> is its colour and <c>cell W H</c> the size of a square, in the box of the bubble. Then each picture: <c>rests</c>, <c>hears</c>,
/// <c>talks</c>, <c>works</c> or <c>sleeps</c> with how long it stands, in milliseconds, and its rows below it, <c>#</c> for a square that is set and <c>.</c>
/// for one that is not. The pictures of a pose follow one another and begin again. A line that begins with <c>;</c> is passed over.
/// </remarks>
public sealed class Avatar
{
    private readonly Dictionary<AvatarPose, List<AvatarFrame>> _frames = [];

    public (byte R, byte G, byte B) Ink { get; private init; }

    public (double Width, double Height) Cell { get; private init; }

    /// <summary>The one of a file; null where there is none.</summary>
    /// <exception cref="FormatException">The file is not one.</exception>
    public static Avatar? In(string file) => File.Exists(file) ? Read(File.ReadLines(file)) : null;

    /// <exception cref="FormatException">The lines are no avatar.</exception>
    public static Avatar Read(IEnumerable<string> lines)
    {
        var said = lines.Select(l => l.Trim()).Where(l => l.Length > 0 && l[0] != ';').ToList();
        double[] Numbers(string name, int count) =>
            said.Select(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries)).FirstOrDefault(w => w[0] == name && w.Length == count + 1) is { } words
                ? [.. words.Skip(1).Select(w => double.Parse(w, CultureInfo.InvariantCulture))] : throw new FormatException($"The avatar has no '{name}'.");
        var (ink, cell) = (Numbers("ink", 3), Numbers("cell", 2));
        var avatar = new Avatar { Ink = ((byte)ink[0], (byte)ink[1], (byte)ink[2]), Cell = (cell[0], cell[1]) };
        for (var i = 0; i < said.Count; i++)
        {
            if (said[i].Split(' ', StringSplitOptions.RemoveEmptyEntries) is not [var name, var stands] || !Enum.TryParse<AvatarPose>(name, ignoreCase: true, out var pose))
                continue;
            var rows = said.Skip(i + 1).TakeWhile(l => l[0] is '#' or '.').ToList();
            if (rows.Count == 0 || rows.Exists(r => r.Length != rows[0].Length))
                throw new FormatException($"A picture of '{name}' has no rows, or rows of different lengths.");
            if (!avatar._frames.TryGetValue(pose, out var frames))
                avatar._frames[pose] = frames = [];
            frames.Add(new AvatarFrame(avatar, rows, double.Parse(stands, CultureInfo.InvariantCulture) / 1000));
        }

        return avatar._frames.ContainsKey(AvatarPose.Rests) ? avatar : throw new FormatException("The avatar has no picture of 'rests'.");
    }

    /// <summary>The picture of a pose that stands at a time; the first of it where nothing moves. A pose without pictures is the one at rest.</summary>
    public AvatarFrame At(AvatarPose pose, double seconds, bool still)
    {
        var frames = _frames.GetValueOrDefault(pose) ?? _frames[AvatarPose.Rests];
        var into = seconds % Math.Max(0.001, frames.Sum(f => f.Seconds));
        foreach (var frame in still ? [] : frames)
            if ((into -= frame.Seconds) < 0)
                return frame;
        return frames[0];
    }
}
