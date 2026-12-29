using TheKrystalShip.Agent.Mcp;
using TheKrystalShip.Desktop;
using TheKrystalShip.Desktop.Screen;
using TheKrystalShip.Desktop.Tools;

namespace Desktop.Tests;

public class OperatorTests
{
    private static Task<ToolOutcome> Click(Bench bench, CallMeta call, int x, int y) =>
        bench.Hands.ClickAsync(call, "Save", [y, x, y, x], MouseButton.Left, 1, "Clicked.", null, default);

    [Fact]
    public async Task A_point_is_read_across_the_window_that_was_shown()
    {
        using var bench = new Bench();
        bench.Desktop.Put("Notes", "notepad", new Area(100, 100, 400, 200));
        var call = await bench.LookedAsync();

        await Click(bench, call, 500, 250);
        bench.Reads();
        await Click(bench, call, 1000, 1000);

        bench.Desktop.Log.Where(l => l.StartsWith("move", StringComparison.Ordinal)).Distinct().Should().Equal("move 300,150", "move 499,299");
        bench.Desktop.Log.Count(l => l == "click Left x1").Should().Be(2);
    }

    [Fact]
    public async Task A_box_is_clicked_in_its_middle_and_reads_top_left_bottom_right()
    {
        using var bench = new Bench();
        bench.Desktop.Put("Notes", "notepad", new Area(100, 100, 400, 200));
        var call = await bench.LookedAsync();

        await bench.Hands.ClickAsync(call, "Save", [200, 400, 300, 600], MouseButton.Left, 1, "Clicked.", null, default);

        bench.Desktop.Log.Should().Contain("move 300,150").And.Contain("click Left x1");
    }

    [Fact]
    public async Task A_box_that_is_not_four_numbers_clicks_nothing_and_the_answer_says_how_to_give_one()
    {
        using var bench = new Bench();
        bench.Desktop.Put("Notes", "notepad", new Area(100, 100, 400, 200));
        var call = await bench.LookedAsync();

        var answer = await bench.Hands.ClickAsync(call, "Save", [500, 250], MouseButton.Left, 1, "Clicked.", null, default);

        answer.Content.Should().Contain("[y1, x1, y2, x2]");
        bench.Desktop.Log.Should().NotContain(l => l.StartsWith("click", StringComparison.Ordinal));
    }

    [Fact]
    public async Task On_a_monitor_left_of_the_main_one_points_are_negative()
    {
        using var bench = new Bench();
        bench.Desktop.Put("Desktop", "explorer", shell: true);
        var call = bench.Ask();
        (await bench.Hands.LookAtMonitorAsync(call, 2, default)).Content.Should().Contain("whole of monitor 2");
        bench.Reads();

        await Click(bench, call, 0, 500);

        bench.Desktop.Log.Should().Contain("move -1000,400");
    }

    [Fact]
    public async Task An_open_menu_is_shown_with_its_window()
    {
        using var bench = new Bench();
        var window = bench.Desktop.Put("Notes", "notepad", new Area(100, 100, 400, 200));
        bench.Desktop.Menus[window.Id] = [new Area(450, 250, 150, 250)];
        var call = await bench.LookedAsync();

        await Click(bench, call, 1000, 1000);

        bench.Desktop.Log.Should().Contain("move 599,499");
    }

    [Fact]
    public async Task Nothing_is_pointed_at_before_the_screen_was_seen_and_the_answer_shows_it()
    {
        using var bench = new Bench();
        bench.Desktop.Put("Notes", "notepad");

        var outcome = await Click(bench, bench.Ask(), 500, 500);

        outcome.Content.Should().Contain("not seen the screen");
        outcome.Pictures.Should().ContainSingle();
        bench.Desktop.Log.Should().BeEmpty();
    }

    [Fact]
    public async Task A_new_turn_sees_the_screen_again_before_it_points()
    {
        using var bench = new Bench();
        bench.Desktop.Put("Notes", "notepad");
        await bench.LookedAsync();

        (await Click(bench, bench.Ask("t2"), 500, 500)).Content.Should().Contain("not seen the screen");
    }

