using TheKrystalShip.Agent.Mcp;
using TheKrystalShip.Desktop.Screen;
using TheKrystalShip.Desktop.Tools;

namespace Desktop.Tests;

/// <summary>That a text arrives whole, once, and in the right place, and that the answer says where it went.</summary>
public class TypingTests
{
    private static readonly Area Place = new(100, 100, 400, 200);

    private static ControlInfo A(string name, ControlKind kind, int x, int y, int width = 80, int height = 20) => new(name, kind, new Area(x, y, width, height));

    private static string Typed(Bench bench) => string.Concat(bench.Desktop.Log.Where(l => l.StartsWith("type ", StringComparison.Ordinal)).Select(l => l[5..]));

    private static Task<ToolOutcome> Click(Bench bench, CallMeta call, string target, int[]? box = null) =>
        bench.Hands.ClickAsync(call, target, box, MouseButton.Left, 1, "Clicked.", null, default);

    // A window with two fields, the first with the keyboard, which come to hold what is typed: whole, or as the program makes of it.
    private static WindowInfo Form(Bench bench, Func<string, string?>? holds = null)
    {
        var window = bench.Desktop.Put("Order", "shop", Place);
        string[] held = ["", ""];
        var at = 0;
        void Say() => bench.Desktop.Says[window.Id] =
        [
            A("Name", ControlKind.Field, 120, 120) with { Focused = at == 0, Value = holds is null ? held[0] : holds(held[0]) },
            A("Tickets", ControlKind.Field, 120, 160) with { Focused = at == 1, Value = held[1] },
        ];
        Say();
        bench.Desktop.OnInput = what =>
        {
            if (what.StartsWith("move ", StringComparison.Ordinal))
                at = int.Parse(what.Split(',')[1]) < 150 ? 0 : 1;
            if (what.StartsWith("type ", StringComparison.Ordinal))
                held[at] += what[5..];
            Say();
        };
        return window;
    }

    // ---- what the field says -------------------------------------------------------------------

    [Fact]
    public async Task A_field_that_holds_the_text_is_said_to_have_it()
    {
        using var bench = new Bench();
        Form(bench);
        var call = await bench.LookedAsync();

        (await bench.Hands.TypeAsync(call, "Ana Ruiz", "Name", null, null, default)).Content.Should().StartWith("Typed it into 'Name'. ");
    }

    [Theory]
    [InlineData("25/12/2026", "Typed it into 'Name', which now holds \"25/12/2026\".")]
    [InlineData("", "Typed it into 'Name', which is empty now.")]
    [InlineData(null, "Typed it into 'Name'. ")]
    [InlineData("A letter so long that its first words say nothing of what became of those that were typed at its end", "Typed it into 'Name', where it does not stand exactly as it was typed.")]
    public async Task A_field_that_holds_something_else_is_quoted_and_one_that_cannot_say_is_not_doubted(string? holds, string said)
    {
        using var bench = new Bench();
        Form(bench, typed => typed.Length == 0 ? "" : holds);
        var call = await bench.LookedAsync();
        bench.Desktop.Shade++;

        (await bench.Hands.TypeAsync(call, "251226", "Name", null, null, default)).Content.Should().StartWith(said);
    }

    [Fact]
    public async Task Lines_are_the_same_however_they_are_broken()
    {
        using var bench = new Bench();
        Form(bench, typed => typed.Length < 2 ? "" : "a\r\n  b");
        var call = await bench.LookedAsync();

        (await bench.Hands.TypeAsync(call, "a\nb", "Name", null, null, default)).Content.Should().StartWith("Typed it into 'Name'. ");
    }

    [Theory]
    [InlineData("Dear Ana,\r\nThe keys are under the mat.", 200, "\nSee you soon")]
    [InlineData("Dear Ana,\r\n", 200, "See you soon")]
    [InlineData("", 200, "See you soon")]
    [InlineData(null, 200, "\nSee you soon")]
    [InlineData("Dear Ana,", 20, "See you soon")]
    public async Task At_the_end_it_goes_behind_all_that_is_there_and_onto_a_line_of_its_own_where_there_are_several(string? holds, int height, string typed)
    {
        using var bench = new Bench();
        var window = bench.Desktop.Put("Letter", "notepad", Place);
        bench.Desktop.Says[window.Id] = [A("Text", ControlKind.Field, 100, 100, 400, height) with { Focused = true, Value = holds }];
        var call = await bench.LookedAsync();

        await bench.Hands.TypeAsync(call, "See you soon", null, "the last line", null, default);

        string[] keys = ["ctrl down", "end down", "end up", "ctrl up"], line = typed[0] == '\n' ? ["enter down", "enter up"] : [];
        bench.Desktop.Log.Should().ContainInConsecutiveOrder([.. keys, .. line, "type S"]);
        Typed(bench).Should().Be("See you soon");
    }

