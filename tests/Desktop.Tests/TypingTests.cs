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
        bench.Hands.ClickAsync(call, target, box, MouseButton.Left, 1, "Clicked.", default);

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

        (await bench.Hands.TypeAsync(call, "Ana Ruiz", "Name", default)).Content.Should().StartWith("Typed it into 'Name'. ");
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

        (await bench.Hands.TypeAsync(call, "251226", "Name", default)).Content.Should().StartWith(said);
    }

    [Fact]
    public async Task Lines_are_the_same_however_they_are_broken()
    {
        using var bench = new Bench();
        Form(bench, typed => typed.Length < 2 ? "" : "a\r\n  b");
        var call = await bench.LookedAsync();

        (await bench.Hands.TypeAsync(call, "a\nb", "Name", default)).Content.Should().StartWith("Typed it into 'Name'. ");
    }

    // ---- once ----------------------------------------------------------------------------------

    [Fact]
    public async Task The_same_text_is_not_typed_into_the_same_field_twice()
    {
        using var bench = new Bench();
        Form(bench);
        var call = await bench.LookedAsync();
        await bench.Hands.TypeAsync(call, "Ana", "Name", default);

        foreach (var field in (string?[])["Name", null])
        {
            bench.Reads();
            (await bench.Hands.TypeAsync(call, "Ana", field, default)).Content.Should().Contain("'Name' holds this text already");
        }

        Typed(bench).Should().Be("Ana");
    }

    [Fact]
    public async Task It_is_typed_again_after_another_action_and_into_another_field()
    {
        using var bench = new Bench();
        Form(bench);
        var call = await bench.LookedAsync();
        await bench.Hands.TypeAsync(call, "2", "Name", default);
        bench.Reads();
        await bench.Hands.TypeAsync(call, "2", "Tickets", default);
        bench.Reads();
        await bench.Hands.PressAsync(call, "Enter", default);
        bench.Reads();
        await bench.Hands.TypeAsync(call, "2", "Tickets", default);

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

            await bench.Hands.TypeAsync(call, "Trip", field, default);

            Typed(bench).Should().Be("Trip");
            (await bench.Hands.TypeAsync(call, "Trip", "Type", default)).Content.Should().Be("'Type' is no field, so nothing was typed. The cursor is in 'New folder #2': leave field out to type there.");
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
        (await bench.Hands.TypeAsync(call, "Ana", field, default)).Content.Should().Contain($"Click '{field}' first").And.NotContain("box_2d");

        await Click(bench, call, clicked, [100, 100, 200, 300]);
        bench.Reads();
        await bench.Hands.TypeAsync(call, "Ana", field, default);
        bench.Reads();
        (await bench.Hands.TypeAsync(call, "2", "Tickets", default)).Content.Should().Contain("Click 'Tickets' first");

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

        (await bench.Hands.TypeAsync(call, "2", "Tickets", default)).Content.Should().Contain("Click 'Tickets' first");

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

        await bench.Hands.TypeAsync(call, "Ana", "Name", default);

        Typed(bench).Should().Be("Ana");
    }

    [Fact]
    public async Task While_the_person_holds_a_key_nothing_is_done()
    {
        using var bench = new Bench();
        Form(bench);
        var call = await bench.LookedAsync();
        bench.Desktop.Holds = () => ["Ctrl", "Shift"];

        (await bench.Hands.TypeAsync(call, "Ana", "Name", default)).Content.Should().Be("The person is holding Ctrl and Shift, so nothing was typed.");
        (await bench.Hands.PressAsync(call, "Enter", default)).Content.Should().Contain("nothing was pressed");
        (await Click(bench, call, "Tickets")).Content.Should().Contain("nothing was clicked");
        (await bench.Hands.ScrollAsync(call, 500, 500, "down", 2, default)).Content.Should().Contain("nothing was scrolled");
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

        (await bench.Hands.TypeAsync(call, "Ana Ruiz", "Name", default)).Content.Should().Be("The person is holding Alt, so only the first 3 of 8 characters were typed.");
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

        (await bench.Hands.TypeAsync(call, "Ana", "Name", default)).Terminate.Should().BeTrue();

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
