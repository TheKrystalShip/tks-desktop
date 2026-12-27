using TheKrystalShip.Desktop.Screen;

namespace Desktop.Tests;

/// <summary>One call scrolls one page: nothing is passed over unseen, whatever the window's size and however far a notch of the wheel goes.</summary>
public sealed class ScrollTests
{
    private static readonly Area Whole = new(0, 0, 900, 700);

    private static Bench With(params Scroller[] scrollers)
    {
        var bench = new Bench();
        bench.Desktop.Put("News", "msedge", Whole);
        bench.Desktop.Scrollers.AddRange(scrollers);
        return bench;
    }

    private static async Task<string> Scroll(Bench bench, string direction = "down")
    {
        bench.Reads();
        return (await bench.Hands.ScrollAsync(bench.Ask(), direction, null, default)).Content;
    }

    [Theory]
    [InlineData(700, 10, true)]
    [InlineData(700, 100, true)]
    [InlineData(700, 250, true)]
    [InlineData(200, 48, true)]
    [InlineData(700, 24, false)]
    [InlineData(700, 100, false)]
    [InlineData(700, 250, false)]
    [InlineData(500, 48, false)]
    public async Task It_goes_most_of_a_page_and_never_past_one(int height, int notch, bool told)
    {
        var page = new Scroller("News", Whole with { Height = height }, 9000, notch) { Told = told };
        using var bench = With(page);

        (await Scroll(bench)).Should().StartWith("Scrolled down one page.");
        page.Top.Should().BeInRange((int)(height * 0.55), height);

        var there = page.Top;
        await Scroll(bench);
        (page.Top - there).Should().BeInRange((int)(height * 0.55), height);

        await Scroll(bench, "up");
        page.Top.Should().BeInRange(there - height / 3, there + height / 3);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_page_is_read_to_its_end_which_is_said(bool told)
    {
        var page = new Scroller("News", Whole, 2000, 100) { Told = told };
        using var bench = With(page);
        var said = "";
        for (var i = 0; i < 5 && !said.Contains("nothing further down") && !said.Contains("Nothing scrolls further"); i++)
            said = await Scroll(bench);

        page.Top.Should().Be(2000 - 700);
        said.Should().Contain(told ? "This is its end: there is nothing further down." : "Nothing scrolls further down");
        if (told)
            (await Scroll(bench, "up")).Should().StartWith("Scrolled up one page.");
    }

    [Fact]
    public async Task It_says_how_much_is_left_until_nothing_is()
    {
        using var bench = With(new Scroller("News", Whole, 3000, 100)); // five notches a page: 2300 to go

        (await Scroll(bench)).Should().Contain("This is not the end: about 4 more pages below.");
        await Scroll(bench);
        await Scroll(bench);
        (await Scroll(bench)).Should().Contain("about 1 more page below.");
        (await Scroll(bench)).Should().StartWith("Scrolled down to the end.");
        (await Scroll(bench, "up")).Should().Contain("This is not the top: about 4 more pages above.");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_list_at_the_side_scrolls_when_nothing_else_does(bool told)
    {
        var list = new Scroller("Messages", new Area(0, 0, 270, 700), 5000, 100) { Told = told };
        using var bench = With(list);

        (await Scroll(bench)).Should().StartWith("Scrolled down one page.");

        list.Top.Should().BeInRange(385, 700);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_largest_part_is_meant_and_no_other_when_it_is_at_its_end(bool told)
    {
        var (list, letter) = (new Scroller("Folders", new Area(0, 0, 200, 700), 5000, 100) { Told = told }, new Scroller("Letter", new Area(200, 0, 700, 700), 1300, 100) { Told = told });
        using var bench = With(list, letter);
        for (var i = 0; i < 4; i++)
            await Scroll(bench);

        (letter.Top, list.Top).Should().Be((600, 0));
    }

    [Fact]
    public async Task A_box_in_the_middle_of_a_page_does_not_take_the_wheel_from_it()
    {
        var (page, box) = (new Scroller("Page", Whole, 5000, 100), new Scroller("Terms", new Area(100, 250, 700, 250), 3000, 100));
        using var bench = With(page, box);

        await Scroll(bench);

        (page.Top > 0, box.Top).Should().Be((true, 0));
    }

    [Theory]
    [InlineData("down", 400)]
    [InlineData("up", 2100)]
    public async Task A_box_that_slides_under_the_pointer_does_not_take_the_rest_of_the_page(string way, int top)
    {
        // The pointer stands in the middle, at 350, and the box a notch away from it.
        var page = new Scroller("Page", Whole, 5000, 100) { Top = way == "down" ? 0 : 2000 };
        var box = new Scroller("Terms", new Area(20, top, 860, 200), 3000, 100) { In = page, Top = 1000 };
        using var bench = With(page, box);
        var before = page.Top;

        await Scroll(bench, way);

        (Math.Abs(page.Top - before), box.Top).Should().Be((500, 1000));
    }

    [Fact]
    public async Task What_stands_in_a_dialog_is_scrolled_before_the_page_behind_it()
    {
        var (page, box) = (new Scroller("Page", Whole, 5000, 100), new Scroller("Terms", new Area(200, 200, 500, 300), 3000, 100));
        using var bench = With(page, box);
        bench.Desktop.Says[bench.Desktop.Open[0].Id] =
            [new ControlInfo("Agree", ControlKind.Button, new Area(200, 520, 100, 30), Dialog: "Terms"), new ControlInfo("Close", ControlKind.Button, new Area(660, 170, 40, 30), Dialog: "Terms")];

        await Scroll(bench);

        (page.Top, box.Top > 0).Should().Be((0, true));
    }

    [Fact]
    public async Task A_page_that_says_it_scrolls_and_does_not_leaves_the_turn_to_the_next()
    {
        var (page, list) = (new Scroller("Page", Whole, 5000, 100) { Stuck = true }, new Scroller("List", new Area(0, 0, 300, 600), 3000, 100));
        using var bench = With(page, list);

        await Scroll(bench);

        list.Top.Should().BeGreaterThan(300);
    }

    [Fact]
    public async Task A_page_that_loads_more_as_it_goes_is_scrolled_as_far()
    {
        var page = new Scroller("Feed", Whole, 2000, 100) { Loads = 600 };
        using var bench = With(page);

        await Scroll(bench);

        page.Top.Should().BeInRange(385, 700);
    }

    [Fact]
    public async Task The_wheel_is_not_turned_over_a_list_of_choices()
    {
        var page = new Scroller("Form", Whole, 5000, 100);
        using var bench = With(page);
        var choice = new Area(300, 300, 300, 100);
        bench.Desktop.Says[bench.Desktop.Open[0].Id] = [new ControlInfo("Country", ControlKind.Choice, choice)];

        await Scroll(bench);

        bench.Desktop.Log.Where(l => l.StartsWith("move", StringComparison.Ordinal)).Should().NotBeEmpty().And.AllSatisfy(l =>
        {
            var at = l[5..].Split(',').Select(int.Parse).ToArray();
            choice.Contains(at[0], at[1]).Should().BeFalse();
        });
    }

    [Theory]
    [InlineData("sideways", "up or down")]
    public async Task Another_way_is_refused(string way, string why)
    {
        using var bench = With();
        (await Scroll(bench, way)).Should().Contain(why);
        bench.Desktop.Log.Should().BeEmpty();
    }
}