    // A letter with the keyboard, which comes to hold what is typed at the place the arrows took the cursor to.
    private static void Letter(Bench bench, string? holds, int height = 200)
    {
        var window = bench.Desktop.Put("Letter", "notepad", Place);
        var at = 0;
        void Say() => bench.Desktop.Says[window.Id] = [A("Text", ControlKind.Field, 100, 100, 400, height) with { Focused = true, Value = holds?.Replace("\n", "\r\n") }];
        Say();
        bench.Desktop.OnInput = what =>
        {
            if (what == "right down")
                at++;
            if ((what == "enter down" ? "\n" : what.StartsWith("type ", StringComparison.Ordinal) ? what[5..] : null) is { } typed)
                holds = holds?.Insert(at++, typed);
            Say();
        };
    }

    [Theory]
    [InlineData("Dear Ana,", "Dear Ana,", "Dear Ana,\nSee you soon\nThe keys are\nunder the mat.")]
    [InlineData("dear ana", "Dear Ana,", "Dear Ana,\nSee you soon\nThe keys are\nunder the mat.")]
    [InlineData("under the mat.", "under the mat.", "Dear Ana,\nThe keys are\nunder the mat.\nSee you soon")]
    public async Task Below_a_line_it_goes_onto_a_new_one(string below, string line, string becomes)
    {
        using var bench = new Bench();
        Letter(bench, "Dear Ana,\nThe keys are\nunder the mat.");
        var call = await bench.LookedAsync();

        (await bench.Hands.TypeAsync(call, "See you soon\n", null, below, null, default)).Content.Should().StartWith($"Typed it into 'Text', below '{line}'. ");

        bench.Desktop.Controls(bench.Desktop.Focused()!)[0].Value.Should().Be(becomes.Replace("\n", "\r\n"));
    }

    [Theory]
    [InlineData("Dear Ana,\nMilk\nMilk", 200, "Milk", "2 lines there read 'Milk', so nothing was typed. Click the line")]
    [InlineData("Dear Ana,\nMilk", 200, "Eggs", "No line there reads 'Eggs', so nothing was typed.")]
    [InlineData(null, 200, "Milk", "This window does not say what lines stand in it, so nothing was typed. Click the line 'Milk', press End")]
    [InlineData("Milk", 20, "Milk", "This window does not say what lines stand in it, so nothing was typed.")]
    public async Task Below_a_line_that_is_not_the_one_of_its_kind_nothing_is_typed(string? holds, int height, string below, string said)
    {
        using var bench = new Bench();
        Letter(bench, holds, height);
        var call = await bench.LookedAsync();

        (await bench.Hands.TypeAsync(call, "Bread", null, below, null, default)).Content.Should().StartWith(said);

        Typed(bench).Should().BeEmpty();
    }

    [Theory]
    [InlineData]
    [InlineData("Enter")]
    [InlineData("End", "Enter")]
    public async Task After_scrolling_a_text_nothing_is_written_at_the_cursor_that_stayed_behind(params string[] keys)
    {
        using var bench = new Bench();
        Letter(bench, "Dear Ana,\nMilk");
        var call = await bench.LookedAsync();
        await bench.Hands.ScrollAsync(call, "down", null, default);
        foreach (var key in keys)
        {
            bench.Reads();
            (await bench.Hands.PressAsync(call, key, null, default)).Content.Should().StartWith(key == "Enter" ? "Scrolling did not move the cursor, so nothing was pressed. To add a line, use type_text with below" : "Pressed");
        }

        bench.Reads();
        (await bench.Hands.TypeAsync(call, "Bread", null, null, null, default)).Content.Should().StartWith("Scrolling did not move the cursor, so nothing was typed.");
        Typed(bench).Should().BeEmpty();

        (await bench.Hands.TypeAsync(call, "Bread", null, "the last line", null, default)).Content.Should().StartWith("Typed it into 'Text'");
        (await bench.Hands.TypeAsync(call, "!", null, null, null, default)).Content.Should().StartWith("Typed it into 'Text'");
    }

