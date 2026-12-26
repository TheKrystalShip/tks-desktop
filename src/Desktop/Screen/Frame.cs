using System.Buffers.Binary;
using System.IO.Compression;
using System.IO.Hashing;

namespace TheKrystalShip.Desktop.Screen;

/// <summary>A picture of part of the screen: four bytes a pixel (blue, green, red, unused), row by row.</summary>
public sealed class Frame(int width, int height, byte[] pixels)
{
    // The side of the squares a frame is compared in.
    private const int Cell = 16;

    /// <summary>A caret that blinks, a clock that ticks or a cursor's shade is not the screen changing: this many cells have to differ.</summary>
    public const int CellsThatCount = 3;

    // How far a colour moves before it is another colour: past the noise of a gradient redrawn.
    private const int Shade = 24;

    public int Width { get; } = width;

    public int Height { get; } = height;

    public byte[] Pixels { get; } = pixels.Length == width * height * 4
        ? pixels
        : throw new ArgumentException($"{width}x{height} takes {width * height * 4} bytes, not {pixels.Length}.", nameof(pixels));

    /// <summary>The part of the frame that something of this program's own covered, which no comparison counts.</summary>
    public Area Covered { get; init; }

    /// <summary>Whether the frame shows something else than <paramref name="other"/>, past a blinking caret and outside the cells to pass over.</summary>
    public bool DiffersFrom(Frame other, IReadOnlySet<int>? but = null) =>
        Width != other.Width || Height != other.Height || CellsFrom(other).Where(c => but?.Contains(c) != true).Take(CellsThatCount).Count() == CellsThatCount;

    /// <summary>The cells in which the frame shows something else than <paramref name="other"/>, one of the same size, numbered row by row.</summary>
    public IEnumerable<int> CellsFrom(Frame other)
    {
        for (int top = 0, number = 0; top < Height; top += Cell)
        {
            for (var left = 0; left < Width; left += Cell, number++)
            {
                var cell = new Area(left, top, Cell, Cell);
                if (cell.Within(Covered).IsEmpty && cell.Within(other.Covered).IsEmpty && CellDiffers(other, left, top))
                    yield return number;
            }
        }
    }

    /// <summary>How many cells the frame is compared in.</summary>
    public int Cells => Across * ((Height + Cell - 1) / Cell);

    private int Across => (Width + Cell - 1) / Cell;

    /// <summary>The cells that stand in a part of the frame, with <paramref name="around"/> more on each side.</summary>
    public IEnumerable<int> CellsIn(Area part, int around = 0)
    {
        var within = part.Within(new Area(0, 0, Width, Height));
        if (within.IsEmpty)
            yield break;
        for (var row = Math.Max(0, within.Y / Cell - around); row <= Math.Min((Height - 1) / Cell, (within.Bottom - 1) / Cell + around); row++)
            for (var column = Math.Max(0, within.X / Cell - around); column <= Math.Min(Across - 1, (within.Right - 1) / Cell + around); column++)
                yield return row * Across + column;
    }

    /// <summary>The cells given and those within <paramref name="around"/> of one.</summary>
    public HashSet<int> CellsAround(IEnumerable<int> cells, int around) =>
        [.. cells.SelectMany(c => CellsIn(new Area(c % Across * Cell, c / Across * Cell, 1, 1), around))];

    /// <summary>
    /// What slid in the frame since <paramref name="before"/>, one of the same size: the part that changed, and by how many pixels what is
    /// in it went up (for <paramref name="down"/>, as a page does that is scrolled down) or down. Null when nothing in it says how many.
    /// </summary>
    public (Area Part, int? By) SlidSince(Frame before, bool down)
    {
        const int least = 4, enough = 8;
        var part = CellsFrom(before).Aggregate(default(Area), (all, c) => all.Around(new Area(c % Across * Cell, c / Across * Cell, Cell, Cell)))
            .Within(new Area(0, 0, Width, Height));
        if (part.IsEmpty)
            return (part, null);

        // Told by narrow columns, as a scroll bar beside the text goes its own way and a list beside it none.
        const int columns = 24;
        var width = Math.Max(1, part.Width / columns);
        var told = new List<(ulong[] Was, ulong[] Now, int[] Rows)>();
        for (var x = part.X; x + width <= part.Right; x += width)
        {
            var (was, now) = (Rows(before, x), Rows(this, x));
            // A row like the one above it, as of an empty part, says nothing of where it came from, nor does one that stayed.
            int[] moved = [.. Enumerable.Range(1, part.Height - 1).Where(y => now[y] != now[y - 1] && now[y] != was[y])];
            if (moved.Length > 0)
                told.Add((was, now, moved));
        }

        (int By, double Share) best = default;
        for (var by = least; by < part.Height * 3 / 4; by++)
        {
            var (same, all) = (0, 0);
            foreach (var (was, now, rows) in told)
                foreach (var y in rows)
                    if ((down ? y + by : y - by) is var from && from >= 1 && from < part.Height)
                    {
                        all++;
                        // With the row above it, or a thick line is taken for one that lies a pixel off.
                        same += now[y] == was[from] && now[y - 1] == was[from - 1] ? 1 : 0;
                    }

            if (same >= enough && (double)same / all is var share && share > best.Share)
                best = (by, share);
        }

        return (part, best.Share >= 0.5 ? best.By : null);

        ulong[] Rows(Frame frame, int x) => [.. Enumerable.Range(part.Y, part.Height).Select(y => XxHash3.HashToUInt64(frame.Pixels.AsSpan((y * Width + x) * 4, width * 4)))];
    }

