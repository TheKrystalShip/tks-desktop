using TheKrystalShip.Agent.Mcp;
using TheKrystalShip.Desktop.Screen;

namespace Desktop.Tests;

/// <summary>That the model is given the screen as it is after its action, and what that costs in time.</summary>
public class SettlingTests
{
    private static readonly Area Place = new(0, 0, 640, 480);
    private static readonly Area Video = new(320, 160, 160, 160);
    private static readonly ControlInfo Colors = A("Colors", ControlKind.Item, 16, 64, 128, 32);

    private static ControlInfo A(string name, ControlKind kind, int x, int y, int width = 64, int height = 16) => new(name, kind, new Area(x, y, width, height));

    private static List<ControlInfo> Many(string name) => [Colors, .. Enumerable.Range(1, 15).Select(i => A($"{name} {i}", ControlKind.Button, 200, i * 24))];

    private static Task<ToolOutcome> Click(Bench bench, CallMeta call, string target = "Colors", int[]? box = null) =>
        bench.Hands.ClickAsync(call, target, box, MouseButton.Left, 1, "Clicked.", null, default);

    private static WindowInfo Settings(Bench bench, string page = "Home")
    {
        var window = bench.Desktop.Put("Settings", "settings", Place);
        bench.Desktop.Says[window.Id] = Many(page);
        return window;
    }

    // The next picture of a film: no two of five in a row are alike.
    private static byte Next(byte shade) => (byte)(shade >= 220 ? 60 : shade + 40);

    // Has something happen once, so long after a click.
    private static void After(Bench bench, int milliseconds, Action happens)
    {
        DateTimeOffset? at = null;
        var before = bench.Desktop.OnInput;
        bench.Desktop.OnInput = what =>
        {
            before?.Invoke(what);
            if (what.StartsWith("click", StringComparison.Ordinal))
                at = bench.Clock.GetUtcNow() + TimeSpan.FromMilliseconds(milliseconds);
        };
        void Look()
        {
            if (at is not { } due || bench.Clock.GetUtcNow() < due)
                return;
            at = null;
            happens();
        }

        (bench.Desktop.OnSight, bench.Desktop.OnAsked) = (bench.Desktop.OnSight + Look, bench.Desktop.OnAsked + Look);
    }

    // Whether the picture is of the page that is all of one shade.
    private static bool Shows(ToolOutcome outcome, byte shade) =>
        outcome.Pictures.Should().ContainSingle().Which.Bytes.ToArray().SequenceEqual(Filled(shade).Png());

    private static Frame Filled(byte shade)
    {
        var pixels = new byte[Place.Width * Place.Height * 4];
        Array.Fill(pixels, shade);
        return new Frame(Place.Width, Place.Height, pixels);
    }

    [Fact]
    public async Task A_page_that_comes_after_its_button_lit_up_is_the_one_shown()
    {
        using var bench = new Bench();
        var window = Settings(bench);
        var call = await bench.LookedAsync();
        After(bench, 0, () => bench.Desktop.Patches[Colors.Area] = 90);
        After(bench, 600, () =>
        {
            bench.Desktop.Patches.Clear();
            bench.Desktop.Shade = 200;
            bench.Desktop.Says[window.Id] = Many("Colour");
        });

        var outcome = await Click(bench, call);

        Shows(outcome, 200).Should().BeTrue();
        outcome.Content.Should().Contain("Colour 1").And.NotContain("Home 1");
    }

    [Fact]
    public async Task A_window_that_names_next_to_nothing_is_waited_for_until_its_page_is_there()
    {
        using var bench = new Bench();
        var window = Settings(bench);
        var call = await bench.LookedAsync();
        After(bench, 0, () =>
        {
            bench.Desktop.Shade = 60;
            // The window's own buttons and its title stay.
            bench.Desktop.Says[window.Id] = Many("Home")[..5];
        });
        After(bench, 2000, () =>
        {
            bench.Desktop.Shade = 200;
            bench.Desktop.Says[window.Id] = Many("Colour");
        });

        var outcome = await Click(bench, call);

        Shows(outcome, 200).Should().BeTrue();
        outcome.Content.Should().Contain("Colour 1");
    }