    [Theory]
    [InlineData("Dear Ana,\nMilk", "a click")]
    [InlineData("Dear Ana,\nMilk", "Ctrl+End")]
    [InlineData("On my way", null)]
    public async Task Once_the_cursor_was_moved_and_in_what_holds_one_line_it_is_written(string holds, string? moved)
    {
        using var bench = new Bench();
        Letter(bench, holds);
        var call = await bench.LookedAsync();
        await bench.Hands.ScrollAsync(call, "down", null, default);
        bench.Reads();
        if (moved is not null)
            await (moved == "a click" ? Click(bench, call, "Text") : bench.Hands.PressAsync(call, moved, null, default));
        bench.Reads();

        await bench.Hands.PressAsync(call, "Enter", null, default);
        bench.Reads();
        await bench.Hands.TypeAsync(call, "a", null, null, null, default);

        bench.Desktop.Log.Should().Contain("enter down");
        Typed(bench).Should().Be("a");
    }

    // ---- once ----------------------------------------------------------------------------------

    [Fact]
    public async Task The_same_text_is_not_typed_into_the_same_field_twice()
    {
        using var bench = new Bench();
        Form(bench);
        var call = await bench.LookedAsync();
        await bench.Hands.TypeAsync(call, "Ana", "Name", null, null, default);

        foreach (var field in (string?[])["Name", null])
        {
            bench.Reads();
            (await bench.Hands.TypeAsync(call, "Ana", field, null, null, default)).Content.Should().Contain("'Name' holds this text already");
        }

        Typed(bench).Should().Be("Ana");
    }

    [Fact]
    public async Task It_is_typed_again_after_another_action_and_into_another_field()
    {
        using var bench = new Bench();
        Form(bench);
        var call = await bench.LookedAsync();
        await bench.Hands.TypeAsync(call, "2", "Name", null, null, default);
        bench.Reads();
        await bench.Hands.TypeAsync(call, "2", "Tickets", null, null, default);
        bench.Reads();
        await bench.Hands.PressAsync(call, "Enter", null, default);
        bench.Reads();
        await bench.Hands.TypeAsync(call, "2", "Tickets", null, null, default);

        Typed(bench).Should().Be("222");
    }

    // ---- where it goes -------------------------------------------------------------------------

    [Fact]
    public async Task The_box_a_file_is_renamed_in_is_a_field_by_the_file_s_name_and_by_its_column_s()
    {
        foreach (var field in (string?[])["Name", "New folder", null])
        {
            using var bench = new Bench();
            var window = bench.Desktop.Put("Documents", "explorer", Place);
            bench.Desktop.Says[window.Id] =
            [
                A("Name", ControlKind.Button, 120, 100, 150), A("Type", ControlKind.Button, 280, 100), A("New folder", ControlKind.Item, 120, 130, 300) with { Opens = true, Selected = true },
                A("New folder", ControlKind.Field, 125, 130) with { Focused = true, Value = "New folder" }, A("Type", ControlKind.Field, 300, 130) with { Value = "File folder" },
            ];
            var call = bench.Ask();
            (await bench.Hands.LookAsync(call, default)).Content.Should().Contain("(has the cursor) = \"New folder\"").And.NotContain("File folder");
            bench.Reads();

            await bench.Hands.TypeAsync(call, "Trip", field, null, null, default);

            Typed(bench).Should().Be("Trip");
            (await bench.Hands.TypeAsync(call, "Trip", "Type", null, null, default)).Content.Should().Be("'Type' is no field, so nothing was typed. The cursor is in 'New folder #2': leave field out to type there.");
            bench.Desktop.Log.Should().NotContain(l => l.StartsWith("click", StringComparison.Ordinal), "it has the keyboard, and a click beside it would end the renaming");
        }
    }

    [Theory]
    [InlineData("Name", "Name")]
    [InlineData("Name input field", "Name")]
    public async Task In_a_window_that_names_nothing_a_field_is_typed_into_once_it_was_clicked(string clicked, string field)
    {
        using var bench = new Bench();
        bench.Desktop.Put("Tickets", "firefox", Place);
        var call = await bench.LookedAsync();
        (await bench.Hands.TypeAsync(call, "Ana", field, null, null, default)).Content.Should().Contain($"Click '{field}' first").And.NotContain("box_2d");

        await Click(bench, call, clicked, [100, 100, 200, 300]);
        bench.Reads();
        await bench.Hands.TypeAsync(call, "Ana", field, null, null, default);
        bench.Reads();
        (await bench.Hands.TypeAsync(call, "2", "Tickets", null, null, default)).Content.Should().Contain("Click 'Tickets' first");

        Typed(bench).Should().Be("Ana");
    }

