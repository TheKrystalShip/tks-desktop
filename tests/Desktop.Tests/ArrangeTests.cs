using TheKrystalShip.Desktop;
using TheKrystalShip.Desktop.Screen;

namespace Desktop.Tests;

/// <summary>Windows minimized, maximized, placed and moved between monitors, whatever those are.</summary>
public sealed class ArrangeTests
{
    // The main monitor with a taskbar of 40, and one to its left.
    private static Bench Two(Func<Platform, Platform>? without = null)
    {
        var bench = new Bench(without: without);
        bench.Desktop.Screens[0] = bench.Desktop.Screens[0] with { Room = new Area(0, 0, 1000, 760) };
        bench.Desktop.Put("News", "msedge", new Area(50, 50, 500, 500));
        bench.Desktop.Put("letter", "notepad", new Area(100, 100, 400, 200));
        return bench;
    }

    private static async Task<string> Arrange(Bench bench, string? place = null, string? monitor = null, string? window = null) =>
        (await bench.Hands.ArrangeAsync(await bench.LookedAsync(), place, monitor, window, default)).Content;

    private static WindowInfo Of(Bench bench, string title) => bench.Desktop.Open.First(w => w.Title == title);

    [Theory]
    [InlineData("Alt+F4", true)]
    [InlineData("alt+f4", true)]
    [InlineData("Alt+Shift+F4", true)]
    [InlineData("Alt+F4", false)]
    public async Task The_chord_that_closes_is_never_pressed_and_the_answer_says_what_to_call(string keys, bool arranges)
    {
        using var bench = Two(all => arranges ? all : all with { Arranger = null });

        var said = (await bench.Hands.PressAsync(await bench.LookedAsync(), keys, null, default)).Content;

        said.Should().Contain("not pressed").And.Contain("close_window");
        said.Contains("arrange_window").Should().Be(arranges);
        bench.Desktop.Log.Should().BeEmpty();
    }

