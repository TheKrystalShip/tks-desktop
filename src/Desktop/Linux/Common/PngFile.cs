using System.Buffers.Binary;
using System.IO.Compression;

using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Linux.Common;

/// <summary>Reads a PNG as programs put one on the clipboard: eight bits a colour, with a palette or without, and not interlaced.</summary>
internal static class PngFile
{
    private const int Most = 16_384;

    /// <summary>The picture, or null for one of another kind or a broken one.</summary>
    public static Frame? Read(ReadOnlySpan<byte> file)
    {
        ReadOnlySpan<byte> begins = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        if (!file.StartsWith(begins))
            return null;
        try
        {
            var (width, height, kind) = (0, 0, 0);
            byte[] palette = [], clear = [];
            using var packed = new MemoryStream();
            for (var at = begins.Length; at + 12 <= file.Length;)
            {
                var length = BinaryPrimitives.ReadInt32BigEndian(file[at..]);
                var name = file.Slice(at + 4, 4);
                var data = file.Slice(at + 8, length);
                if (name.SequenceEqual("IHDR"u8))
                {
                    (width, height, kind) = (BinaryPrimitives.ReadInt32BigEndian(data), BinaryPrimitives.ReadInt32BigEndian(data[4..]), data[9]);
                    if (data[8] != 8 || data[12] != 0 || width is <= 0 or > Most || height is <= 0 or > Most)
                        return null;
                }
                else if (name.SequenceEqual("PLTE"u8))
                    palette = data.ToArray();
                else if (name.SequenceEqual("tRNS"u8))
                    clear = data.ToArray();
                else if (name.SequenceEqual("IDAT"u8))
                    packed.Write(data);
                at += 12 + length;
            }

            var each = kind switch { 0 or 3 => 1, 2 => 3, 4 => 2, 6 => 4, _ => 0 };
            if (each == 0 || width == 0)
                return null;
            packed.Position = 0;
            using var lines = new ZLibStream(packed, CompressionMode.Decompress);
            var pixels = new byte[width * height * 4];
            var (line, above) = (new byte[width * each], new byte[width * each]);
            for (var y = 0; y < height; y++, (line, above) = (above, line))
            {
                var how = lines.ReadByte();
                lines.ReadExactly(line);
                Undo(how, line, above, each);
                for (var x = 0; x < width; x++)
                {
                    var from = line.AsSpan(x * each, each);
                    var (r, g, b, a) = kind switch
                    {
                        0 => (from[0], from[0], from[0], (byte)255),
                        2 => (from[0], from[1], from[2], (byte)255),
                        3 => (palette[from[0] * 3], palette[from[0] * 3 + 1], palette[from[0] * 3 + 2], from[0] < clear.Length ? clear[from[0]] : (byte)255),
                        4 => (from[0], from[0], from[0], from[1]),
                        _ => (from[0], from[1], from[2], from[3]),
                    };
                    // On white, as a picture with nothing behind it is mostly seen.
                    var to = pixels.AsSpan((y * width + x) * 4, 4);
                    byte On(byte c) => (byte)((c * a + 255 * (255 - a)) / 255);
                    (to[0], to[1], to[2], to[3]) = (On(b), On(g), On(r), 255);
                }
            }

            return new Frame(width, height, pixels);
        }
        catch (Exception ex) when (ex is InvalidDataException or EndOfStreamException or ArgumentOutOfRangeException or IndexOutOfRangeException)
        {
            return null;
        }
    }

    // Each line is written as what it differs by from the pixel before, the line above, or both.
    private static void Undo(int how, Span<byte> line, ReadOnlySpan<byte> above, int each)
    {
        for (var i = 0; i < line.Length; i++)
        {
            int left = i >= each ? line[i - each] : 0, up = above[i], corner = i >= each ? above[i - each] : 0;
            line[i] += (byte)(how switch { 0 => 0, 1 => left, 2 => up, 3 => (left + up) / 2, 4 => Nearest(left, up, corner), _ => throw new InvalidDataException() });
        }

        static int Nearest(int left, int up, int corner)
        {
            var (a, b, c) = (Math.Abs(up - corner), Math.Abs(left - corner), Math.Abs(left + up - 2 * corner));
            return a <= b && a <= c ? left : b <= c ? up : corner;
        }
    }
}