    [Fact]
    public async Task A_screen_that_changed_while_its_names_were_read_is_taken_anew()
    {
        using var bench = new Bench();
        var window = Settings(bench);
        var call = await bench.LookedAsync();
        bench.Desktop.OnInput = _ => bench.Desktop.Shade = 60;
        var asked = 0;
        // Past the names the click is placed by, the program answers once it has drawn its next page.
        bench.Desktop.OnAsked = () =>
        {
            if (++asked < 2)
                return;
            bench.Desktop.Shade = 200;
            bench.Desktop.Says[window.Id] = Many("Colour");
        };

        var outcome = await Click(bench, call);

        Shows(outcome, 200).Should().BeTrue();
        outcome.Content.Should().Contain("Colour 1");
    }

    [Fact]
    public async Task A_screen_that_never_rests_is_shown_all_the_same()
    {
        using var bench = new Bench();
        Settings(bench);
        var call = await bench.LookedAsync();
        bench.Desktop.OnSight = () => bench.Desktop.Shade = Next(bench.Desktop.Shade);
        var before = bench.Clock.GetUtcNow();

        (await Click(bench, call)).Pictures.Should().ContainSingle();

        (bench.Clock.GetUtcNow() - before).Should().BeLessThan(TimeSpan.FromSeconds(3));
    }

    [Fact]
    public async Task A_switch_that_turned_is_not_waited_past()
    {
        using var bench = new Bench();
        var window = bench.Desktop.Put("Settings", "settings", Place);
        var dark = A("Dark mode", ControlKind.Check, 16, 64) with { On = false };
        bench.Desktop.Says[window.Id] = [dark];
        var call = await bench.LookedAsync();
        After(bench, 0, () =>
        {
            bench.Desktop.Patches[dark.Area] = 90;
            bench.Desktop.Says[window.Id] = [dark with { On = true }];
        });
        var before = bench.Clock.GetUtcNow();

        var outcome = await Click(bench, call, "Dark mode");

        outcome.Content.Should().Contain("It is on now.");
        outcome.Pictures.Should().ContainSingle();
        (bench.Clock.GetUtcNow() - before).Should().BeLessThan(TimeSpan.FromMilliseconds(500));
    }

    [Fact]
    public async Task A_change_too_small_to_see_is_known_by_its_name_and_the_button_can_be_pressed_again()
    {
        using var bench = new Bench();
        var window = bench.Desktop.Put("Shop", "shop", Place);
        ControlInfo more = A("More", ControlKind.Button, 16, 64), amount = A("Amount", ControlKind.Field, 100, 64);
        var held = 1;
        List<ControlInfo> Says() => [more, amount with { Value = $"{held}" }];
        bench.Desktop.Says[window.Id] = Says();
        var call = await bench.LookedAsync();
        bench.Desktop.OnInput = what =>
        {
            if (!what.StartsWith("click", StringComparison.Ordinal))
                return;
            held++;
            bench.Desktop.Says[window.Id] = Says();
        };
        var before = bench.Clock.GetUtcNow();

        (await Click(bench, call, "More")).Content.Should().Contain("Amount = \"2\"");
        (bench.Clock.GetUtcNow() - before).Should().BeLessThan(TimeSpan.FromMilliseconds(500));
        bench.Reads();
        (await Click(bench, call, "More")).Content.Should().Contain("Amount = \"3\"");
    }

    // ---- pages ---------------------------------------------------------------------------------

    [Fact]
    public async Task An_address_is_answered_once_its_page_says_what_is_on_it()
    {
        using var bench = new Bench();
        var window = bench.Desktop.Put("Edge", "msedge", Place);
        ControlInfo back = A("Back", ControlKind.Button, 0, 0), page = A("News", ControlKind.Page, 0, 32, 640, 440), accept = A("Accept", ControlKind.Button, 100, 200);
        bench.Desktop.Says[window.Id] = [back];
        await bench.LookedAsync();
        var asked = 0;
        bench.Desktop.OnInput = _ => bench.Desktop.Shade = 200;
        bench.Desktop.OnAsked = () => bench.Desktop.Says[window.Id] = ++asked < 3 ? [back] : asked < 5 ? [back, page] : [back, page, accept];

        var outcome = await bench.Hands.OpenAddressAsync(bench.Ask(), "example.com", default);

        outcome.Content.Should().Contain("Accept");
    }

