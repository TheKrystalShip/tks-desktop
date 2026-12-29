using TheKrystalShip.Agent.Mcp;
using TheKrystalShip.Desktop.Screen;

namespace Desktop.Tests;

public class ClickByNameTests
{
    private static readonly Area Place = new(100, 100, 400, 200);

    private static ControlInfo A(string name, ControlKind kind, int x, int y, int width = 40, int height = 20) => new(name, kind, new Area(x, y, width, height));

    private static Task<ToolOutcome> Click(Bench bench, CallMeta call, string target, int[]? box = null, int count = 1) =>
        bench.Hands.ClickAsync(call, target, box, MouseButton.Left, count, count == 1 ? "Clicked." : "Double-clicked.", null, default);

    private static WindowInfo Calculator(Bench bench)
    {
        var window = bench.Desktop.Put("Calculator", "calculator", Place);
        bench.Desktop.Says[window.Id] = [A("Three", ControlKind.Button, 200, 200), A("Seven", ControlKind.Button, 100, 150), A("Display is 0", ControlKind.Text, 100, 110)];
        return window;
    }

    private static int Clicks(Bench bench) => bench.Desktop.Log.Count(l => l.StartsWith("click", StringComparison.Ordinal));

    [Fact]
    public async Task A_picture_comes_with_the_names_of_what_is_on_it()
    {
        using var bench = new Bench();
        Calculator(bench);

        (await bench.Hands.LookAsync(bench.Ask(), default)).Content.Should().Contain("<on_screen>\nButtons: Three; Seven\nText: Display is 0\n</on_screen>");
    }

    [Fact]
    public async Task A_thing_is_clicked_where_its_program_says_it_is_whatever_the_box()
    {
        using var bench = new Bench();
        Calculator(bench);
        var call = await bench.LookedAsync();

        await Click(bench, call, "Three", [0, 0, 10, 10]);

        bench.Desktop.Log.Should().Contain("move 220,210").And.Contain("click Left x1");
    }

    [Fact]
    public async Task It_is_clicked_where_it_is_at_that_moment()
    {
        using var bench = new Bench();
        var window = Calculator(bench);
        var call = await bench.LookedAsync();
        bench.Desktop.Says[window.Id] = [A("Three", ControlKind.Button, 300, 250)];

        await Click(bench, call, "Three");

        bench.Desktop.Log.Should().Contain("move 320,260");
    }

    [Fact]
    public async Task A_name_that_is_not_there_is_not_clicked_and_the_answer_says_what_stands_at_the_box()
    {
        using var bench = new Bench();
        Calculator(bench);
        var call = await bench.LookedAsync();

        (await Click(bench, call, "4")).Content.Should().Contain("Nothing on the screen is called '4'");
        bench.Reads();
        // The box around the middle of Seven.
        (await Click(bench, call, "4", [250, 0, 350, 100])).Content.Should().Contain("what stands at that box is 'Seven'");

        Clicks(bench).Should().Be(0);
    }

    [Theory]
    [InlineData("Pause button in the bottom player bar", "Pause", true)]
    [InlineData("Spotify tab in the sidebar", "Spotify – Liked Songs", true)]
    [InlineData("(2.311) reviews count link", "2.311 Reseñas", true)]
    [InlineData("the button to save the document", "Don't Save", false)]
    [InlineData("the button to save the document", "Save a copy elsewhere", false)]
    [InlineData("the big green button", "Delete", false)]
    public async Task A_description_is_taken_for_what_stands_at_its_box_when_nothing_fits_it_better(string said, string there, bool clicked)
    {
        using var bench = new Bench();
        var window = bench.Desktop.Put("Player", "firefox", Place);
        bench.Desktop.Says[window.Id] = [A(there, ControlKind.Button, 100, 150), A("Save", ControlKind.Button, 300, 150), A("Home", ControlKind.Button, 300, 200)];
        var call = await bench.LookedAsync();

        (await Click(bench, call, said, [250, 0, 350, 100])).Content.Should().Contain(clicked ? $"Clicked '{there}'" : "so nothing was clicked");

        Clicks(bench).Should().Be(clicked ? 1 : 0);
    }

