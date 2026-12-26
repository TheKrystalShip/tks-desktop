using System.IO.Compression;

using TheKrystalShip.Desktop.Screen;

namespace Desktop.Tests;

public class FrameTests
{
    private static Frame Of(int width, int height, Func<int, int, byte> shade)
    {
        var pixels = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
                pixels.AsSpan((y * width + x) * 4, 3).Fill(shade(x, y));
        return new Frame(width, height, pixels);
    }

    [Fact]
    public void A_blinking_caret_is_no_change_and_a_new_line_of_text_is()
    {
        var before = Of(400, 300, (_, _) => 255);
        var caret = Of(400, 300, (x, y) => x == 40 && y is >= 40 and < 60 ? (byte)0 : (byte)255);
        var text = Of(400, 300, (x, y) => y is >= 40 and < 52 && x is > 40 and < 200 && x % 3 == 0 ? (byte)0 : (byte)255);

        caret.DiffersFrom(before).Should().BeFalse();
        text.DiffersFrom(before).Should().BeTrue();
        before.DiffersFrom(Of(400, 299, (_, _) => 255)).Should().BeTrue();
    }

    [Fact]
    public void What_was_covered_in_either_frame_is_no_change()
    {
        var before = Of(400, 300, (_, _) => 255);
        var with = Of(400, 300, (x, y) => x >= 300 && y >= 200 ? (byte)0 : (byte)255);

        with.DiffersFrom(before).Should().BeTrue();
        new Frame(400, 300, with.Pixels) { Covered = new Area(300, 200, 100, 100) }.DiffersFrom(before).Should().BeFalse();
        before.DiffersFrom(new Frame(400, 300, with.Pixels) { Covered = new Area(300, 200, 100, 100) }).Should().BeFalse();
    }

    [Fact]
    public void Made_smaller_each_pixel_is_the_mean_of_those_it_stands_for()
    {
        var small = Of(400, 200, (x, _) => x % 2 == 0 ? (byte)0 : (byte)200).FitIn(200, 200);

        (small.Width, small.Height).Should().Be((200, 100));
        small.Pixels.Where((_, i) => i % 4 != 3).Should().OnlyContain(v => v == 100);
        small.FitIn(4000, 4000).Should().BeSameAs(small);
    }

    [Fact]
    public void The_file_is_a_png_that_holds_every_pixel()
    {
        var frame = Of(5, 4, (x, y) => (byte)(x * 40 + y * 7));
        frame.Pixels[0] = 1; // blue
        frame.Pixels[2] = 3; // red

        var png = frame.Png();

        png[..8].Should().Equal(0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A);
        var length = (png[33] << 24) | (png[34] << 16) | (png[35] << 8) | png[36];
        using var data = new ZLibStream(new MemoryStream(png, 41, length), CompressionMode.Decompress);
        var above = new byte[15];
        for (var y = 0; y < 4; y++)
        {
            var line = new byte[16];
            data.ReadExactly(line);
            line[0].Should().Be(2);
            for (var i = 0; i < 15; i++) above[i] += line[i + 1];
            for (var x = 0; x < 5; x++)
                (above[x * 3], above[x * 3 + 1], above[x * 3 + 2]).Should().Be(
                    (frame.Pixels[(y * 5 + x) * 4 + 2], frame.Pixels[(y * 5 + x) * 4 + 1], frame.Pixels[(y * 5 + x) * 4]));
        }
    }

    [Fact]
    public void A_picture_of_a_busy_screen_is_made_smaller_until_the_harness_takes_it()
    {
        // Noise is what a PNG cannot make small.
        var pixels = new byte[800 * 600 * 4];
        new Random(1).NextBytes(pixels);
        var busy = new Frame(800, 600, pixels);
        busy.Png().Length.Should().BeGreaterThan(1_000_000);

        var picture = busy.PngWithin(1_000_000);

        picture.Length.Should().BeInRange(300_000, 1_000_000);
        busy.PngWithin(2_000_000).Should().Equal(busy.Png(), "one that fits is left as it is");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void How_far_a_text_slid_is_told_beside_a_scroll_bar_and_a_list_that_stayed(bool down)
    {
        const int width = 800, height = 600, by = 125;
        Frame At(int top)
        {
            var pixels = new byte[width * height * 4];
            void Row(int y, int from, int to, int shade) => pixels.AsSpan((y * width + from) * 4, (to - from) * 4).Fill((byte)shade);
            for (var y = 0; y < height; y++)
            {
                Row(y, 0, width, 250);
                if ((y + top) % 41 < 14) Row(y, 210, 230 + (y + top) / 41 * 37 % 60, 20 + (y + top) % 41 * 5); // the text, at the left of its part
                if (y % 30 < 12) Row(y, 10, 60 + y / 30 * 7 % 40, 40); // a list that stays
                if (y > top / 10 && y < top / 10 + 70) Row(y, width - 12, width, 120); // the bar
            }

            return new Frame(width, height, pixels);
        }

        At(down ? 500 + by : 500 - by).SlidSince(At(500), down).By.Should().Be(by);
    }
}