    [Fact]
    public async Task A_browser_that_never_names_a_page_is_shown_after_a_moment()
    {
        using var bench = new Bench();
        var window = bench.Desktop.Put("Edge", "msedge", Place);
        bench.Desktop.Says[window.Id] = [A("Back", ControlKind.Button, 0, 0)];
        bench.Desktop.OnInput = _ => bench.Desktop.Shade = 200;
        var call = await bench.LookedAsync();
        // Its window takes the time any window is given to come to the front.
        var before = bench.Clock.GetUtcNow() + TimeSpan.FromSeconds(8);

        (await bench.Hands.OpenAddressAsync(call, "example.com", default)).Content.Should().Contain("Back");

        (bench.Clock.GetUtcNow() - before).Should().BeLessThan(TimeSpan.FromSeconds(4));
    }

    [Fact]
    public async Task A_page_that_left_is_waited_for_until_the_next_one_is_there()
    {
        using var bench = new Bench();
        var window = bench.Desktop.Put("Edge", "msedge", Place);
        ControlInfo back = A("Back", ControlKind.Button, 0, 0), page = A("News", ControlKind.Page, 0, 32, 640, 440), more = A("More", ControlKind.Link, 100, 200);
        bench.Desktop.Says[window.Id] = [back, page, more];
        var call = await bench.LookedAsync();
        After(bench, 0, () =>
        {
            bench.Desktop.Shade = 60;
            bench.Desktop.Says[window.Id] = [back];
        });
        After(bench, 1500, () =>
        {
            bench.Desktop.Shade = 200;
            bench.Desktop.Says[window.Id] = [back, page, more with { Name = "Less" }];
        });

        var outcome = await Click(bench, call, "More");

        Shows(outcome, 200).Should().BeTrue();
        outcome.Content.Should().Contain("Less");
    }

    [Fact]
    public async Task A_window_met_for_the_first_time_is_asked_twice()
    {
        using var bench = new Bench();
        var window = bench.Desktop.Put("Edge", "msedge", Place);
        var asked = 0;
        ControlInfo back = A("Back", ControlKind.Button, 0, 0), page = A("News", ControlKind.Page, 0, 32, 640, 440), accept = A("Accept", ControlKind.Button, 100, 200);
        bench.Desktop.OnAsked = () => bench.Desktop.Says[window.Id] = ++asked == 1 ? [back] : [back, page, accept];

        (await bench.Hands.LookAsync(bench.Ask(), default)).Content.Should().Contain("Accept");
        bench.Reads();
        await bench.Hands.LookAsync(bench.Ask(), default);

        asked.Should().Be(3);
    }

    // ---- what moves by itself ------------------------------------------------------------------

    private static async Task<CallMeta> BesideAVideo(Bench bench)
    {
        Settings(bench);
        var call = await bench.LookedAsync();
        bench.Desktop.OnSight = () => bench.Desktop.Patches[Video] = Next(bench.Desktop.Patches.GetValueOrDefault(Video));
        // The first action beside it is what tells it apart.
        (await Click(bench, call, "Home 1")).Pictures.Should().ContainSingle();
        bench.Reads();
        return call;
    }

    [Fact]
    public async Task What_an_action_set_in_motion_is_shown()
    {
        using var bench = new Bench();
        Settings(bench);
        var call = await bench.LookedAsync();
        bench.Desktop.OnInput = _ => bench.Desktop.OnSight = () => bench.Desktop.Patches[Video] = Next(bench.Desktop.Patches.GetValueOrDefault(Video));

        (await Click(bench, call)).Pictures.Should().ContainSingle();
    }

    [Fact]
    public async Task Beside_a_video_an_action_takes_no_longer_than_elsewhere()
    {
        using var bench = new Bench();
        var call = await BesideAVideo(bench);
        bench.Desktop.OnInput = _ => bench.Desktop.Shade = 90;
        var before = bench.Clock.GetUtcNow();

        (await Click(bench, call)).Pictures.Should().ContainSingle();

        (bench.Clock.GetUtcNow() - before).Should().BeLessThan(TimeSpan.FromMilliseconds(500));
    }

    [Fact]
    public async Task Beside_a_video_a_click_that_did_nothing_is_said_so_and_not_done_again()
    {
        using var bench = new Bench();
        var call = await BesideAVideo(bench);

        var outcome = await Click(bench, call);
        outcome.Content.Should().Contain("Nothing changed but the part that was moving already.");
        outcome.Pictures.Should().BeEmpty();
        bench.Reads();

        (await Click(bench, call)).Content.Should().Contain("not done again");
    }

    [Fact]
    public async Task A_click_on_the_video_itself_is_never_taken_for_nothing()
    {
        using var bench = new Bench();
        var call = await BesideAVideo(bench);

        (await Click(bench, call, "the video", [400, 550, 600, 700])).Pictures.Should().ContainSingle();
    }

