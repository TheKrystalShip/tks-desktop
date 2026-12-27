using TheKrystalShip.Agent.Mcp;
using TheKrystalShip.Desktop.Screen;
using TheKrystalShip.Desktop.Stop;

namespace Desktop.Tests;

/// <summary>An action that names a window brings it to the front itself, and is done there or nowhere.</summary>
public sealed class WindowTests
{
    // App 1 is in front, app 2 stands partly behind it, and both are at their top.
    private static (Bench, Scroller One, Scroller Two) Both()
    {
        var bench = new Bench();
        var (one, two) = (new Scroller("one", new Area(0, 0, 600, 600), 5000, 100), new Scroller("two", new Area(300, 100, 600, 600), 5000, 100));
        bench.Desktop.Put("App 2", "second", two.Area);
        bench.Desktop.Put("App 1", "first", one.Area);
        // Only what is in front is told of and takes the wheel, as on a real desktop.
        void Front() { bench.Desktop.Scrollers.Clear(); bench.Desktop.Scrollers.Add(bench.Desktop.Focused()?.Title == "App 1" ? one : two); }
        Front();
        bench.Desktop.OnSight = Front;
        bench.Desktop.OnInput = _ => Front();
        bench.Desktop.OnAsked = Front;
        return (bench, one, two);
    }