    [Fact]
    public async Task A_point_read_before_the_last_action_s_picture_is_refused()
    {
        using var bench = new Bench();
        bench.Desktop.Put("Notes", "notepad");
        var call = await bench.LookedAsync();
        bench.Desktop.OnInput = what => { if (what.StartsWith("click", StringComparison.Ordinal)) bench.Desktop.Shade += 40; };

        await Click(bench, call, 500, 500);
        var second = await Click(bench, call, 100, 100);

        second.IsError.Should().BeTrue();
        second.Content.Should().Contain("one action at a time");
        bench.Desktop.Log.Count(l => l.StartsWith("click", StringComparison.Ordinal)).Should().Be(1);
    }

    [Fact]
    public async Task A_window_that_moved_since_its_picture_is_shown_again_and_not_clicked()
    {
        using var bench = new Bench();
        var window = bench.Desktop.Put("Notes", "notepad");
        var call = await bench.LookedAsync();
        bench.Desktop.Focus(window with { Bounds = new Area(300, 300, 400, 200) });

        var outcome = await Click(bench, call, 500, 500);

        outcome.Content.Should().Contain("not where or what it was");
        outcome.Pictures.Should().ContainSingle();
        bench.Desktop.Log.Should().BeEmpty();
    }

    [Fact]
    public async Task An_action_without_effect_is_said_in_words_with_no_picture()
    {
        using var bench = new Bench();
        bench.Desktop.Put("Notes", "notepad");
        var call = await bench.LookedAsync();

        var outcome = await Click(bench, call, 500, 500);

        outcome.Content.Should().StartWith("Clicked. The screen did not change.").And.Contain("scroll");
        outcome.Pictures.Should().BeEmpty();
    }

    [Fact]
    public async Task A_change_that_came_after_the_answer_is_shown_with_the_next_action()
    {
        using var bench = new Bench();
        bench.Desktop.Put("Notes", "notepad");
        var call = await bench.LookedAsync();
        (await Click(bench, call, 500, 500)).Pictures.Should().BeEmpty();
        bench.Desktop.Shade += 40;
        bench.Reads();

        (await Click(bench, call, 100, 100)).Pictures.Should().ContainSingle("the model has not seen this screen yet");
    }

    [Fact]
    public async Task An_action_that_did_nothing_is_not_done_a_second_time_until_another_changes_something()
    {
        using var bench = new Bench();
        bench.Desktop.Put("Notes", "notepad");
        var call = await bench.LookedAsync();
        int Clicks() => bench.Desktop.Log.Count(l => l.StartsWith("click", StringComparison.Ordinal));
        await Click(bench, call, 500, 500);
        bench.Reads();

        var again = await Click(bench, call, 504, 503);
        again.IsError.Should().BeTrue();
        again.Content.Should().Contain("not done again").And.Contain("If 'Save' is a file or a folder, it is selected and not open");
        Clicks().Should().Be(1);

        bench.Reads();
        await Click(bench, call, 100, 100);
        bench.Reads();
        await Click(bench, call, 500, 500);
        Clicks().Should().Be(3);
    }

    [Fact]
    public async Task An_action_with_an_effect_shows_the_screen_after_it()
    {
        using var bench = new Bench();
        bench.Desktop.Put("Notes", "notepad");
        var call = await bench.LookedAsync();
        bench.Desktop.OnInput = _ => bench.Desktop.Shade += 40;

        var outcome = await Click(bench, call, 500, 500);

        outcome.Content.Should().Be("Clicked. The picture shows the window in front, 'Notes' (notepad).");
        outcome.Pictures.Should().ContainSingle().Which.MimeType.Should().Be("image/png");
    }

    // ---- the keyboard --------------------------------------------------------------------------

    [Fact]
    public async Task A_chord_is_held_in_order_and_let_go_in_reverse()
    {
        using var bench = new Bench();
        bench.Desktop.Put("Notes", "notepad");

        await bench.Hands.PressAsync(bench.Ask(), "Ctrl+Shift+S", null, default);

        bench.Desktop.Log.Should().Equal("ctrl down", "shift down", "s down", "s up", "shift up", "ctrl up");
    }

