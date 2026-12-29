using System.Text;

using TheKrystalShip.Agent.Mcp;
using TheKrystalShip.Desktop.Bubble;
using TheKrystalShip.Desktop.Captures;
using TheKrystalShip.Desktop.Screen;

namespace Desktop.Tests;

/// <summary>What is captured of the screen, what the person sees of it, and what comes of it.</summary>
public class CaptureTests
{
    private static readonly Area Page = new(100, 140, 400, 160), Barn = new(320, 220, 160, 60), Hours = new(320, 150, 160, 60);

    private static (Bench Bench, WindowInfo Browser) Browsing()
    {
        var bench = new Bench();
        var window = bench.Desktop.Put("Mill Lane Market - Microsoft Edge", "msedge");
        bench.Desktop.Says[window.Id] = [new("Back", ControlKind.Button, new Area(100, 100, 20, 20)), new("Mill Lane Market", ControlKind.Page, Page)];
        bench.Desktop.Shown[window.Id] = [new(ShapeKind.Table, Hours, ""), new(ShapeKind.Picture, Barn, "The barn")];
        bench.Desktop.Patches[new Area(110, 150, 200, 100)] = 200;
        bench.Desktop.Patches[new Area(330, 230, 60, 40)] = 120;
        return (bench, window);
    }

    private static Task<ToolOutcome> Do(Bench bench, string area, string kind, int[]? box = null, int? seconds = null, string? window = null, CallMeta? call = null) =>
        bench.Hands.CaptureAsync(call ?? bench.Ask(), area, kind, box, seconds, window, default);

    private static string[] Files(Bench bench, string folder) => Directory.Exists(Path.Combine(bench.Saved, folder)) ? [.. Directory.GetFiles(Path.Combine(bench.Saved, folder)).Select(f => Path.GetFileName(f)!)] : [];

    // A box round an area on the picture of the window, which stands at 100,100 and is 400 by 200.
    private static int[] BoxOf(Area a) => [(a.Y - 100) * 5, (a.X - 100) * 1000 / 400, (a.Bottom - 100) * 5, (a.Right - 100) * 1000 / 400];

    [Fact]
    public async Task This_is_the_page_of_a_browser_and_the_person_sees_it_chosen_recorded_and_done()
    {
        var (bench, _) = Browsing();
        using var _1 = bench;

        var said = await Do(bench, "this", "video", seconds: 3);

        said.Content.Should().Contain("Recorded 3 seconds of the page 'Mill Lane Market'").And.Contain(".mp4").And.Contain("The picture is from its middle.");
        said.Pictures.Should().ContainSingle();
        bench.Seen.Log.Should().Equal("open 100,140 400x160 on 1", "red", "records", "fade", "ends", "saved");
        Files(bench, "Videos").Should().ContainSingle().Which.Should().StartWith("Mill Lane Market 2026-12-21");
        bench.Desktop.Filmed.Should().Be(TimeSpan.FromSeconds(3));
        bench.Desktop.Pictures.Should().BeInAscendingOrder().And.HaveCountGreaterThan(60);
        bench.Desktop.Log.Should().BeEmpty();
    }

    [Theory]
    [InlineData("window", "open 100,100 400x200 on 1")]
    [InlineData("monitor", "open 0,0 1000x800 on 1")]
    public async Task The_window_has_its_bars_and_the_monitor_everything(string area, string seen)
    {
        var (bench, _) = Browsing();
        using var _1 = bench;

        await Do(bench, area, "gif", seconds: 1);

        bench.Seen.Log[0].Should().Be(seen);
        Files(bench, "Videos").Should().ContainSingle().Which.Should().EndWith(".gif");
    }

    [Fact]
    public async Task A_picture_is_saved_and_never_turns_red()
    {
        var (bench, _) = Browsing();
        using var _1 = bench;

        (await Do(bench, "this", "picture")).Content.Should().Contain("Saved a picture of the page 'Mill Lane Market'");

        Files(bench, "Pictures").Should().ContainSingle().Which.Should().EndWith(".png");
        bench.Seen.Log.Should().Equal("saved", "open 100,140 400x160 on 1", "fade");
        bench.Seen.Told.Single().Seconds.Should().BeNull();
    }