    [Fact]
    public async Task In_a_window_that_names_nothing_a_text_is_not_typed_into_another_field_than_was_clicked()
    {
        using var bench = new Bench();
        bench.Desktop.Put("Tickets", "firefox", Place);
        var call = await bench.LookedAsync();
        await Click(bench, call, "Name", [100, 100, 200, 300]);
        bench.Reads();

        (await bench.Hands.TypeAsync(call, "2", "Tickets", null, null, default)).Content.Should().Contain("Click 'Tickets' first");

        Typed(bench).Should().BeEmpty();
    }

    [Fact]
    public async Task Where_nothing_is_named_a_click_that_changed_little_says_what_one_click_does_not_do()
    {
        using var bench = new Bench();
        bench.Desktop.Put("Files", "pcmanfm", new Area(0, 0, 1000, 800));
        var call = await bench.LookedAsync();
        bench.Desktop.OnInput = _ => bench.Desktop.Patches[new Area(100, 100, 64, 64)] = 90;

        (await Click(bench, call, "Documents", [120, 100, 200, 170])).Content.Should().StartWith("Clicked once. One click only selects a file or a folder: open_item opens it. The picture");
        bench.Reads();
        (await Click(bench, call, "Documents", [120, 100, 200, 170])).Content.Should().StartWith(
            "Clicked. The screen did not change. If 'Documents' is a file or a folder, it is selected and not open: open_item opens it.");
        bench.Reads();
        bench.Desktop.OnInput = _ => bench.Desktop.Shade = 200;

        (await Click(bench, call, "Next", [500, 500, 600, 600])).Content.Should().StartWith("Clicked. The picture");
    }

    // ---- the person's hands --------------------------------------------------------------------

    [Fact]
    public async Task A_key_the_person_lets_go_of_in_time_is_waited_for()
    {
        using var bench = new Bench();
        Form(bench);
        var call = await bench.LookedAsync();
        var until = bench.Clock.GetUtcNow() + TimeSpan.FromSeconds(1);
        bench.Desktop.Holds = () => bench.Clock.GetUtcNow() < until ? ["Ctrl"] : [];

        await bench.Hands.TypeAsync(call, "Ana", "Name", null, null, default);

        Typed(bench).Should().Be("Ana");
    }

    [Fact]
    public async Task While_the_person_holds_a_key_nothing_is_done()
    {
        using var bench = new Bench();
        Form(bench);
        var call = await bench.LookedAsync();
        bench.Desktop.Holds = () => ["Ctrl", "Shift"];

        (await bench.Hands.TypeAsync(call, "Ana", "Name", null, null, default)).Content.Should().Be("The person is holding Ctrl and Shift, so nothing was typed.");
        (await bench.Hands.PressAsync(call, "Enter", null, default)).Content.Should().Contain("nothing was pressed");
        (await Click(bench, call, "Tickets")).Content.Should().Contain("nothing was clicked");
        (await bench.Hands.ScrollAsync(call, "down", null, default)).Content.Should().Contain("nothing was scrolled");
        (await bench.Hands.DragAsync(call, 100, 100, 200, 200, default)).Content.Should().Contain("nothing was dragged");

        bench.Desktop.Log.Should().BeEmpty();
    }

    [Fact]
    public async Task A_key_pressed_halfway_ends_the_typing_and_the_answer_says_how_far_it_came()
    {
        using var bench = new Bench();
        Form(bench);
        var call = await bench.LookedAsync();
        bench.Desktop.Holds = () => Typed(bench).Length >= 3 ? ["Alt"] : [];

        (await bench.Hands.TypeAsync(call, "Ana Ruiz", "Name", null, null, default)).Content.Should().Be("The person is holding Alt, so only the first 3 of 8 characters were typed.");
    }

    [Fact]
    public async Task The_stop_is_heard_while_a_key_is_waited_for()
    {
        using var bench = new Bench();
        Form(bench);
        var call = await bench.LookedAsync();
        bench.Desktop.Holds = () =>
        {
            bench.Stop.Pull();
            return ["Ctrl"];
        };

        (await bench.Hands.TypeAsync(call, "Ana", "Name", null, null, default)).Terminate.Should().BeTrue();

        Typed(bench).Should().BeEmpty();
    }

    // ---- the names of keys ---------------------------------------------------------------------

    [Theory]
    [InlineData("Alt+Left Arrow", "alt", "left")]
    [InlineData("{Enter}", "enter")]
    [InlineData("{BackSpace}", "backspace")]
    [InlineData("Ctrl + Page Down", "ctrl", "pagedown")]
    [InlineData("Ctrl+-", "ctrl", "-")]
    [InlineData("{", "{")]
    public void A_key_is_known_by_the_names_others_give_it(string keys, params string[] chord) => Operator.Chord(keys).Should().Equal(chord);
}
