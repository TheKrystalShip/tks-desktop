using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Captures;

/// <summary>
/// A picture in the colours of video: the brightness of each pixel, and the colour of each four together. Windows' writer does not say by which rule they are made,
/// so they are made by the one players guess: BT.709 from 720 rows on, and BT.601 below.
/// </summary>
internal static class Nv12
{
    public static bool High(int height) => height >= 720;

    public static int Size(int width, int height) => width * height * 3 / 2;

    /// <param name="to">Rows of <paramref name="frame"/>'s width, which is even as its height is.</param>
    public static unsafe void Write(Frame frame, byte* to)
    {
        var (width, height, pixels) = (frame.Width, frame.Height, frame.Pixels);
        var (light, colour) = ((nint)to, (nint)(to + width * height));
        // How much of blue, green and red each of the three has, in 256ths.
        var (yb, yg, yr, ub, ug, ur, vb, vg, vr) = High(height) ? (16, 157, 47, 112, -86, -26, -10, -102, 112) : (25, 129, 66, 112, -74, -38, -18, -94, 112);
        Parallel.For(0, height / 2, half =>
        {
            for (var row = 0; row < 2; row++)
            {
                var y = half * 2 + row;
                var from = y * width * 4;
                var into = (byte*)light + y * width;
                for (var x = 0; x < width; x++, from += 4)
                    into[x] = (byte)((yb * pixels[from] + yg * pixels[from + 1] + yr * pixels[from + 2] + 128 >> 8) + 16);
            }

            var (above, below) = (half * 2 * width * 4, (half * 2 + 1) * width * 4);
            var uv = (byte*)colour + half * width;
            for (var x = 0; x < width; x += 2, above += 8, below += 8)
            {
                var blue = pixels[above] + pixels[above + 4] + pixels[below] + pixels[below + 4];
                var green = pixels[above + 1] + pixels[above + 5] + pixels[below + 1] + pixels[below + 5];
                var red = pixels[above + 2] + pixels[above + 6] + pixels[below + 2] + pixels[below + 6];
                uv[x] = (byte)((ub * blue + ug * green + ur * red + 512 >> 10) + 128);
                uv[x + 1] = (byte)((vb * blue + vg * green + vr * red + 512 >> 10) + 128);
            }
        });
    }
}