    [Fact]
    public async Task What_the_program_does_not_name_is_clicked_at_its_box()
    {
        using var bench = new Bench();
        Calculator(bench);
        var call = await bench.LookedAsync();

        await Click(bench, call, "the logo", [900, 900, 1000, 1000]);

        bench.Desktop.Log.Should().Contain("move 480,290").And.Contain("click Left x1");
    }

    [Fact]
    public async Task A_window_that_names_nothing_takes_a_box_and_says_so()
    {
        using var bench = new Bench();
        bench.Desktop.Put("Game", "game", Place);
        var call = await bench.LookedAsync();

        (await Click(bench, call, "Play")).Content.Should().Contain("Give box_2d");
        bench.Reads();
        await Click(bench, call, "Play", [500, 500, 500, 500]);

        Clicks(bench).Should().Be(1);
    }

    // A list that selects what is clicked, as File Explorer does.
    private static FolderWindow Folder(Bench bench)
    {
        var window = bench.Desktop.Put("tester", "explorer", Place);
        var folder = A("Documents", ControlKind.Item, 120, 150, 300) with { Opens = true };
        bench.Desktop.Says[window.Id] = [folder, A("Pictures", ControlKind.Item, 120, 180, 300)];
        bench.Desktop.OnInput = what =>
        {
            if (!what.StartsWith("click", StringComparison.Ordinal)) return;
            bench.Desktop.Says[window.Id] = [folder with { Selected = true }, A("Pictures", ControlKind.Item, 120, 180, 300)];
            bench.Desktop.Shade += 40;
        };
        return new(window, folder);
    }

    private sealed record FolderWindow(WindowInfo Window, ControlInfo Folder);

    [Fact]
    public async Task One_click_on_a_folder_says_that_it_is_selected_and_not_opened()
    {
        using var bench = new Bench();
        Folder(bench);
        var call = await bench.LookedAsync();

        (await Click(bench, call, "Documents")).Content.Should().StartWith("Clicked 'Documents'. It is selected, and not opened: one click only selects it.");

        // Near the start of its line, not in the empty middle of it.
        bench.Desktop.Log.Should().Contain("move 180,160");
    }

    [Fact]
    public async Task One_click_that_did_open_the_folder_is_not_said_to_have_selected_it_only()
    {
        using var bench = new Bench();
        var (window, _) = Folder(bench);
        var selects = bench.Desktop.OnInput!;
        bench.Desktop.OnInput = what =>
        {
            selects(what);
            if (!what.StartsWith("click", StringComparison.Ordinal)) return;
            bench.Desktop.Open[0] = window with { Title = "Documents" };
            bench.Desktop.Focus(bench.Desktop.Open[0]);
        };

        (await Click(bench, await bench.LookedAsync(), "Documents")).Content.Should().StartWith("Clicked 'Documents'. It is selected now.");
    }

    [Fact]
    public async Task A_click_after_something_else_was_done_only_selects_again()
    {
        using var bench = new Bench();
        Folder(bench);
        var call = await bench.LookedAsync();

        await Click(bench, call, "Documents");
        bench.Reads();
        await bench.Hands.PressAsync(call, "Ctrl+C", null, default);
        bench.Reads();
        (await Click(bench, call, "Documents")).Content.Should().StartWith("Clicked 'Documents'.");
    }

    [Fact]
    public async Task Clicking_once_more_what_a_click_selected_opens_it()
    {
        using var bench = new Bench();
        Folder(bench);
        var call = await bench.LookedAsync();

        await Click(bench, call, "Documents");
        bench.Reads();
        (await Click(bench, call, "Documents")).Content.Should().StartWith("Double-clicked 'Documents'.");

        bench.Desktop.Log.Where(l => l.StartsWith("click", StringComparison.Ordinal)).Should().Equal("click Left x1", "click Left x2");
    }

    [Fact]
    public async Task What_was_selected_before_the_agent_clicked_it_is_clicked_once()
    {
        using var bench = new Bench();
        var (window, folder) = Folder(bench);
        bench.Desktop.Says[window.Id] = [folder with { Selected = true }];
        var call = await bench.LookedAsync();

        await Click(bench, call, "Documents");

        bench.Desktop.Log.Should().Contain("click Left x1").And.NotContain("click Left x2");
    }

