using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Captures;

/// <summary>
/// An animated GIF that plays for ever. Each picture holds only the part that changed, with colours of its own: of a page most stands still, and 255 colours
/// for all of it would be few.
/// </summary>
internal sealed class GifFile : IClipWriter
{
    private const byte Clear = 255;

    private readonly Stream _output;
    private readonly int _width, _height;
    private readonly byte[] _shown;
    private readonly byte[] _indices;
    private readonly Palette _palette = new();
    private readonly Lzw _lzw = new();
    // The picture that waits for the next one, which says how long it shows.
    private (Area Part, byte[] Colours, byte[] Data)? _waiting;
    private int _since;

    public GifFile(Stream output, int width, int height)
    {
        (_output, _width, _height) = (output, width, height);
        (_shown, _indices) = (new byte[width * height * 4], new byte[width * height]);
        output.Write("GIF89a"u8);
        Number(width);
        Number(height);
        // No colours for all of it, eight bits each, and square pixels.
        output.Write([0x70, 0, 0]);
        output.Write([0x21, 0xFF, 11, .. "NETSCAPE2.0"u8, 3, 1, 0, 0, 0]);
    }

    public void Add(Frame frame, TimeSpan at)
    {
        var first = _waiting is null;
        var part = first ? new Area(0, 0, _width, _height) : Changed(frame.Pixels);
        if (part.IsEmpty)
            return;
        var now = Hundredths(at);
        // Browsers show what is quicker than this slowly.
        const int least = 2;
        if (!first && now - _since < least)
            return;
        Write(now);
        _since = now;

        _palette.Begin();
        for (var y = part.Y; y < part.Bottom; y++)
            for (var x = part.X; x < part.Right; x++)
                if (first || !Same(frame.Pixels, x, y))
                    _palette.Count(frame.Pixels, (y * _width + x) * 4);
        _palette.Choose(Clear);
        var count = 0;
        for (var y = part.Y; y < part.Bottom; y++)
            for (var x = part.X; x < part.Right; x++)
                _indices[count++] = first || !Same(frame.Pixels, x, y) ? _palette.Of(frame.Pixels, (y * _width + x) * 4) : Clear;
        _waiting = (part, _palette.Colours(), _lzw.Pack(_indices.AsSpan(0, count)));
        frame.Pixels.CopyTo(_shown, 0);
    }

    public void Finish(TimeSpan length)
    {
        Write(Math.Max(_since + 2, Hundredths(length)));
        _output.WriteByte(0x3B);
        _output.Flush();
    }

    public void Dispose() => _output.Dispose();

    private static int Hundredths(TimeSpan at) => (int)Math.Round(at.TotalMilliseconds / 10);

    private bool Same(byte[] pixels, int x, int y)
    {
        var at = (y * _width + x) * 4;
        return pixels[at] == _shown[at] && pixels[at + 1] == _shown[at + 1] && pixels[at + 2] == _shown[at + 2];
    }

    private Area Changed(byte[] pixels)
    {
        int left = _width, right = -1, top = -1, bottom = -1;
        for (var y = 0; y < _height; y++)
        {
            var row = y * _width * 4;
            if (pixels.AsSpan(row, _width * 4).SequenceEqual(_shown.AsSpan(row, _width * 4)))
                continue;
            for (var x = 0; x < _width; x++)
            {
                if (Same(pixels, x, y))
                    continue;
                (left, right) = (Math.Min(left, x), Math.Max(right, x));
                top = top < 0 ? y : top;
                bottom = y;
            }
        }

        return bottom < 0 ? default : new Area(left, top, right - left + 1, bottom - top + 1);
    }

    private void Write(int until)
    {
        if (_waiting is not var (part, colours, data))
            return;
        // What is not drawn anew stays, and the last colour is none.
        _output.Write([0x21, 0xF9, 4, 0x05]);
        Number(until - _since);
        _output.Write([Clear, 0, 0x2C]);
        Number(part.X);
        Number(part.Y);
        Number(part.Width);
        Number(part.Height);
        _output.WriteByte(0x87);
        _output.Write(colours);
        _output.WriteByte(8);
        for (var at = 0; at < data.Length; at += 255)
        {
            var some = Math.Min(255, data.Length - at);
            _output.WriteByte((byte)some);
            _output.Write(data, at, some);
        }

        _output.WriteByte(0);
    }

    private void Number(int value) => _output.Write([(byte)value, (byte)(value >> 8)]);

    /// <summary>The colours of a picture brought down to a few: those much used, and those far from any other, keep one of their own.</summary>
    private sealed class Palette
    {
        private const int Bins = 1 << 15;
        private readonly int[] _count = new int[Bins];
        private readonly long[] _blue = new long[Bins], _green = new long[Bins], _red = new long[Bins];
        private readonly byte[] _index = new byte[Bins];
        private readonly byte[] _colours = new byte[256 * 3];
        private int[] _used = [];

