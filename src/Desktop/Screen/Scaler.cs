namespace TheKrystalShip.Desktop.Screen;

/// <summary>Makes pictures of one size into pictures of another, smaller one: each pixel is the mean of those it stands for.</summary>
internal sealed class Scaler(int fromWidth, int fromHeight, int toWidth, int toHeight)
{
    private readonly (int Source, float Weight)[][] _columns = Weights(fromWidth, toWidth), _rows = Weights(fromHeight, toHeight);

    public void Scale(byte[] from, byte[] to)
    {
        if (fromWidth == toWidth && fromHeight == toHeight)
        {
            from.CopyTo(to, 0);
            return;
        }

        Parallel.For(0, toHeight, y =>
        {
            for (var x = 0; x < toWidth; x++)
            {
                float blue = 0, green = 0, red = 0;
                foreach (var (sy, wy) in _rows[y])
                {
                    var row = sy * fromWidth * 4;
                    foreach (var (sx, wx) in _columns[x])
                    {
                        var weight = wx * wy;
                        var at = row + sx * 4;
                        blue += from[at] * weight;
                        green += from[at + 1] * weight;
                        red += from[at + 2] * weight;
                    }
                }

                var into = (y * toWidth + x) * 4;
                to[into] = (byte)Math.Min(255, blue + 0.5f);
                to[into + 1] = (byte)Math.Min(255, green + 0.5f);
                to[into + 2] = (byte)Math.Min(255, red + 0.5f);
                to[into + 3] = 255;
            }
        });
    }

    // The source pixels each target pixel covers, with the share of it each has.
    private static (int Source, float Weight)[][] Weights(int source, int target)
    {
        var ratio = (double)source / target;
        var result = new (int, float)[target][];
        for (var i = 0; i < target; i++)
        {
            var (from, to) = (i * ratio, Math.Min(source, (i + 1) * ratio));
            var parts = new List<(int, float)>();
            for (var s = (int)from; s < to; s++)
                parts.Add((s, (float)((Math.Min(to, s + 1) - Math.Max(from, s)) / (to - from))));
            result[i] = [.. parts];
        }

        return result;
    }
}
