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

    // The colours a muted bubble's glyph stands in, as on the sites: light, on the page behind the faded bubble. The desktop has no
    // page behind it, so the bubble brings a disc of its own.
    private static readonly (byte R, byte G, byte B) Ink = (0xE6, 0xEA, 0xF0);
    private static readonly (byte R, byte G, byte B) Ground = (0x0B, 0x0E, 0x13);
    private const double GroundOpacity = 0.75;

    // The red dot of a recording, at the upper right of the core: its middle belongs to who sits in the bubble, and its foot to what is pressed there.
    private static readonly (byte R, byte G, byte B) Red = Captures.OutlineShape.Red;
    private const double DotX = 25.5, DotY = -28, Dot = 9, DotEdge = 3, DotRing = 3;

    private readonly float[] _field = new float[BubbleShape.Side * BubbleShape.Side];

    /// <summary>
    /// Fills <paramref name="pixels"/> (<paramref name="size"/> square; blue, green, red and alpha, premultiplied) with the box
    /// of the bubble in <paramref name="state"/>, the box scaled to the square and the bubble's own scale and opacity applied.
    /// With <paramref name="mark"/> the crossed microphone stands over a muted one, in place of its <paramref name="avatar"/>.
    /// </summary>
    public void Paint(PresenceState state, int size, (byte R, byte G, byte B) accent, Span<byte> pixels, bool mark = true, AvatarFrame? avatar = null, RecordingDot recording = default)
    {
        var marked = mark ? state.Mark : 0;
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

                alpha = Over(alpha, Shape(bx, by, unit));
                double red = accent.R * alpha, green = accent.G * alpha, blue = accent.B * alpha;
                if (avatar is not null && marked < 1 && avatar.Cover(bx - c, by - c, unit) * (1 - marked) is > 0 and var drawn)
                {
                    var with = avatar.Ink;
                    (red, green, blue, alpha) = (red * (1 - drawn) + with.R * drawn, green * (1 - drawn) + with.G * drawn, blue * (1 - drawn) + with.B * drawn, Over(alpha, drawn));
                }

                (red, green, blue, alpha) = (red * state.Opacity, green * state.Opacity, blue * state.Opacity, alpha * state.Opacity);
                if (marked > 0.001)
                {
                    var ground = GroundOpacity * marked * Math.Clamp((SpeakingPresence.Core - distance) / unit + 0.5, 0, 1) * (1 - alpha);
                    (red, green, blue, alpha) = (red + Ground.R * ground, green + Ground.G * ground, blue + Ground.B * ground, alpha + ground);
                    var ink = marked * MicOff.Cover(bx - c, by - c, unit);
                    (red, green, blue, alpha) = (red * (1 - ink) + Ink.R * ink, green * (1 - ink) + Ink.G * ink, blue * (1 - ink) + Ink.B * ink, Over(alpha, ink));
                }

                if (recording.Opacity > 0)
                {
                    // Of one size and strength, whatever the bubble does.
                    var (dx, dy) = ((x + 0.5 - size / 2.0) * SpeakingPresence.Box / size - DotX, (y + 0.5 - size / 2.0) * SpeakingPresence.Box / size - DotY);
                    var (from, one) = (Math.Sqrt(dx * dx + dy * dy), SpeakingPresence.Box / size);
                    Lay(Red, (1 - recording.Ring) * 0.9 * Math.Clamp(0.5 - (Math.Abs(from - Dot * (1 + 1.3 * recording.Ring)) - DotRing / 2) / one, 0, 1));
                    Lay(Ground, Math.Clamp(0.5 - (from - Dot - DotEdge) / one, 0, 1));
                    Lay(Red, Math.Clamp(0.5 - (from - Dot) / one, 0, 1));

                    void Lay((byte R, byte G, byte B) ink, double cover)
                    {
                        cover *= recording.Opacity;
                        (red, green, blue, alpha) = (red * (1 - cover) + ink.R * cover, green * (1 - cover) + ink.G * cover, blue * (1 - cover) + ink.B * cover, Over(alpha, cover));
                    }
                }

                var at = (y * size + x) * 4;
                pixels[at] = (byte)(blue + 0.5);
                pixels[at + 1] = (byte)(green + 0.5);
                pixels[at + 2] = (byte)(red + 0.5);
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

/// <summary>The red dot that says the screen is being recorded.</summary>
/// <param name="Opacity">0 for none.</param>
/// <param name="Ring">How far the ring that goes out from it has come, 0 to 1.</param>
public readonly record struct RecordingDot(double Opacity, double Ring);
