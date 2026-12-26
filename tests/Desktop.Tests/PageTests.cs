using TheKrystalShip.Agent.Contracts;
using TheKrystalShip.Agent.Mcp;
using TheKrystalShip.Desktop.Pages;
using TheKrystalShip.Desktop.Screen;

namespace Desktop.Tests;

/// <summary>What the agent does while a page loads and when something opens over it, whoever says so.</summary>
public class PageTests
{
    private static readonly Area Place = new(0, 0, 640, 480);
    private static readonly ControlInfo Back = A("Back", ControlKind.Button, 0, 0), Page = A("News", ControlKind.Page, 0, 32, 640, 440), More = A("More", ControlKind.Link, 100, 200);
    private static readonly ControlInfo Refuse = A("Refuse", ControlKind.Button, 300, 300) with { Dialog = "Your privacy" };

    private static ControlInfo A(string name, ControlKind kind, int x, int y, int width = 100, int height = 20) => new(name, kind, new Area(x, y, width, height));

    private static Task<ToolOutcome> Click(Bench bench, CallMeta call, string name) => bench.Hands.ClickAsync(call, name, null, MouseButton.Left, 1, "Clicked.", null, default);

    private static WindowInfo Browser(Bench bench, params ControlInfo[] says)
    {
        var window = bench.Desktop.Put("Edge", "msedge", Place);
        if (says.Length > 0)
            bench.Desktop.Says[window.Id] = [.. says];
        return window;
    }

    // Runs once the click is made and the time has passed, at the next look at the screen.
    private static void After(Bench bench, int milliseconds, Action then)
    {
        DateTimeOffset? at = null;
        bench.Desktop.OnInput += what => at ??= what.StartsWith("click", StringComparison.Ordinal) ? bench.Clock.GetUtcNow().AddMilliseconds(milliseconds) : null;
        bench.Desktop.OnSight += () =>
        {
            if (at is not { } due || bench.Clock.GetUtcNow() < due) return;
            at = DateTimeOffset.MaxValue;
            then();
        };
        bench.Desktop.OnAsked += () => bench.Desktop.OnSight?.Invoke();
    }

    [Fact]
    public async Task A_page_that_says_it_is_loading_is_shown_once_it_is_there()
    {
        using var bench = new Bench();
        var window = Browser(bench, Back, Page, More);
        var call = await bench.LookedAsync();
        After(bench, 0, () => { bench.Desktop.Shade = 60; bench.Desktop.Says[window.Id] = [Back, Page with { Busy = true }, More]; });
        After(bench, 3500, () => { bench.Desktop.Shade = 200; bench.Desktop.Says[window.Id] = [Back, Page, More with { Name = "Less" }]; });

        var outcome = await Click(bench, call, "More");

        outcome.Content.Should().Contain("Less");
        bench.Desktop.Shade.Should().Be(200);
    }

    [Fact]
    public async Task A_page_that_never_ends_loading_is_waited_for_once()
    {
        using var bench = new Bench();
        Browser(bench, Back, Page with { Busy = true }, More);
        var call = await bench.LookedAsync();
        bench.Desktop.OnInput = _ => bench.Desktop.Shade = 200;
        var before = bench.Clock.GetUtcNow();

        (await Click(bench, call, "More")).Pictures.Should().ContainSingle();

        (bench.Clock.GetUtcNow() - before).Should().BeLessThan(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task A_browser_that_tells_of_its_page_is_waited_for_where_the_window_names_nothing()
    {
        using var bench = new Bench();
        var window = Browser(bench);
        var call = await bench.LookedAsync();
        After(bench, 0, () => bench.Pages.Tell(new(window.Id, PageMoment.Loading, PageSource.Browser)));
        After(bench, 3000, () => { bench.Desktop.Shade = 200; bench.Pages.Tell(new(window.Id, PageMoment.Loaded, PageSource.Browser)); });

        var outcome = await bench.Hands.ClickAsync(call, "More", [400, 400, 420, 420], MouseButton.Left, 1, "Clicked.", null, default);

        outcome.Pictures.Should().ContainSingle();
        bench.Desktop.Shade.Should().Be(200);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_dialog_that_opened_since_the_picture_is_shown_before_anything_behind_it_is_clicked(bool named)
    {
        using var bench = new Bench();
        var window = named ? Browser(bench, Back, Page, More) : Browser(bench);
        var call = await bench.LookedAsync();
        if (named) bench.Desktop.Says[window.Id] = [Back, Page, More, Refuse];
        else bench.Pages.Tell(new(window.Id, PageMoment.DialogOpened, PageSource.Browser, "Your privacy"));

        var outcome = await bench.Hands.ClickAsync(call, "More", named ? null : [400, 400, 420, 420], MouseButton.Left, 1, "Clicked.", null, default);

        outcome.Content.Should().Contain("The dialog 'Your privacy' has opened since your picture");
        outcome.Pictures.Should().ContainSingle();
        bench.Desktop.Log.Should().NotContain(l => l.StartsWith("click"));
        bench.Reads();
        // Seen now, it does not stand in the way: a dialog does not always block what is behind it.
        await bench.Hands.ClickAsync(call, "More", named ? null : [400, 400, 420, 420], MouseButton.Left, 1, "Clicked.", null, default);
        bench.Desktop.Log.Should().Contain("click Left x1");
    }

    [Fact]
    public async Task What_to_do_about_cookies_is_said_beside_a_dialog_of_a_page_and_nowhere_else()
    {
        using var bench = new Bench();
        var window = Browser(bench, Back, Page, More, Refuse);
        (await bench.Hands.LookAsync(bench.Ask(), default)).Content.Should().Contain("cookies, do not accept them");
        bench.Desktop.Says[window.Id] = [Back, Page, More];
        (await bench.Hands.LookAsync(bench.Ask(), default)).Content.Should().NotContain("cookies");
        bench.Desktop.Says[window.Id] = [Back, More, Refuse];
        (await bench.Hands.LookAsync(bench.Ask(), default)).Content.Should().NotContain("cookies");
    }

    [Fact]
    public async Task What_stands_in_a_dialog_that_just_opened_is_clicked()
    {
        using var bench = new Bench();
        var window = Browser(bench, Back, Page, More);
        var call = await bench.LookedAsync();
        bench.Desktop.Says[window.Id] = [Back, Page, More, Refuse];

        await Click(bench, call, "Refuse");

        bench.Desktop.Log.Should().Contain("click Left x1");
    }

    [Fact]
    public void Only_what_is_new_is_told_and_the_browser_is_believed_over_the_names()
    {
        var pages = new PageSignals();
        var told = new List<string>();
        pages.Told += s => told.Add($"{s.Moment} {s.Dialog}".Trim());

        pages.Read(1, true, []);
        pages.Read(1, true, ["Cookies"]);
        pages.Read(1, false, ["Cookies"]);
        pages.Read(1, false, []);
        pages.Tell(new(1, PageMoment.Loading, PageSource.Browser));
        pages.Read(1, false, ["Cookies"]);

        told.Should().Equal("Loading", "DialogOpened Cookies", "Loaded", "DialogClosed Cookies", "Loading");
        pages.IsLoading(1).Should().BeTrue();
        pages.IsLoading(2).Should().BeFalse();
    }
}