    private bool CellDiffers(Frame other, int left, int top)
    {
        var bottom = Math.Min(top + Cell, Height);
        var bytes = (Math.Min(left + Cell, Width) - left) * 4;
        for (var y = top; y < bottom; y++)
        {
            var at = (y * Width + left) * 4;
            var mine = Pixels.AsSpan(at, bytes);
            var theirs = other.Pixels.AsSpan(at, bytes);
            if (mine.SequenceEqual(theirs))
                continue;
            for (var i = 0; i < bytes; i++)
                if (i % 4 != 3 && Math.Abs(mine[i] - theirs[i]) > Shade)
                    return true;
        }

        return false;
    }

    /// <summary>The frame made to fit in <paramref name="width"/> by <paramref name="height"/>, each pixel the mean of those it stands for; itself when it fits.</summary>
    public Frame FitIn(int width, int height)
    {
        var scale = Math.Min((double)width / Width, (double)height / Height);
        if (scale >= 1)
            return this;

        var (w, h) = (Math.Max(1, (int)(Width * scale)), Math.Max(1, (int)(Height * scale)));
        var result = new byte[w * h * 4];
        var columns = Weights(Width, w);
        var rows = Weights(Height, h);
        Parallel.For(0, h, y =>
        {
            Span<float> sum = stackalloc float[3];
            for (var x = 0; x < w; x++)
            {
                sum.Clear();
                foreach (var (sy, wy) in rows[y])
                {
                    var row = sy * Width * 4;
                    foreach (var (sx, wx) in columns[x])
                    {
                        var weight = wx * wy;
                        var at = row + sx * 4;
                        sum[0] += Pixels[at] * weight;
                        sum[1] += Pixels[at + 1] * weight;
                        sum[2] += Pixels[at + 2] * weight;
                    }
                }

                var to = (y * w + x) * 4;
                for (var c = 0; c < 3; c++)
                    result[to + c] = (byte)Math.Min(255, sum[c] + 0.5f);
                result[to + 3] = 255;
            }
        });
        return new Frame(w, h, result);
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

    /// <summary>The most a picture may weigh: under the 8 MB past which the harness shows the model none.</summary>
    public const int MostBytes = 7_500_000;

    /// <summary>The frame as a PNG file of at most <paramref name="bytes"/>: made smaller where a busy screen weighs more.</summary>
    public byte[] PngWithin(int bytes)
    {
        var frame = this;
        while (true)
        {
            var png = frame.Png();
            if (png.Length <= bytes || (frame.Width <= 320 && frame.Height <= 240))
                return png;
            var scale = Math.Min(0.9, Math.Sqrt((double)bytes / png.Length) * 0.95);
            frame = frame.FitIn(Math.Max(1, (int)(frame.Width * scale)), Math.Max(1, (int)(frame.Height * scale)));
        }
    }

    /// <summary>The frame as a PNG file, which keeps small text as it is on the screen.</summary>
    public byte[] Png()
    {
        using var output = new MemoryStream();
        output.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);

        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, Width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), Height);
        header[8] = 8; // bits a channel
        header[9] = 2; // red, green, blue
        Chunk(output, "IHDR"u8, header);

        using (var data = new MemoryStream())
        {
            using (var deflate = new ZLibStream(data, CompressionLevel.Fastest, leaveOpen: true))
            {
                // Each row says how it differs from the one above it, which a screen's flat areas make zeroes of.
                var stride = Width * 3;
                var above = new byte[stride];
                var row = new byte[stride];
                var line = new byte[stride + 1];
                line[0] = 2;
                for (var y = 0; y < Height; y++)
                {
                    var from = Pixels.AsSpan(y * Width * 4, Width * 4);
                    for (int x = 0, at = 0; x < stride; x += 3, at += 4)
                        (row[x], row[x + 1], row[x + 2]) = (from[at + 2], from[at + 1], from[at]);
                    for (var x = 0; x < stride; x++)
                        line[x + 1] = (byte)(row[x] - above[x]);
                    deflate.Write(line);
                    (above, row) = (row, above);
                }
            }

            Chunk(output, "IDAT"u8, data.ToArray());
        }

        Chunk(output, "IEND"u8, []);
        return output.ToArray();
    }

    private static void Chunk(Stream output, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
        output.Write(number);
        output.Write(type);
        output.Write(data);
        var crc = new Crc32();
        crc.Append(type);
        crc.Append(data);
        BinaryPrimitives.WriteUInt32BigEndian(number, crc.GetCurrentHashAsUInt32());
        output.Write(number);
    }
}