    [Theory]
    [InlineData("Ctrl++", "ctrl", "+")]
    [InlineData("+", "+")]
    [InlineData(" Alt + F4 ", "alt", "f4")]
    public void A_chord_is_read_as_a_person_writes_it(string keys, params string[] chord) => Operator.Chord(keys).Should().Equal(chord);

    [Fact]
    public async Task A_key_that_is_none_presses_nothing()
    {
        using var bench = new Bench();
        bench.Desktop.Put("Notes", "notepad");

        (await bench.Hands.PressAsync(bench.Ask(), "Ctrl+Banana", null, default)).Content.Should().Contain("no key 'banana'");
        bench.Desktop.Log.Should().BeEmpty();
    }

    [Fact]
    public async Task A_line_break_presses_enter()
    {
        using var bench = new Bench();
        bench.Desktop.Put("Notes", "notepad");

        await bench.Hands.TypeAsync(bench.Ask(), "a\r\nb", null, null, null, default);

        bench.Desktop.Log.Should().Equal("type a", "enter down", "enter up", "type b");
    }

    [Fact]
    public async Task Typing_ends_where_the_focus_leaves_the_window()
    {
        using var bench = new Bench();
        bench.Desktop.Put("Notes", "notepad");
        var other = new WindowInfo(99, "Chat with Ana", "chat", "Window", new Area(0, 0, 300, 300));
        bench.Desktop.OnInput = what => { if (what == "type c") bench.Desktop.Focus(other); };

        var outcome = await bench.Hands.TypeAsync(bench.Ask(), "abcdef", null, null, null, default);

        outcome.Content.Should().Contain("after 3 characters");
        bench.Desktop.Log.Should().Equal("type a", "type b", "type c");
    }

    // ---- what is off limits --------------------------------------------------------------------