    [Fact]
    public async Task With_nothing_in_front_the_topmost_window_is_meant()
    {
        var (bench, _) = Browsing();
        using var _1 = bench;
        bench.Desktop.Focus(null);

        await Do(bench, "this", "picture");

        bench.Seen.Log.Should().Contain("open 100,140 400x160 on 1");
    }

    [Fact]
    public async Task A_box_with_its_top_off_is_the_thing_that_shares_the_other_edges()
    {
        var (bench, _) = Browsing();
        using var _1 = bench;
        var call = await bench.LookedAsync();
        var box = BoxOf(Barn);
        box[0] += 180;

        (await Do(bench, "part", "picture", box, call: call)).Content.Should().Contain("'The barn'");

        bench.Seen.Log.Should().Contain("open 320,220 160x60 on 1");
    }

    [Fact]
    public async Task A_box_that_goes_through_things_is_refused_once_with_their_places()
    {
        var (bench, _) = Browsing();
        using var _1 = bench;
        var call = await bench.LookedAsync();
        var between = BoxOf(new Area(320, 180, 160, 70));

        var refused = (await Do(bench, "part", "picture", between, call: call)).Content;
        refused.Should().Contain("goes through a table at [250, 550, 550, 950] and a picture 'The barn' at [600, 550, 900, 950]");
        Files(bench, "Pictures").Should().BeEmpty();

        bench.Reads();
        (await Do(bench, "part", "picture", between, call: call)).Content.Should().Contain("Saved a picture");
    }

    [Fact]
    public async Task A_part_needs_a_box_read_on_a_picture_of_this_turn()
    {
        var (bench, _) = Browsing();
        using var _1 = bench;

        (await Do(bench, "part", "picture")).Content.Should().Contain("Nothing is saved yet").And.Contain("box_2d");
        (await Do(bench, "part", "picture", [0, 0, 500, 500], call: bench.Ask("t2"))).Content.Should().Contain("You have not seen the screen in this turn");
        Files(bench, "Pictures").Should().BeEmpty();
    }

    [Fact]
    public async Task What_shows_nothing_is_not_saved()
    {
        var (bench, window) = Browsing();
        using var _1 = bench;
        bench.Desktop.Shown[window.Id].Clear();
        var call = await bench.LookedAsync();
        (await Do(bench, "part", "picture", BoxOf(new Area(420, 160, 60, 30)), call: call)).Content.Should().Contain("That area is empty");

        bench.Desktop.Patches[Page] = 0;
        bench.Desktop.Patches.Remove(new Area(110, 150, 200, 100));
        bench.Desktop.Patches.Remove(new Area(330, 230, 60, 40));
        (await Do(bench, "this", "video", call: bench.Ask("t2"))).Content.Should().Contain("comes out black");
        Files(bench, "Videos").Should().BeEmpty();
        bench.Seen.Log.Should().NotContain("red");
    }

    [Fact]
    public async Task The_same_is_not_captured_twice_in_a_turn()
    {
        var (bench, _) = Browsing();
        using var _1 = bench;
        var call = bench.Ask();
        await Do(bench, "this", "picture", call: call);

        (await Do(bench, "this", "picture", call: call)).Content.Should().Contain("is saved. It was not done again");

        Files(bench, "Pictures").Should().ContainSingle();
    }

    [Fact]
    public async Task The_emergency_stop_keeps_nothing()
    {
        var (bench, _) = Browsing();
        using var _1 = bench;
        bench.Seen.OnRecords = bench.Stop.Pull;

        await Do(bench, "this", "video", seconds: 30);

        Files(bench, "Videos").Should().BeEmpty();
        bench.Seen.Log.Should().ContainInOrder("red", "gone").And.NotContain("saved");
    }

    [Fact]
    public async Task It_goes_with_its_window_and_ends_when_that_does()
    {
        var (bench, window) = Browsing();
        using var _1 = bench;
        var looks = 0;
        bench.Desktop.OnSight = () =>
        {
            looks++;
            if (looks == 20)
                bench.Desktop.Open[0] = window with { Bounds = window.Bounds with { X = 130 } };
            if (looks == 60)
                bench.Desktop.Open.Clear();
        };

        var said = await Do(bench, "this", "video", seconds: 20);

        said.Content.Should().Contain("ends there because the window went away");
        bench.Seen.Log.Should().Contain("follow 130,140");
        bench.Desktop.Filmed.Should().BeLessThan(TimeSpan.FromSeconds(5));
    }