        public void Begin()
        {
            foreach (var bin in _used)
                (_count[bin], _blue[bin], _green[bin], _red[bin]) = (0, 0, 0, 0);
            Array.Clear(_colours);
        }

        private static int Bin(byte[] pixels, int at) => pixels[at] >> 3 | pixels[at + 1] >> 3 << 5 | pixels[at + 2] >> 3 << 10;

        public void Count(byte[] pixels, int at)
        {
            var bin = Bin(pixels, at);
            _count[bin]++;
            _blue[bin] += pixels[at];
            _green[bin] += pixels[at + 1];
            _red[bin] += pixels[at + 2];
        }

        public void Choose(int most)
        {
            _used = [.. Enumerable.Range(0, Bins).Where(b => _count[b] > 0)];
            var boxes = new List<(int From, int To, int Axis, double Worth)> { Box(0, _used.Length) };
            while (boxes.Count < most)
            {
                var widest = 0;
                for (var i = 1; i < boxes.Count; i++)
                    if (boxes[i].Worth > boxes[widest].Worth)
                        widest = i;
                var (from, to, axis, worth) = boxes[widest];
                if (worth <= 0)
                    break;
                Array.Sort(_used, from, to - from, Comparer<int>.Create((a, b) => (a >> axis & 31).CompareTo(b >> axis & 31)));
                long all = 0, half = 0;
                for (var i = from; i < to; i++)
                    all += _count[_used[i]];
                var cut = from + 1;
                for (var i = from; i < to - 1; i++)
                {
                    half += _count[_used[i]];
                    cut = i + 1;
                    if (half * 2 >= all)
                        break;
                }

                boxes[widest] = Box(from, cut);
                boxes.Add(Box(cut, to));
            }

            for (var i = 0; i < boxes.Count; i++)
            {
                long count = 0, blue = 0, green = 0, red = 0;
                for (var at = boxes[i].From; at < boxes[i].To; at++)
                {
                    var bin = _used[at];
                    _index[bin] = (byte)i;
                    (count, blue, green, red) = (count + _count[bin], blue + _blue[bin], green + _green[bin], red + _red[bin]);
                }

                if (count > 0)
                    (_colours[i * 3], _colours[i * 3 + 1], _colours[i * 3 + 2]) = ((byte)(red / count), (byte)(green / count), (byte)(blue / count));
            }
        }

        private (int From, int To, int Axis, double Worth) Box(int from, int to)
        {
            if (to - from < 2)
                return (from, to, 0, 0);
            long count = 0;
            Span<int> least = [31, 31, 31], most = [0, 0, 0];
            for (var i = from; i < to; i++)
            {
                count += _count[_used[i]];
                for (var c = 0; c < 3; c++)
                {
                    var value = _used[i] >> c * 5 & 31;
                    (least[c], most[c]) = (Math.Min(least[c], value), Math.Max(most[c], value));
                }
            }

            var axis = 0;
            for (var c = 1; c < 3; c++)
                if (most[c] - least[c] > most[axis] - least[axis])
                    axis = c;
            return (from, to, axis * 5, Math.Sqrt(count) * (most[axis] - least[axis]));
        }

        public byte Of(byte[] pixels, int at) => _index[Bin(pixels, at)];

        public byte[] Colours() => [.. _colours];
    }

    /// <summary>GIF's own packing, of eight bits a pixel.</summary>
    private sealed class Lzw
    {
        private const int Reset = 256, End = 257, Most = 4096;
        // Each pair of a code and the next pixel, with the round it was written in: a new round needs no clearing.
        private readonly int[] _next = new int[Most * 256];
        private int _round;

        public byte[] Pack(ReadOnlySpan<byte> indices)
        {
            using var output = new MemoryStream();
            int bits = 9, codes = End + 1, held = 0, holds = 0;
            void Put(int code)
            {
                held |= code << holds;
                for (holds += bits; holds >= 8; holds -= 8, held >>= 8)
                    output.WriteByte((byte)held);
            }

            void Anew()
            {
                (bits, codes) = (9, End + 1);
                if (++_round >= 1 << 19)
                {
                    Array.Clear(_next);
                    _round = 1;
                }
            }

            Put(Reset);
            Anew();
            var code = (int)indices[0];
            foreach (var index in indices[1..])
            {
                ref var next = ref _next[code * 256 + index];
                if (next >> 12 == _round)
                {
                    code = next & 0xFFF;
                    continue;
                }

                Put(code);
                if (codes < Most)
                {
                    next = _round << 12 | codes;
                    if (codes++ == 1 << bits)
                        bits++;
                }
                else
                {
                    Put(Reset);
                    Anew();
                }

                code = index;
            }

            Put(code);
            // Whoever unpacks it adds a code for that last one too.
            if (codes == 1 << bits && codes < Most)
                bits++;
            Put(End);
            if (holds > 0)
                output.WriteByte((byte)held);
            return output.ToArray();
        }
    }
}