    [Theory]
    [InlineData("Windows PowerShell", "windowsterminal", "CASCADIA_HOSTING_WINDOW_CLASS", false, "is a terminal")]
    [InlineData("build.bat", "build", "ConsoleWindowClass", false, "is a terminal")]
    [InlineData("Task Manager", "taskmgr", "Window", true, "runs as administrator")]
    [InlineData("Assistant - Google Chrome", "chrome", "Chrome_WidgetWin_1", false, "the page the person talks to you on")]
    [InlineData("Assistant", "msedge", "Chrome_WidgetWin_1", false, "the page the person talks to you on")]
    public async Task A_window_off_limits_takes_no_click_no_key_and_no_text(string title, string program, string type, bool elevated, string why)
    {
        using var bench = new Bench();
        bench.Desktop.Put(title, program, elevated: elevated, type: type);
        var call = await bench.LookedAsync();

        ToolOutcome[] outcomes =
        [
            await Click(bench, call, 500, 500),
            await bench.Hands.TypeAsync(call, "hello", null, null, null, default),
            await bench.Hands.PressAsync(call, "Enter", null, default),
            await bench.Hands.ScrollAsync(call, "down", null, default),
        ];

        outcomes.Should().AllSatisfy(o => o.Content.Should().Contain(why));
        bench.Desktop.Log.Should().OnlyContain(l => l.StartsWith("move", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Assistants of the year - Google Chrome", "chrome")]
    [InlineData("Assistant - Notepad", "notepad")]
    [InlineData("News - Google Chrome", "chrome")]
    public async Task Another_page_or_program_is_not_the_chat(string title, string program)
    {
        using var bench = new Bench();
        bench.Desktop.Put(title, program);

        (await bench.Hands.TypeAsync(bench.Ask(), "a", null, null, null, default)).IsError.Should().BeFalse();
    }

    [Fact]
    public async Task A_click_on_a_window_behind_that_is_off_limits_is_refused()
    {
        using var bench = new Bench();
        bench.Desktop.Put("cmd", "cmd", new Area(0, 0, 200, 200));
        bench.Desktop.Put("Notes", "notepad", new Area(500, 500, 200, 200));
        var call = bench.Ask();
        await bench.Hands.LookAtMonitorAsync(call, 1, default);
        bench.Reads();

        (await Click(bench, call, 100, 100)).Content.Should().Contain("is a terminal");
        bench.Desktop.Log.Should().NotContain(l => l.StartsWith("click", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("cmd.exe")]
    [InlineData("Windows PowerShell")]
    [InlineData("Terminal")]
    [InlineData(@"C:\Windows\System32\cmd.exe")]
    public async Task A_terminal_is_not_opened(string name)
    {
        using var bench = new Bench();

        (await bench.Hands.OpenAsync(bench.Ask(), name, default)).Content.Should().Contain("is a terminal");
        bench.Desktop.Log.Should().BeEmpty();
    }

    // ---- windows and programs ------------------------------------------------------------------

    [Fact]
    public async Task A_program_is_opened_and_its_window_shown()
    {
        using var bench = new Bench();
        bench.Desktop.Put("Notes", "notepad");
        bench.Desktop.Installed["Settings"] = new WindowInfo(50, "Settings", "systemsettings", "Window", new Area(0, 0, 600, 500));

        var outcome = await bench.Hands.OpenAsync(bench.Ask(), "Settings", default);

        outcome.Content.Should().Be("Started Settings. The picture shows the window in front, 'Settings' (systemsettings).");
    }

    [Fact]
    public async Task A_program_slow_to_show_itself_is_said_so_and_not_started_twice()
    {
        using var bench = new Bench();
        bench.Desktop.Put("Notes", "notepad");
        bench.Desktop.Installed["Settings"] = new WindowInfo(50, "Settings", "systemsettings", "Window", new Area(0, 0, 600, 500));
        bench.Desktop.Slow = true;
        var call = await bench.LookedAsync();

        (await bench.Hands.OpenAsync(call, "Settings", default)).Content.Should().Be(
            "Started Settings. The screen did not change. It has shown no window yet: wait for it before opening it again.");
        (await bench.Hands.OpenAsync(call, "Settings", default)).Content.Should().Contain("not done again");
        bench.Desktop.Log.Should().ContainSingle(l => l == "open Settings");
    }

    [Fact]
    public async Task A_copy_that_shows_nothing_is_said_to_have_come_or_not()
    {
        using var bench = new Bench();
        bench.Desktop.Put("Notes", "notepad");
        var call = await bench.LookedAsync();

        (await bench.Hands.PressAsync(call, "Ctrl+C", null, default)).Content.Should().Be(
            "Pressed Ctrl+C. Nothing was copied. The screen did not change. Copying and saving often show nothing.");
        bench.Desktop.OnInput = what => { if (what == "c down") bench.Desktop.Board.Copy(new() { Text = "Rent 640" }); };
        (await bench.Hands.PressAsync(bench.Ask("t2"), "Ctrl+C", null, default)).Content.Should().StartWith("Pressed Ctrl+C. In your clipboard as 1, 8 characters: \"Rent 640\".");
    }

    [Fact]
    public async Task A_wait_longer_than_one_call_waits_says_how_long_it_was()
    {
        using var bench = new Bench();
        bench.Desktop.Put("Notes", "notepad");
        var call = await bench.LookedAsync();

        (await bench.Hands.WaitAsync(call, 60, default)).Content.Should().StartWith("Waited 15 seconds, the most one call waits.");
    }

    [Fact]
    public async Task For_a_program_that_is_not_there_those_that_are_are_named()
    {
        using var bench = new Bench();
        foreach (var name in (string[])["Notepad", "Windows Terminal", "Calculator"])
            bench.Desktop.Installed[name] = new WindowInfo(50, name, name, "Window", default);

        (await bench.Hands.OpenAsync(bench.Ask(), "Nothing", default)).Content.Should().Be(
            "There is no program called 'Nothing' on this computer. Its programs are: Calculator, Notepad.", "what is off limits is not offered");
    }

    [Theory]
    [InlineData("budget", "bring Budget 2026 - Excel")]
    [InlineData("notepad", "bring Notes")]
    public async Task A_window_is_switched_to_by_part_of_its_title_or_its_program(string name, string did)
    {
        using var bench = new Bench();
        bench.Desktop.Put("Budget 2026 - Excel", "excel");
        bench.Desktop.Put("Notes", "notepad");
        bench.Desktop.Put("Mail", "outlook");

        (await bench.Hands.SwitchAsync(bench.Ask(), name, default)).IsError.Should().BeFalse();
        bench.Desktop.Log.Should().Equal(did);
    }

    [Fact]
    public async Task Two_windows_of_a_name_are_both_named_and_neither_brought()
    {
        using var bench = new Bench();
        bench.Desktop.Put("Report one", "word");
        bench.Desktop.Put("Report two", "word");

        (await bench.Hands.SwitchAsync(bench.Ask(), "report", default)).Content.Should().Contain("Report one").And.Contain("Report two");
        bench.Desktop.Log.Should().BeEmpty();
    }

    [Fact]
    public async Task Windows_of_one_title_are_told_apart_by_a_number_that_stays_theirs()
    {
        using var bench = new Bench();
        var first = bench.Desktop.Put("Untitled", "notepad");
        var second = bench.Desktop.Put("Untitled", "notepad");

        (await bench.Hands.SwitchAsync(bench.Ask(), "notepad", default)).Content.Should().Contain("'Untitled #1'").And.Contain("'Untitled #2'");
        await bench.Hands.SwitchAsync(bench.Ask(), "Untitled #1", default);
        bench.Desktop.Focused().Should().Be(first);
        await bench.Hands.SwitchAsync(bench.Ask(), "Untitled #2", default);
        bench.Desktop.Focused().Should().Be(second);
    }

    [Fact]
    public async Task A_window_Windows_keeps_back_is_said_and_never_taken_for_switched()
    {
        using var bench = new Bench();
        bench.Desktop.Put("Notes", "notepad");
        bench.Desktop.Put("Mail", "outlook");
        bench.Desktop.Brings = false;

        var outcome = await bench.Hands.SwitchAsync(bench.Ask(), "Notes", default);

        outcome.IsError.Should().BeTrue();
        outcome.Content.Should().Contain("did not bring");
    }

    [Theory]
    [InlineData("example.com", "address https://example.com/")]
    [InlineData("http://192.168.1.1/x", "address http://192.168.1.1/x")]
    public async Task A_web_address_is_opened(string address, string did)
    {
        using var bench = new Bench();

        await bench.Hands.OpenAddressAsync(bench.Ask(), address, default);
        bench.Desktop.Log.Should().Equal(did);
    }

    [Fact]
    public async Task With_nothing_to_open_an_address_the_model_is_told_and_never_that_it_was_opened()
    {
        using var bench = new Bench();
        bench.Desktop.Browses = false;

        (await bench.Hands.OpenAddressAsync(bench.Ask(), "example.com", default)).IsError.Should().BeTrue();
    }

    [Theory]
    [InlineData("file:///C:/secret.txt")]
    [InlineData("ms-settings://display")]
    public async Task What_is_no_web_address_is_not_opened(string address)
    {
        using var bench = new Bench();

        (await bench.Hands.OpenAddressAsync(bench.Ask(), address, default)).IsError.Should().BeTrue();
        bench.Desktop.Log.Should().BeEmpty();
    }

    [Theory]
    [InlineData(@"\nSee you soon", "\nSee you soon")]
    [InlineData(@"Photos 2026\n", "Photos 2026\n")]
    [InlineData("two\nlines", "two\nlines")]
    [InlineData(@"C:\Users\ana\notes.txt", @"C:\Users\ana\notes.txt")]
    [InlineData(@"\\nas\notes", @"\\nas\notes")]
    public void A_line_break_the_model_spells_out_is_one_and_a_path_stays_a_path(string said, string meant) => Operator.Meant(said).Should().Be(meant);
}