    [Fact]
    public async Task The_window_in_front_is_minimized_and_said_to_be_open()
    {
        using var bench = Two();

        (await Arrange(bench, "minimized")).Should().StartWith("'letter' (notepad) is minimized now, and still open. The picture shows the window that was behind it, 'News'");

        bench.Desktop.Log.Should().Equal("minimized letter");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_next_window_is_brought_to_the_front_where_nothing_took_it(bool closes)
    {
        using var bench = Two();
        bench.Desktop.LeavesEmpty = true;
        var call = await bench.LookedAsync();

        var said = (await (closes ? bench.Hands.CloseAsync(call, null, default) : bench.Hands.ArrangeAsync(call, "minimized", null, null, default))).Content;

        said.Should().Contain("The picture shows the window that was behind it, 'News'");
    }

    [Fact]
    public async Task One_behind_is_minimized_without_coming_to_the_front()
    {
        using var bench = Two();

        (await Arrange(bench, "Minimize", window: "News")).Should().Be("'News' (msedge) is minimized now, and still open. The window in front did not change.");

        bench.Desktop.Log.Should().Equal("minimized news");
        bench.Desktop.Focused()!.Title.Should().Be("letter");
    }

    [Fact]
    public async Task A_dialog_that_goes_with_its_window_is_not_said_to_be_closed()
    {
        using var bench = Two();
        bench.Desktop.Open[0] = bench.Desktop.Open[0] with { KeepsSize = true };
        bench.Desktop.Focus(bench.Desktop.Open[0]);

        (await Arrange(bench, "minimized")).Should().Contain("still open").And.NotContain("was closed");
    }

    [Theory]
    [InlineData("left", 0, 0, 500, 760, "the left half")]
    [InlineData("right half", 500, 0, 500, 760, "the right half")]
    [InlineData("top", 0, 0, 1000, 380, "the top half")]
    [InlineData("Bottom", 0, 380, 1000, 380, "the bottom half")]
    [InlineData("top-left", 0, 0, 500, 380, "the top left quarter")]
    [InlineData("bottom right", 500, 380, 500, 380, "the bottom right quarter")]
    [InlineData("center", 300, 280, 400, 200, "the middle")]
    public async Task A_place_is_a_part_of_the_monitor_without_its_taskbar(string place, int x, int y, int width, int height, string called)
    {
        using var bench = Two();

        (await Arrange(bench, place)).Should().StartWith($"'letter' (notepad) is in {called} of monitor 1 now.");

        Of(bench, "letter").Bounds.Should().Be(new Area(x, y, width, height));
    }

    [Theory]
    [InlineData("left")]
    [InlineData("other")]
    [InlineData("2")]
    [InlineData("the left screen")]
    public async Task On_another_monitor_it_stands_in_the_middle_at_its_own_size(string monitor)
    {
        using var bench = Two();

        (await Arrange(bench, monitor: monitor)).Should().StartWith("'letter' (notepad) is in the middle of monitor 2 now.");

        Of(bench, "letter").Bounds.Should().Be(new Area(-700, 300, 400, 200));
    }

    [Fact]
    public async Task One_that_takes_another_size_there_is_put_in_the_middle_by_that_size()
    {
        using var bench = Two();
        // The first time on the other monitor its program draws itself at half the size, as the scale there asks.
        var first = true;
        bench.Desktop.Takes = area => first && !(first = false) ? area with { Width = area.Width / 2, Height = area.Height / 2 } : area;

        await Arrange(bench, monitor: "other");

        Of(bench, "letter").Bounds.Should().Be(new Area(-600, 350, 200, 100));
    }

    [Fact]
    public async Task One_larger_than_the_monitor_it_comes_to_is_made_to_fit()
    {
        using var bench = Two();
        bench.Desktop.Screens[1] = new MonitorInfo(2, new Area(-300, 0, 300, 200), false, 1);

        await Arrange(bench, monitor: "other", window: "News");

        Of(bench, "News").Bounds.Should().Be(new Area(-300, 0, 300, 200));
    }

    [Fact]
    public async Task One_that_fills_its_monitor_fills_the_next_and_comes_back_from_it()
    {
        using var bench = Two();

        (await Arrange(bench, "maximized")).Should().StartWith("'letter' (notepad) is maximized on monitor 1 now.");
        (await Arrange(bench, monitor: "other")).Should().StartWith("'letter' (notepad) is maximized on monitor 2 now.");
        Of(bench, "letter").Bounds.Should().Be(new Area(-1000, 0, 1000, 800));
        (await Arrange(bench, "restored")).Should().StartWith("'letter' (notepad) is at its own size again.");

        Of(bench, "letter").Maximized.Should().BeFalse();
    }

    [Fact]
    public async Task A_maximized_window_is_brought_down_before_it_goes_to_a_half()
    {
        using var bench = Two();
        await Arrange(bench, "maximized");

        await Arrange(bench, "left");

        Of(bench, "letter").Should().Match<WindowInfo>(w => !w.Maximized && w.Bounds == new Area(0, 0, 500, 760));
    }

    [Fact]
    public async Task One_with_a_least_size_stays_on_the_monitor_and_the_answer_says_that_it_covers_more()
    {
        using var bench = Two();
        bench.Desktop.Takes = area => area with { Width = Math.Max(area.Width, 700) };

        (await Arrange(bench, "right")).Should().Contain("It does not go that small, so it covers more.");

        Of(bench, "letter").Bounds.Should().Be(new Area(300, 0, 700, 760));
    }

    [Fact]
    public async Task One_whose_size_cannot_change_keeps_it()
    {
        using var bench = Two();
        bench.Desktop.Open[0] = bench.Desktop.Open[0] with { KeepsSize = true };
        bench.Desktop.Focus(bench.Desktop.Open[0]);

        (await Arrange(bench, "maximized")).Should().Contain("cannot be maximized");
        await Arrange(bench, "left");

        Of(bench, "letter").Bounds.Should().Be(new Area(50, 280, 400, 200));
    }

    [Theory]
    [InlineData("sideways", null, "There is no place 'sideways'")]
    [InlineData(null, null, "say in place where it goes")]
    [InlineData(null, "right", "There is no monitor 'right' from where 'letter' (notepad) is, which is monitor 1")]
    [InlineData("left", "7", "There are 2 monitors, from left to right: 2, 1 (the main one).")]
    public async Task What_is_no_place_moves_nothing_and_says_what_there_is(string? place, string? monitor, string says)
    {
        using var bench = Two();

        (await Arrange(bench, place, monitor)).Should().Contain(says);

        bench.Desktop.Log.Should().BeEmpty();
    }

    [Fact]
    public async Task A_window_that_is_off_limits_is_neither_moved_nor_closed()
    {
        using var bench = Two();
        bench.Desktop.Put("Admin", "regedit", elevated: true);

        foreach (var place in (string[])["minimized", "left"])
            await Arrange(bench, place);
        await bench.Hands.CloseAsync(bench.Ask(), null, default);

        bench.Desktop.Log.Should().BeEmpty();
    }

    [Fact]
    public async Task After_the_stop_nothing_is_moved()
    {
        using var bench = Two();
        var call = await bench.LookedAsync();
        bench.Stop.Pull();

        await bench.Hands.ArrangeAsync(call, "left", null, null, default);

        bench.Desktop.Log.Should().NotContain(l => l.StartsWith("put", StringComparison.Ordinal));
    }

    // Three in a row, one above the middle one, numbered as Windows might.
    private static readonly MonitorInfo[] Four =
    [
        new(1, new Area(0, 0, 3840, 2160), true, 1.5), new(2, new Area(-1920, 300, 1920, 1080), false, 1),
        new(3, new Area(3840, -200, 2560, 1440), false, 1), new(4, new Area(900, -1080, 1920, 1080), false, 1),
    ];

    [Theory]
    [InlineData(1, "left", 2)]
    [InlineData(1, "right", 3)]
    [InlineData(1, "above", 4)]
    [InlineData(1, "below", null)]
    [InlineData(2, "right", 1)]
    [InlineData(2, "left", null)]
    [InlineData(3, "left", 1)]
    [InlineData(4, "below", 1)]
    [InlineData(3, "main", 1)]
    [InlineData(3, "monitor 4", 4)]
    [InlineData(1, "other", null)]
    public void The_next_monitor_a_way_is_the_nearest_that_lies_there(int from, string name, int? to) =>
        Places.Screen(name, Four[from - 1], Four)?.Number.Should().Be(to);

    [Fact]
    public void With_more_than_one_monitor_the_model_is_told_where_each_window_is()
    {
        using var bench = Two();
        bench.Desktop.Open[1] = bench.Desktop.Open[1] with { Bounds = new Area(-900, 0, 500, 500) };

        var beside = bench.Hands.Beside();

        beside.Should().Contain("In front: 'letter' (notepad), on monitor 1.").And.Contain("'News' (msedge), on monitor 2").And.Contain("There are 2 monitors, from left to right: 2, 1 (the main one).");
        bench.Desktop.Screens.RemoveAt(1);
        bench.Hands.Beside().Should().NotContain("monitor");
    }
}