    private static WindowInfo SaveAs(Bench bench, int height = 20)
    {
        var window = bench.Desktop.Put("Save As", "notepad", Place);
        bench.Desktop.Says[window.Id] = [A("Documents", ControlKind.Item, 120, 120) with { Focused = true }, A("File name:", ControlKind.Field, 200, 200, 100, height) with { Value = "*.txt" }];
        return window;
    }

    [Fact]
    public async Task Text_goes_into_the_field_that_is_named_over_what_its_one_line_held()
    {
        using var bench = new Bench();
        SaveAs(bench);
        var call = await bench.LookedAsync();

        await bench.Hands.TypeAsync(call, "ab", "File name", null, null, default);

        bench.Desktop.Log.Should().Equal("move 250,210", "move 250,210", "click Left x1", "ctrl down", "a down", "a up", "ctrl up", "type a", "type b");
    }

    [Fact]
    public async Task A_field_of_many_lines_keeps_what_it_holds()
    {
        using var bench = new Bench();
        SaveAs(bench, height: 90);
        var call = await bench.LookedAsync();

        await bench.Hands.TypeAsync(call, "ab", "File name", null, null, default);

        bench.Desktop.Log.Should().NotContain("ctrl down").And.Contain("type b");
    }

    [Fact]
    public async Task Text_typed_where_no_field_has_the_keyboard_says_where_it_went()
    {
        using var bench = new Bench();
        SaveAs(bench);
        var call = await bench.LookedAsync();
        bench.Desktop.OnInput = _ => bench.Desktop.Shade = 60;

        (await bench.Hands.TypeAsync(call, "ab", null, null, null, default)).Content.Should().StartWith("Typed it, but the keyboard is at 'Documents', which is no field.");
    }

    [Fact]
    public async Task A_search_box_with_suggestions_is_a_field_to_type_in()
    {
        using var bench = new Bench();
        var window = bench.Desktop.Put("Google", "msedge", Place);
        bench.Desktop.Says[window.Id] = [A("Search", ControlKind.Choice, 200, 200, 100) with { Focused = true, Value = "" }];
        var call = await bench.LookedAsync();
        bench.Desktop.OnInput = _ => bench.Desktop.Says[window.Id] = [A("Search", ControlKind.Choice, 200, 200, 100) with { Focused = true, Value = "ab" }];

        (await bench.Hands.TypeAsync(call, "ab", "Search", null, null, default)).Content.Should().StartWith("Typed it into 'Search'.");
    }

    [Fact]
    public async Task Only_a_field_is_typed_in()
    {
        using var bench = new Bench();
        SaveAs(bench);
        var call = await bench.LookedAsync();

        (await bench.Hands.TypeAsync(call, "ab", "Documents", null, null, default)).Content.Should().Contain("is no field, so nothing was typed");
        bench.Desktop.Log.Should().BeEmpty();
    }

    [Fact]
    public async Task A_program_that_opens_behind_a_notification_is_brought_forward()
    {
        using var bench = new Bench();
        var toast = bench.Desktop.Put("New notification", "shellexperiencehost", new Area(800, 600, 200, 100), shell: true);
        bench.Desktop.Installed["Notepad"] = new WindowInfo(9, "Untitled - Notepad", "notepad", "Notepad", Place);
        bench.Desktop.Behind = true;

        (await bench.Hands.OpenAsync(bench.Ask(), "Notepad", default)).Content.Should().Contain("the window in front, 'Untitled - Notepad'");

        bench.Desktop.Log.Should().Equal("open Notepad", "bring Untitled - Notepad");
        toast.Shell.Should().BeTrue();
    }

