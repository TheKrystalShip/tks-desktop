namespace TheKrystalShip.Desktop.Bubble;

/// <summary>
/// The crossed microphone over a muted bubble: Lucide's <c>mic-off</c> (ISC), the icon the reference shows there, as the lines it is drawn with.
/// </summary>
internal static class MicOff
{
    // The icon is 24 units wide, shown as wide as the core's radius, its lines 2 units thick with round ends.
    private const double Unit = SpeakingPresence.Core / 24;
    private const double HalfLine = 1 * Unit;

    private static readonly (double X1, double Y1, double X2, double Y2)[] Lines =
    [
        .. Path((2, 2), (22, 22)),
        .. Path((12, 19), (12, 22)),
        .. Path((18.89, 13.23), (19, 12), (19, 10)),
        .. Path([(5, 10), .. Arc(12, 12, 7, 180, 45)]),
        .. Path([(9, 9), .. Arc(12, 12, 3, 180, 45)]),
        .. Path([(15, 9.34), .. Arc(12, 5, 3, 0, -153.6)]),
    ];

    /// <summary>How much of a pixel, <paramref name="unit"/> wide, the icon covers at a place measured from the bubble's centre.</summary>
    public static double Cover(double x, double y, double unit)
    {
        var nearest = double.MaxValue;
        foreach (var (x1, y1, x2, y2) in Lines)
        {
            var (dx, dy) = (x2 - x1, y2 - y1);
            var along = Math.Clamp(((x - x1) * dx + (y - y1) * dy) / (dx * dx + dy * dy), 0, 1);
            var (ox, oy) = (x - x1 - along * dx, y - y1 - along * dy);
            nearest = Math.Min(nearest, ox * ox + oy * oy);
        }

        return Math.Clamp((HalfLine - Math.Sqrt(nearest)) / unit + 0.5, 0, 1);
    }

    private static IEnumerable<(double, double, double, double)> Path(params (double X, double Y)[] points) =>
        points.Zip(points.Skip(1), (a, b) => ((a.X - 12) * Unit, (a.Y - 12) * Unit, (b.X - 12) * Unit, (b.Y - 12) * Unit));

    private static IEnumerable<(double, double)> Arc(double cx, double cy, double radius, double from, double to) =>
        Enumerable.Range(0, 13).Select(i => (from + (to - from) * i / 12) * Math.PI / 180).Select(a => (cx + radius * Math.Cos(a), cy + radius * Math.Sin(a)));
}
