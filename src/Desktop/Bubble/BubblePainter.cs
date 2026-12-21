namespace TheKrystalShip.Desktop.Bubble;

/// <summary>
/// Draws the bubble as the reference's <c>drawBubble</c> does (the glow behind, the ripples, the liquid shape on top, all in
/// the accent) into premultiplied pixels, for a surface that has no canvas.
/// </summary>
public sealed class BubblePainter
{
    private const double Glow = 54;
    private const double Ring = 36;
    private const double RingWidth = 2;

    private readonly float[] _field = new float[BubbleShape.Side * BubbleShape.Side];

    /// <summary>
    /// Fills <paramref name="pixels"/> (<paramref name="size"/> square; blue, green, red and alpha, premultiplied) with the box
    /// of the bubble in <paramref name="state"/>, the box scaled to the square and the bubble's own scale and opacity applied.
    /// </summary>
    public void Paint(PresenceState state, int size, (byte R, byte G, byte B) accent, Span<byte> pixels)
    {
        BubbleShape.Field(state, _field);
        const double c = SpeakingPresence.Box / 2;
        // One pixel of the square, in the box's units: the bubble's own scale shrinks it about its centre.
        var unit = SpeakingPresence.Box / size / Math.Max(0.01, state.Scale);
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var bx = c + (x + 0.5 - size / 2.0) * unit;
                var by = c + (y + 0.5 - size / 2.0) * unit;
                var distance = Math.Sqrt((bx - c) * (bx - c) + (by - c) * (by - c));

                var alpha = GlowAt(distance / (Glow * state.GlowScale)) * state.GlowOpacity;
                foreach (var (opacity, scale) in state.Rings)
                {
                    if (opacity <= 0) continue;
                    var from = Math.Abs(distance - (Ring * scale - RingWidth / 2)) - RingWidth / 2;
                    alpha = Over(alpha, opacity * Math.Clamp(0.5 - from / unit, 0, 1));
                }

                alpha = Over(alpha, Shape(bx, by, unit)) * state.Opacity;
                var at = (y * size + x) * 4;
                pixels[at] = (byte)(accent.B * alpha + 0.5);
                pixels[at + 1] = (byte)(accent.G * alpha + 0.5);
                pixels[at + 2] = (byte)(accent.R * alpha + 0.5);
                pixels[at + 3] = (byte)(255 * alpha + 0.5);
            }
        }
    }

    private static double Over(double below, double above) => above + below * (1 - above);

    // The glow's gradient: whole at the centre, 0.55 at 35 %, 0.18 at 65 %, nothing at its edge.
    private static double GlowAt(double r) => r switch
    {
        >= 1 => 0,
        >= 0.65 => 0.18 * (1 - r) / 0.35,
        >= 0.35 => 0.55 + (0.18 - 0.55) * (r - 0.35) / 0.3,
        _ => 1 + (0.55 - 1) * r / 0.35,
    };

    // How much of a pixel the liquid shape covers: the field's distance from the edge over its slope there.
    private double Shape(double x, double y, double unit)
    {
        var (gx, gy) = (x / BubbleShape.Step, y / BubbleShape.Step);
        if (gx < 0 || gy < 0 || gx >= BubbleShape.Side - 1 || gy >= BubbleShape.Side - 1)
            return 0;
        var (i, j) = ((int)gx, (int)gy);
        var (fx, fy) = (gx - i, gy - j);
        var at = j * BubbleShape.Side + i;
        double tl = _field[at], tr = _field[at + 1], bl = _field[at + BubbleShape.Side], br = _field[at + BubbleShape.Side + 1];
        var top = tl + (tr - tl) * fx;
        var bottom = bl + (br - bl) * fx;
        var value = top + (bottom - top) * fy;
        var slopeX = ((tr - tl) * (1 - fy) + (br - bl) * fy) / BubbleShape.Step;
        var slopeY = (bottom - top) / BubbleShape.Step;
        var slope = Math.Sqrt(slopeX * slopeX + slopeY * slopeY);
        return slope < 1e-6
            ? value > BubbleShape.Edge ? 1 : 0
            : Math.Clamp((value - BubbleShape.Edge) / (slope * unit) + 0.5, 0, 1);
    }
}