    [Fact]
    public async Task What_is_only_ever_selected_is_not_said_to_be_unopened()
    {
        using var bench = new Bench();
        var window = bench.Desktop.Put("Settings", "settings", Place);
        bench.Desktop.Says[window.Id] = [A("Dark", ControlKind.Item, 120, 150)];
        var call = await bench.LookedAsync();
        bench.Desktop.OnInput = _ =>
        {
            bench.Desktop.Says[window.Id] = [A("Dark", ControlKind.Item, 120, 150) with { Selected = true }];
            bench.Desktop.Shade = 60;
        };

        (await Click(bench, call, "Dark")).Content.Should().StartWith("Clicked 'Dark'. It is selected now.");
    }

    [Fact]
    public async Task A_switch_says_what_it_is_now()
    {
        using var bench = new Bench();
        var window = bench.Desktop.Put("Settings", "settings", Place);
        bench.Desktop.Says[window.Id] = [A("Dark mode", ControlKind.Check, 120, 150) with { On = false }];
        var call = await bench.LookedAsync();
        bench.Desktop.OnInput = what =>
        {
            if (!what.StartsWith("click", StringComparison.Ordinal)) return;
            bench.Desktop.Says[window.Id] = [A("Dark mode", ControlKind.Check, 120, 150) with { On = true }];
            bench.Desktop.Shade = 60;
        };

        (await Click(bench, call, "Dark mode")).Content.Should().StartWith("Clicked 'Dark mode'. It is on now.");
    }

    [Fact]
    public async Task What_is_greyed_out_is_not_clicked()
    {
        using var bench = new Bench();
        var window = bench.Desktop.Put("Notes", "notepad", Place);
        bench.Desktop.Says[window.Id] = [A("Undo", ControlKind.Menu, 120, 150) with { Enabled = false }];
        var call = await bench.LookedAsync();

        (await Click(bench, call, "Undo")).Content.Should().Contain("greyed out");
        Clicks(bench).Should().Be(0);
    }

    [Fact]
    public async Task Several_keys_of_one_step_are_clicked_one_after_the_other()
    {
        using var bench = new Bench();
        Calculator(bench);
        var call = await bench.LookedAsync();
        bench.Desktop.OnInput = what => { if (what.StartsWith("click", StringComparison.Ordinal)) bench.Desktop.Shade += 40; };

        await Click(bench, call, "Three");
        await Click(bench, call, "Seven");

        bench.Desktop.Log.Should().Contain("move 220,210").And.Contain("move 120,160");
        Clicks(bench).Should().Be(2);
    }

    [Fact]
    public async Task A_window_that_came_forward_in_the_same_step_is_not_clicked_in()
    {
        using var bench = new Bench();
        Calculator(bench);
        var call = await bench.LookedAsync();
        bench.Desktop.OnInput = what =>
        {
            if (!what.StartsWith("click", StringComparison.Ordinal)) return;
            bench.Desktop.OnInput = null;
            var asks = bench.Desktop.Put("Delete everything?", "calculator", Place);
            bench.Desktop.Says[asks.Id] = [A("Three", ControlKind.Button, 200, 200)];
            bench.Desktop.Shade = 60;
        };

        await Click(bench, call, "Three");
        (await Click(bench, call, "Three")).Content.Should().Contain("Another window has come to the front");

        Clicks(bench).Should().Be(1);
    }

    [Fact]
    public async Task A_thing_behind_another_window_is_not_clicked()
    {
        using var bench = new Bench();
        var window = Calculator(bench);
        var call = await bench.LookedAsync();
        bench.Desktop.Put("On top", "clock", new Area(190, 190, 100, 100));
        bench.Desktop.Focus(window);

        (await Click(bench, call, "Three")).Content.Should().Contain("is behind another window, 'On top' (clock)");
        Clicks(bench).Should().Be(0);
    }

    [Fact]
    public async Task A_window_that_is_off_limits_is_not_asked_what_it_holds()
    {
        using var bench = new Bench();
        var window = bench.Desktop.Put("Command Prompt", "cmd", Place, type: "ConsoleWindowClass");
        bench.Desktop.Says[window.Id] = [A("Text Area", ControlKind.Field, 120, 150) with { Value = "secret" }];

        (await bench.Hands.LookAsync(bench.Ask(), default)).Content.Should().NotContain("on_screen").And.NotContain("secret");
    }
}