    // Boxes that Gemma 4 12B gave for a windmill and a barn, and where the two stood, in thousandths of the picture (tools/trial, 2026-12-29).
    [Theory]
    [InlineData(366, 24, 556, 539, "mill")]
    [InlineData(164, 25, 559, 541, "mill")]
    [InlineData(631, 560, 728, 974, "barn")]
    [InlineData(433, 558, 728, 975, "barn")]
    [InlineData(158, 553, 412, 981, "hours")]
    [InlineData(367, 562, 519, 976, null)]
    public void A_box_is_taken_for_what_it_was_meant_for(int top, int left, int bottom, int right, string? meant)
    {
        ShapeInfo[] shapes = [new(ShapeKind.Picture, Of(164, 25, 555, 540), "mill"), new(ShapeKind.Table, Of(208, 563, 403, 976), "hours"), new(ShapeKind.Picture, Of(429, 563, 725, 976), "barn")];

        CaptureArea.Meant(Of(top, left, bottom, right), shapes)?.Name.Should().Be(meant);

        static Area Of(int t, int l, int b, int r) => new(l * 3248 / 1000, t * 1849 / 1000, (r - l) * 3248 / 1000, (b - t) * 1849 / 1000);
    }

    [Fact]
    public void A_file_is_named_for_what_is_on_it_and_never_takes_the_place_of_another()
    {
        var folder = Directory.CreateTempSubdirectory("captures-").FullName;
        var now = new DateTimeOffset(2026, 12, 29, 14, 5, 6, TimeSpan.Zero);
        try
        {
            var first = CaptureArea.PathFor(folder, "Boats: \"a/b\"  | Lake?.", now, "png");
            Path.GetFileName(first).Should().Be("Boats a b Lake 2026-12-29 14.05.06.png");
            File.WriteAllText(first, "");
            Path.GetFileName(CaptureArea.PathFor(folder, "Boats: \"a/b\"  | Lake?.", now, "png")).Should().Be("Boats a b Lake 2026-12-29 14.05.06 (2).png");
            Path.GetFileName(CaptureArea.PathFor(folder, "...", now, "gif")).Should().Be("Screen 2026-12-29 14.05.06.gif");
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void A_clip_fits_and_has_even_sides()
    {
        CaptureArea.Fitted(new Area(0, 0, 3248, 1769), 1920, 1200).Should().Be((1920, 1044));
        CaptureArea.Fitted(new Area(0, 0, 1081, 1921), 1920, 1200).Should().Be((1080, 1920));
        CaptureArea.Fitted(new Area(0, 0, 301, 203), 1920, 1200).Should().Be((300, 202));
    }

    // As a player makes the colours of the screen of them again: by BT.709 where a film is high, and else by BT.601.
    [Theory]
    [InlineData(720, 1.5748, 0.1873, 0.4681, 1.8556)]
    [InlineData(480, 1.402, 0.3441, 0.7141, 1.772)]
    public unsafe void The_colours_of_a_video_are_those_of_the_screen(int height, double redOfV, double greenOfU, double greenOfV, double blueOfU)
    {
        const int width = 4;
        foreach (var (r, g, b) in ((byte, byte, byte)[])[(255, 255, 255), (0, 0, 0), (204, 51, 51), (70, 130, 180), (255, 215, 0)])
        {
            var pixels = new byte[width * height * 4];
            for (var i = 0; i < width * height; i++)
                (pixels[i * 4], pixels[i * 4 + 1], pixels[i * 4 + 2]) = (b, g, r);
            var made = new byte[Nv12.Size(width, height)];
            fixed (byte* to = made)
                Nv12.Write(new Frame(width, height, pixels), to);

            var (y, u, v) = ((made[0] - 16) * 255.0 / 219, (made[^2] - 128) * 255.0 / 224, (made[^1] - 128) * 255.0 / 224);
            (y + redOfV * v).Should().BeApproximately(r, 4);
            (y - greenOfU * u - greenOfV * v).Should().BeApproximately(g, 4);
            (y + blueOfU * u).Should().BeApproximately(b, 4);
        }
    }

    // ---- the outline ---------------------------------------------------------------------------

    [Fact]
    public void The_line_runs_round_the_area_and_within_the_monitor_when_there_is_no_room()
    {
        var room = new Area(0, 0, 1000, 800);
        OutlineShape.Round(new Area(100, 100, 200, 100), room, 1).Should().Be(new Area(97, 97, 206, 106));
        OutlineShape.Round(room, room, 2).Should().Be(room);
    }

    [Fact]
    public void It_opens_from_the_upper_left_corner_and_its_elbows_keep_their_size()
    {
        var whole = new Area(50, 60, 800, 400);
        var steps = Enumerable.Range(0, 11).Select(i => OutlineShape.Opening(whole, i / 10.0, 1)).ToList();

        steps.Should().OnlyContain(a => a.X == 50 && a.Y == 60);
        steps.Select(a => a.Width).Should().BeInAscendingOrder();
        steps[^1].Should().Be(whole);
        foreach (var step in steps)
        {
            OutlineShape.Along(step.Width, 1)[0].Should().Be((0, 16));
            OutlineShape.Along(step.Width, 1)[^1].Should().Be((step.Width - 16, step.Width));
        }
    }

    [Fact]
    public void The_dashes_of_a_side_are_alike_from_both_ends()
    {
        var parts = OutlineShape.Along(500, 1);
        parts.Should().BeInAscendingOrder(p => p.From);
        parts.Select(p => (500 - p.To, 500 - p.From)).Reverse().Zip(parts).Should().OnlyContain(p => Math.Abs(p.First.Item1 - p.Second.From) <= 1 && Math.Abs(p.First.Item2 - p.Second.To) <= 1);
    }

    [Fact]
    public void The_red_dot_stands_at_the_upper_right_of_the_bubble_only_while_it_records()
    {
        const int size = 164;
        var pixels = new byte[size * size * 4];
        var at = ((int)(82 - 28) * size + (int)(82 + 25)) * 4;
        var state = new SpeakingPresence().State;

        new BubblePainter().Paint(state, size, (0, 0, 255), pixels, recording: new RecordingDot(1, 1));
        pixels.AsSpan(at, 4).ToArray().Should().Equal(0x44, 0x44, 0xEF, 0xFF);
        new BubblePainter().Paint(state, size, (0, 0, 255), pixels);
        pixels[at + 2].Should().Be(0);
    }

    // ---- the link ------------------------------------------------------------------------------

    [Fact]
    public async Task The_app_hears_each_line_and_that_the_agent_went_away_in_the_middle()
    {
        var name = "tks-captures-" + Guid.NewGuid().ToString("N");
        var heard = System.Threading.Channels.Channel.CreateUnbounded<CaptureTold>();
        using var patience = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        using var ear = new CaptureEar(() => (7, 8, 9), told => heard.Writer.TryWrite(told), name);

        ICaptureTalk talk;
        do
            talk = await CaptureTalk.OpenAsync(patience.Token, name);
        while (talk.Accent is null);
        talk.Accent.Should().Be(((byte)7, (byte)8, (byte)9));
        talk.Tell(new CaptureTold(CaptureTold.Saved, "/a.mp4", 3, 12, [1, 2]));
        talk.Tell(new CaptureTold(CaptureTold.Records));
        talk.Dispose();

        (await heard.Reader.ReadAsync(patience.Token)).Should().BeEquivalentTo(new CaptureTold(CaptureTold.Saved, "/a.mp4", 3, 12, [1, 2]));
        (await heard.Reader.ReadAsync(patience.Token)).Kind.Should().Be(CaptureTold.Records);
        (await heard.Reader.ReadAsync(patience.Token)).Kind.Should().Be(CaptureTold.Ends);
    }

    [Fact]
    public async Task Without_an_app_nobody_is_told()
    {
        using var talk = await CaptureTalk.OpenAsync(default, "tks-captures-none-" + Guid.NewGuid().ToString("N"));
        talk.Accent.Should().BeNull();
        talk.Tell(new CaptureTold(CaptureTold.Records));
    }

    // ---- the GIF -------------------------------------------------------------------------------

    [Fact]
    public void A_gif_shows_each_picture_as_it_was_for_as_long_as_it_was()
    {
        const int width = 60, height = 40;
        var random = new Random(5);
        var pictures = new List<byte[]>();
        for (var i = 0; i < 4; i++)
        {
            // The first is noise of many codes, and each after it has a square of another colour.
            var pixels = i == 0 ? new byte[width * height * 4] : [.. pictures[^1]];
            for (var p = 0; p < width * height; p++)
                if (i == 0)
                    pixels.AsSpan(p * 4, 3).Fill((byte)(random.Next(8) * 32));
                else if (p % width is > 10 and < 30 && p / width is > 5 and < 25)
                    (pixels[p * 4], pixels[p * 4 + 1], pixels[p * 4 + 2]) = ((byte)(i * 64), 128, 16);
            pictures.Add(pixels);
        }

        using var file = new MemoryStream();
        var gif = new GifFile(file, width, height);
        for (var i = 0; i < pictures.Count; i++)
            gif.Add(new Frame(width, height, pictures[i]), TimeSpan.FromMilliseconds(i * 100));
        gif.Add(new Frame(width, height, pictures[^1]), TimeSpan.FromMilliseconds(450));
        gif.Finish(TimeSpan.FromMilliseconds(1000));

        var shown = Gif.Read(file.ToArray(), width, height);
        shown.Select(s => s.Hundredths).Should().Equal(10, 10, 10, 70);
        for (var i = 0; i < pictures.Count; i++)
            for (var p = 0; p < width * height; p++)
                for (var c = 0; c < 3; c++)
                    Math.Abs(shown[i].Pixels[p * 3 + c] - pictures[i][p * 4 + 2 - c]).Should().BeLessThanOrEqualTo(8);
    }

    [Fact]
    public void A_gif_of_many_colours_reads_back_whole()
    {
        const int width = 320, height = 200;
        var random = new Random(9);
        var pixels = new byte[width * height * 4];
        random.NextBytes(pixels);
        using var file = new MemoryStream();
        var gif = new GifFile(file, width, height);
        gif.Add(new Frame(width, height, pixels), TimeSpan.Zero);
        gif.Finish(TimeSpan.FromSeconds(1));

        Gif.Read(file.ToArray(), width, height).Should().ContainSingle();
    }

    /// <summary>Reads a GIF by its specification, and fails where it is broken.</summary>
    private static class Gif
    {
        public static List<(int Hundredths, byte[] Pixels)> Read(byte[] file, int width, int height)
        {
            Encoding.ASCII.GetString(file, 0, 6).Should().Be("GIF89a");
            var (at, canvas, result, wait, clear) = (13, new byte[width * height * 3], new List<(int, byte[])>(), 0, -1);
            int Two() { at += 2; return file[at - 2] | file[at - 1] << 8; }
            byte[] Blocks()
            {
                var data = new List<byte>();
                for (int size; (size = file[at++]) > 0; at += size)
                    data.AddRange(file.AsSpan(at, size));
                return [.. data];
            }

            while (file[at] != 0x3B)
            {
                if (file[at++] == 0x21)
                {
                    if (file[at++] == 0xF9)
                    {
                        at += 2;
                        wait = Two();
                        clear = file[at];
                        at += 2;
                    }
                    else
                        Blocks();
                    continue;
                }

                var (x, y, w, h) = (Two(), Two(), Two(), Two());
                (file[at++] & 0x87).Should().Be(0x87);
                var colours = file.AsSpan(at, 768).ToArray();
                at += 768;
                file[at++].Should().Be(8);
                var indices = Unpack(Blocks());
                indices.Should().HaveCount(w * h);
                for (var i = 0; i < indices.Count; i++)
                    if (indices[i] != clear)
                        colours.AsSpan(indices[i] * 3, 3).CopyTo(canvas.AsSpan(((y + i / w) * width + x + i % w) * 3));
                result.Add((wait, [.. canvas]));
            }

            at.Should().Be(file.Length - 1);
            return result;
        }

        private static List<byte> Unpack(byte[] data)
        {
            var (table, output, bits, position) = (new List<byte[]>(), new List<byte>(), 9, 0);
            byte[]? before = null;
            while (true)
            {
                var code = 0;
                for (var i = 0; i < bits; i++, position++)
                    code |= (data[position / 8] >> position % 8 & 1) << i;
                if (code == 257)
                    return output;
                if (code == 256)
                {
                    table = [.. Enumerable.Range(0, 258).Select(i => new[] { (byte)i })];
                    (bits, before) = (9, null);
                    continue;
                }

                var now = code < table.Count ? table[code] : [.. before!, before![0]];
                output.AddRange(now);
                if (before is not null && table.Count < 4096)
                    table.Add([.. before, now[0]]);
                if (table.Count == 1 << bits && bits < 12)
                    bits++;
                before = now;
            }
        }
    }
}