    [Fact]
    public async Task What_shows_where_a_video_ended_counts()
    {
        using var bench = new Bench();
        var call = await BesideAVideo(bench);
        bench.Desktop.OnSight = null;
        await Click(bench, call);
        bench.Reads();
        bench.Desktop.Patches[Video] = 120;

        (await Click(bench, call, "Home 2")).Pictures.Should().ContainSingle();
    }

    [Fact]
    public async Task A_film_that_fills_the_window_is_waited_for_as_any_screen()
    {
        using var bench = new Bench();
        Settings(bench);
        var call = await bench.LookedAsync();
        bench.Desktop.OnSight = () => bench.Desktop.Shade = Next(bench.Desktop.Shade);
        await Click(bench, call);
        bench.Reads();

        (await Click(bench, call, "Home 1")).Pictures.Should().ContainSingle();
    }

    [Fact]
    public async Task A_video_met_for_the_first_time_is_told_apart_within_a_moment()
    {
        using var bench = new Bench();
        Settings(bench);
        var call = await bench.LookedAsync();
        // It begins with the click, so nothing said before it that something moves there.
        bench.Desktop.OnInput = _ => bench.Desktop.OnSight = () => bench.Desktop.Patches[Video] = Next(bench.Desktop.Patches.GetValueOrDefault(Video));
        var before = bench.Clock.GetUtcNow();

        (await Click(bench, call)).Pictures.Should().ContainSingle();

        (bench.Clock.GetUtcNow() - before).Should().BeLessThan(TimeSpan.FromMilliseconds(1000));
    }

    [Fact]
    public async Task What_moved_while_the_model_was_reading_is_not_waited_for()
    {
        using var bench = new Bench();
        Settings(bench);
        bench.Desktop.OnSight = () => bench.Desktop.Patches[Video] = Next(bench.Desktop.Patches.GetValueOrDefault(Video));
        var call = await bench.LookedAsync();
        bench.Desktop.OnInput = _ => bench.Desktop.Shade = 90;
        var before = bench.Clock.GetUtcNow();

        (await Click(bench, call)).Pictures.Should().ContainSingle();

        (bench.Clock.GetUtcNow() - before).Should().BeLessThan(TimeSpan.FromMilliseconds(600));
    }

    [Fact]
    public async Task A_stream_that_takes_most_of_its_window_is_told_apart_too()
    {
        using var bench = new Bench();
        Settings(bench);
        var stream = new Area(160, 0, 480, 480);
        var call = await bench.LookedAsync();
        bench.Desktop.OnInput = _ => bench.Desktop.OnSight = () => bench.Desktop.Patches[stream] = Next(bench.Desktop.Patches.GetValueOrDefault(stream));
        var before = bench.Clock.GetUtcNow();

        (await Click(bench, call)).Pictures.Should().ContainSingle();

        (bench.Clock.GetUtcNow() - before).Should().BeLessThan(TimeSpan.FromMilliseconds(1000));
    }

    [Fact]
    public async Task A_program_that_shows_its_window_before_its_names_is_waited_for_once()
    {
        using var bench = new Bench();
        Settings(bench);
        await bench.LookedAsync();
        var window = new WindowInfo(9, "Calculator", "calculator", "Window", Place);
        bench.Desktop.Installed["Calculator"] = window;
        var asked = 0;
        bench.Desktop.OnAsked = () =>
        {
            if (bench.Desktop.Focused()?.Id == window.Id && ++asked == 6)
                bench.Desktop.Says[window.Id] = Many("Key");
        };

        (await bench.Hands.OpenAsync(bench.Ask(), "Calculator", default)).Content.Should().Contain("Key 1");

        // A game names nothing, ever.
        bench.Desktop.Put("Game", "game", Place);
        await bench.Hands.LookAsync(bench.Ask(), default);
        bench.Reads();
        var before = bench.Clock.GetUtcNow();
        await bench.Hands.LookAsync(bench.Ask(), default);
        (bench.Clock.GetUtcNow() - before).Should().BeLessThan(TimeSpan.FromMilliseconds(1500));
    }

    [Fact]
    public async Task A_caret_that_blinks_is_nothing_that_moves()
    {
        using var bench = new Bench();
        Settings(bench);
        var call = await bench.LookedAsync();
        bench.Desktop.Patches[new Area(32, 200, 2, 16)] = 200;

        (await Click(bench, call)).Content.Should().Contain("The screen did not change.");
    }
}