    [Fact]
    public async Task The_window_behind_is_scrolled_and_the_one_in_front_is_not()
    {
        var (bench, one, two) = Both();
        using var _ = bench;

        var came = await bench.Hands.ScrollAsync(await bench.LookedAsync(), "down", "App 2", default);

        (one.Top, two.Top > 300).Should().Be((0, true));
        bench.Desktop.Focused()!.Title.Should().Be("App 2");
        came.Content.Should().StartWith("'App 2' (second) was brought to the front. Scrolled down one page.");
        came.Pictures.Should().ContainSingle();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("App 1")]
    [InlineData("first")]
    public async Task Without_a_name_and_with_that_of_the_one_in_front_nothing_is_brought(string? window)
    {
        var (bench, one, two) = Both();
        using var _ = bench;

        var came = await bench.Hands.ScrollAsync(await bench.LookedAsync(), "down", window, default);

        (one.Top > 300, two.Top).Should().Be((true, 0));
        came.Content.Should().StartWith("Scrolled down one page.");
        bench.Desktop.Log.Should().NotContain(l => l.StartsWith("bring", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_title_is_known_without_what_cannot_be_seen_in_it()
    {
        using var bench = new Bench();
        bench.Desktop.Put("News - Microsoft\u200b Edge", "msedge");
        bench.Desktop.Put("letter", "notepad");

        bench.Hands.Beside().Should().Contain("'News - Microsoft Edge' (msedge)");
        await bench.Hands.PressAsync(await bench.LookedAsync(), "Enter", "News - Microsoft Edge", default);

        bench.Desktop.Focused()!.Program.Should().Be("msedge");
    }

    [Fact]
    public async Task Of_two_windows_of_one_program_the_one_in_front_is_meant()
    {
        using var bench = new Bench();
        bench.Desktop.Put("letter", "notepad");
        bench.Desktop.Put("diary", "notepad");

        await bench.Hands.PressAsync(await bench.LookedAsync(), "Enter", "notepad", default);

        bench.Desktop.Log.Should().Equal("enter down", "enter up");
    }

    [Fact]
    public async Task Keys_and_text_go_to_the_window_named_and_it_is_shown_though_nothing_came_of_it()
    {
        using var bench = new Bench();
        bench.Desktop.Put("letter", "notepad");
        bench.Desktop.Put("News", "msedge");
        var call = await bench.LookedAsync();

        var pressed = await bench.Hands.PressAsync(call, "Ctrl+S", "letter", default);
        bench.Reads();

        bench.Desktop.Log.Should().StartWith(["bring letter", "ctrl down", "s down"]);
        pressed.Content.Should().StartWith("'letter' (notepad) was brought to the front. Pressed Ctrl+S. Nothing in it changed.");
        pressed.Pictures.Should().ContainSingle();

        await bench.Hands.TypeAsync(call, "a", null, null, "News", default);
        bench.Desktop.Log.Should().ContainInOrder("bring News", "type a");
    }

    [Fact]
    public async Task A_field_is_found_by_name_in_a_window_the_model_has_not_seen()
    {
        using var bench = new Bench();
        var form = bench.Desktop.Put("Order", "msedge");
        bench.Desktop.Says[form.Id] = [new ControlInfo("Name", ControlKind.Field, new Area(150, 150, 100, 20), Value: "")];
        bench.Desktop.Put("letter", "notepad");

        var came = await bench.Hands.TypeAsync(await bench.LookedAsync(), "Ana", "Name", null, "Order", default);

        came.IsError.Should().BeFalse();
        bench.Desktop.Log.Should().ContainInOrder("bring Order", "click Left x1", "type A");
    }

    [Fact]
    public async Task A_thing_is_clicked_by_name_in_the_window_named_and_never_by_a_box_read_on_another()
    {
        using var bench = new Bench();
        var form = bench.Desktop.Put("Order", "msedge");
        bench.Desktop.Says[form.Id] = [new ControlInfo("Send", ControlKind.Button, new Area(150, 150, 100, 20))];
        bench.Desktop.Put("game", "game", new Area(550, 100, 400, 200));
        bench.Desktop.Put("letter", "notepad", new Area(100, 400, 400, 200));
        var call = await bench.LookedAsync();

        (await bench.Hands.ClickAsync(call, "Send", null, MouseButton.Left, 1, "Clicked.", "Order", default)).Content.Should().StartWith("'Order' (msedge) was brought to the front. Clicked 'Send'.");
        bench.Reads();
        bench.Desktop.Log.Should().ContainInOrder("move 200,160", "click Left x1");

        var clicks = bench.Desktop.Log.Count(l => l.StartsWith("click", StringComparison.Ordinal));
        var came = await bench.Hands.ClickAsync(call, "Start", [500, 500, 600, 600], MouseButton.Left, 1, "Clicked.", "game", default);
        came.Content.Should().StartWith("'game' (game) is in front now.").And.Contain("nothing was clicked");
        came.Pictures.Should().ContainSingle();
        bench.Desktop.Log.Count(l => l.StartsWith("click", StringComparison.Ordinal)).Should().Be(clicks);
    }

    [Fact]
    public async Task What_does_not_come_forward_or_is_off_limits_takes_nothing()
    {
        using var bench = new Bench();
        bench.Desktop.Put("shell", "cmd", type: "ConsoleWindowClass");
        bench.Desktop.Put("letter", "notepad");
        bench.Desktop.Put("News", "msedge");
        var call = await bench.LookedAsync();

        (await bench.Hands.TypeAsync(call, "a", null, null, "shell", default)).Content.Should().Contain("is a terminal");
        (await bench.Hands.TypeAsync(call, "a", null, null, "budget", default)).Content.Should().Contain("No open window matches 'budget'");
        bench.Desktop.Log.Should().BeEmpty();

        bench.Desktop.Brings = false;
        (await bench.Hands.TypeAsync(call, "a", null, null, "letter", default)).Content.Should().Contain("did not bring 'letter'");
        bench.Desktop.Log.Should().Equal("bring letter");
    }

    [Fact]
    public async Task What_is_refused_in_a_window_that_was_brought_shows_it()
    {
        using var bench = new Bench();
        bench.Desktop.Put("letter", "notepad");
        bench.Desktop.Put("News", "msedge");

        var came = await bench.Hands.TypeAsync(await bench.LookedAsync(), "a", "Subject", null, "letter", default);

        came.Content.Should().StartWith("'letter' (notepad) is in front now.").And.Contain("nothing was typed");
        came.Pictures.Should().ContainSingle();
    }

    [Fact]
    public async Task A_stop_pulled_as_the_window_comes_leaves_it_untouched()
    {
        using var bench = new Bench();
        bench.Desktop.Put("letter", "notepad");
        bench.Desktop.Put("News", "msedge");
        var call = await bench.LookedAsync();
        bench.Desktop.OnInput = what => { if (what == "bring letter") bench.Stop.Pull(); };

        var came = await bench.Hands.TypeAsync(call, "a", null, null, "letter", default);

        (came.Terminate, came.Content).Should().Be((true, EmergencyStop.StoppedText));
        bench.Desktop.Log.Should().Equal("bring letter");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Where_no_window_is_in_front_none_is_closed_and_the_computer_not_shut_down(bool shell)
    {
        using var bench = new Bench();
        bench.Desktop.Put("News", "msedge");
        bench.Desktop.Focus(shell ? new WindowInfo(99, "", "explorer", "Progman", new Area(0, 0, 1000, 800), Shell: true) : null);

        (await bench.Hands.PressAsync(bench.Ask(), "Alt+F4", null, default)).Content.Should().StartWith("No window is in front, so there is none to close");

        bench.Desktop.Log.Should().BeEmpty();
    }

    [Fact]
    public async Task After_one_window_is_closed_the_next_is_held_back_once()
    {
        using var bench = new Bench();
        foreach (var title in (string[])["budget", "diary", "News", "letter"])
            bench.Desktop.Put(title, title);
        bench.Desktop.OnInput = what =>
        {
            if (what != "f4 down") return;
            bench.Desktop.Open.RemoveAt(0);
            bench.Desktop.Focus(bench.Desktop.Open.FirstOrDefault());
            bench.Desktop.Shade++;
        };
        async Task<string> Close(CallMeta call) { bench.Reads(); return (await bench.Hands.PressAsync(call, "Alt+F4", null, default)).Content; }
        var turn = bench.Ask();

        (await Close(turn)).Should().Contain("'letter' (letter) was closed.");
        (await Close(turn)).Should().StartWith("'News' (News) was left open");
        bench.Desktop.Open.Should().HaveCount(3);
        (await Close(turn)).Should().Contain("'News' (News) was closed.");
        (await Close(turn)).Should().Contain("'diary' (diary) was closed.");

        // Another request starts anew.
        (await Close(bench.Ask("t2"))).Should().Contain("'budget' (budget) was closed.");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_document_that_opens_in_a_window_out_of_sight_is_brought_to_the_front(bool elsewhere)
    {
        using var bench = new Bench();
        var editor = bench.Desktop.Put("diary", "mousepad");
        bench.Desktop.Put("News", "msedge");
        var letter = Path.Combine(Directory.CreateTempSubdirectory("letters-").FullName, "a letter.txt");
        File.WriteAllText(letter, "");
        bench.Desktop.OnInput = what =>
        {
            if (!what.StartsWith("path", StringComparison.Ordinal)) return;
            var shows = editor with { Title = "a letter.txt" };
            bench.Desktop.Open[bench.Desktop.Open.IndexOf(editor)] = shows;
            if (!elsewhere) bench.Desktop.Focus(shows);
        };

        await bench.Hands.OpenPathAsync(await bench.LookedAsync(), letter, default);

        bench.Desktop.Focused()!.Title.Should().Be("a letter.txt");
        bench.Desktop.Log.Should().Equal(elsewhere ? [$"path {letter}", "bring a letter.txt"] : [$"path {letter}"]);
    }

    [Fact]
    public async Task What_was_not_saved_is_told_as_the_window_comes()
    {
        using var bench = new Bench();
        bench.Desktop.Put("*letter", "notepad");
        bench.Desktop.Put("News", "msedge");

        (await bench.Hands.PressAsync(await bench.LookedAsync(), "Ctrl+End", "letter", default)).Content.Should().Contain("not saved yet");
    }
}
