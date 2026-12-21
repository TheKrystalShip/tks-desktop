namespace TheKrystalShip.Desktop.Bubble;

/// <summary>
/// The bubble's one liquid shape, as the reference finds it (<c>bubbleField</c>): the core and its crown, each a disc blurred
/// by <see cref="Soft"/>, merged on a grid; the shape's edge lies where the field crosses <see cref="Edge"/>.
/// </summary>
public static class BubbleShape
{
    public const double Edge = 0.43;

    public const int Step = 3;

    /// <summary>The grid's points on a side.</summary>
    public const int Side = (int)SpeakingPresence.Box / Step + 1;

    private const double Soft = 6;
    private const int RMax = 56;
    private const int DMax = 96;
    private const int Row = DMax + 1;

    private static readonly float[] Blurred = Table();

    // I0(x)·e^(−x), the exponentially scaled modified Bessel function (Abramowitz and Stegun 9.8.1, 9.8.2).
    private static double BesselI0E(double x)
    {
        if (x < 3.75)
        {
            var t = Math.Pow(x / 3.75, 2);
            return (1 + t * (3.5156229 + t * (3.0899424 + t * (1.2067492 + t * (0.2659732 + t * (0.0360768 + t * 0.0045813)))))) * Math.Exp(-x);
        }

        var u = 3.75 / x;
        return (0.39894228 + u * (0.01328592 + u * (0.00225319 + u * (-0.00157565 + u * (0.00916281 + u * (-0.02057706 + u * (0.02635537
            + u * (-0.01647633 + u * 0.00392377)))))))) / Math.Sqrt(x);
    }

    // The value of a disc of radius r blurred by Soft at distance d from its centre, by Simpson's rule, for whole r and d.
    private static float[] Table()
    {
        const double s2 = Soft * Soft;
        var table = new float[(RMax + 1) * Row];
        for (var r = 1; r <= RMax; r++)
        {
            const int n = 32;
            var h = (double)r / n;
            for (var d = 0; d <= DMax; d++)
            {
                double sum = 0;
                for (var k = 0; k <= n; k++)
                {
                    var rho = k * h;
                    var f = (rho / s2) * Math.Exp(-((rho - d) * (rho - d)) / (2 * s2)) * BesselI0E((rho * d) / s2);
                    sum += f * (k is 0 or n ? 1 : k % 2 == 1 ? 4 : 2);
                }

                table[r * Row + d] = (float)((sum * h) / 3);
            }
        }

        return table;
    }

    private static double BlurredDisc(double r, double d)
    {
        if (d >= DMax) return 0;
        var rc = Math.Min(RMax - 1, Math.Max(1, r));
        var (r0, d0) = ((int)Math.Floor(rc), (int)Math.Floor(d));
        var (fr, fd) = (rc - r0, d - d0);
        double At(int rr, int dd) => Blurred[rr * Row + dd];
        var a = At(r0, d0) + (At(r0, d0 + 1) - At(r0, d0)) * fd;
        var b = At(r0 + 1, d0) + (At(r0 + 1, d0 + 1) - At(r0 + 1, d0)) * fd;
        return a + (b - a) * fr;
    }

    /// <summary>Fills <paramref name="into"/>, <see cref="Side"/> by <see cref="Side"/> row by row, with the merged field.</summary>
    public static void Field(PresenceState s, float[] into)
    {
        const double c = SpeakingPresence.Box / 2;
        Span<(double X, double Y, double R, double W, double Reach)> discs = stackalloc (double, double, double, double, double)[1 + SpeakingPresence.PointCount];
        var count = 0;
        discs[count++] = (c, c, s.CoreR, 1, Math.Pow(s.CoreR + 4 * Soft, 2));
        foreach (var (x, y, r) in s.Points)
        {
            // A point counts by the share of it that stands outside the core, so one sunk in the core leaves the circle round.
            var beyond = (Math.Sqrt(x * x + y * y) + r - s.CoreR) / (2 * r);
            if (beyond > 0)
                discs[count++] = (c + x, c + y, r, Math.Min(1, beyond), Math.Pow(r + 4 * Soft, 2));
        }

        for (var j = 0; j < Side; j++)
        {
            for (var i = 0; i < Side; i++)
            {
                double open = 1;
                foreach (var disc in discs[..count])
                {
                    var (dx, dy) = (i * Step - disc.X, j * Step - disc.Y);
                    var d2 = dx * dx + dy * dy;
                    if (d2 < disc.Reach)
                        open *= 1 - Math.Min(1, disc.W * BlurredDisc(disc.R, Math.Sqrt(d2)));
                }

                into[j * Side + i] = (float)(1 - open);
            }
        }
    }
}
