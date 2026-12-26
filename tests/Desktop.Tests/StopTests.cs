using TheKrystalShip.Desktop.Screen;
using TheKrystalShip.Desktop.Stop;
using TheKrystalShip.Testing;

namespace Desktop.Tests;

/// <summary>The emergency stop, wherever in the agent's work it lands: nothing more reaches the computer, and only a new instruction does.</summary>
public class StopTests
{
    private static readonly TimeSpan Ms = TimeSpan.FromMilliseconds(1);

    [Fact]
    public async Task In_the_middle_of_a_text_not_one_more_character_is_typed()
    {
        using var bench = new Bench();
        bench.Desktop.Put("Notes", "notepad");
        var typed = 0;
        // Pulled while the character is on its way, which is the soonest it can land.
        bench.Desktop.OnInput = what => { if (what.StartsWith("type ", StringComparison.Ordinal) && ++typed == 5) bench.Stop.Pull(); };

        var outcome = await bench.Hands.TypeAsync(bench.Ask(), new string('a', 4000), null, null, null, default);

        (outcome.Terminate, outcome.Content).Should().Be((true, EmergencyStop.StoppedText));
        typed.Should().Be(5);
    }

    [Fact]
    public async Task While_the_screen_is_looked_at_after_a_refusal_it_is_answered_as_a_stop()
    {
        using var bench = new Bench();
        bench.Desktop.Put("Notes", "notepad");
        bench.Desktop.OnSight = bench.Stop.Pull;

        // Nothing was seen in this turn, so the click is refused and the screen shown.
        var outcome = await bench.Hands.ClickAsync(bench.Ask(), "Save", null, MouseButton.Left, 1, "Clicked.", null, default);

        (outcome.Terminate, outcome.Content).Should().Be((true, EmergencyStop.StoppedText));
    }

    [Fact]
    public async Task In_the_middle_of_a_drag_the_button_is_let_go()
    {
        using var bench = new Bench();
        bench.Desktop.Put("Files", "explorer");
        var call = await bench.LookedAsync();
        var moves = 0;
        bench.Desktop.OnInput = what => { if (what.StartsWith("move", StringComparison.Ordinal) && ++moves == 6) bench.Stop.Pull(); };

        var outcome = await bench.Hands.DragAsync(call, 100, 100, 900, 900, default);

        outcome.Terminate.Should().BeTrue();
        bench.Desktop.Held.Should().BeEmpty();
        bench.Desktop.Log.Should().Contain("release Left").And.NotContain("Left up");
        moves.Should().Be(6);
    }

    [Fact]
    public async Task While_the_model_thinks_its_next_call_is_refused_and_a_new_instruction_is_not()
    {
        using var bench = new Bench();
        bench.Desktop.Put("Notes", "notepad");
        var stopped = await bench.LookedAsync();

        bench.Stop.Pull();
        var next = await bench.Hands.PressAsync(stopped, "Enter", null, default);
        var again = await bench.Hands.LookAsync(stopped, default);

        next.Terminate.Should().BeTrue();
        again.Terminate.Should().BeTrue("a turn stopped once stays stopped");
        bench.Desktop.Log.Should().BeEmpty();

        var told = await bench.Hands.PressAsync(bench.Ask("t2"), "Enter", null, default);
        told.IsError.Should().BeFalse();
        bench.Desktop.Log.Should().Equal("enter down", "enter up");
    }

    [Fact]
    public async Task Before_a_turn_s_first_call_the_whole_turn_is_refused()
    {
        using var bench = new Bench();
        bench.Desktop.Put("Notes", "notepad");
        var asked = bench.Ask();
        bench.Reads();
        bench.Stop.Pull();

        (await bench.Hands.LookAsync(asked, default)).Terminate.Should().BeTrue();
    }

    [Fact]
    public async Task A_turn_begun_before_the_program_started_is_refused_as_one_resumed_after_a_restart_is()
    {
        using var bench = new Bench();
        bench.Desktop.Put("Notes", "notepad");
        var resumed = bench.Ask() with { TurnStartedAt = JumpingClock.Start - TimeSpan.FromMinutes(1) };

        (await bench.Hands.LookAsync(resumed, default)).Terminate.Should().BeTrue();
    }

    [Fact]
    public async Task What_no_person_started_never_acts()
    {
        using var bench = new Bench();
        bench.Desktop.Put("Notes", "notepad");

        var outcome = await bench.Hands.PressAsync(bench.Ask(attended: false), "Enter", null, default);

        outcome.Terminate.Should().BeTrue();
        outcome.Content.Should().Contain("nobody started this");
        bench.Desktop.Log.Should().BeEmpty();
    }

    [Fact]
    public async Task A_call_that_does_not_say_when_its_turn_began_never_acts()
    {
        using var bench = new Bench();

        (await bench.Hands.LookAsync(bench.Ask() with { TurnStartedAt = null }, default)).Terminate.Should().BeTrue();
    }

    [Fact]
    public async Task With_nobody_listening_for_the_stop_nothing_acts()
    {
        using var bench = new Bench();
        bench.Desktop.Put("Notes", "notepad");
        bench.Stop.Heard = false;

        var outcome = await bench.Hands.PressAsync(bench.Ask(), "Enter", null, default);

        outcome.Terminate.Should().BeTrue();
        outcome.Content.Should().Contain("emergency stop is not working");
        bench.Desktop.Log.Should().BeEmpty();
    }

    [Fact]
    public async Task It_tells_the_harness_until_it_hears_and_sends_the_bubble_off_at_once()
    {
        using var bench = new Bench();
        bench.Desktop.Put("Notes", "notepad");
        bench.Harness.Hears = attempt => attempt >= 3;
        await bench.LookedAsync();
        bench.Bubble.On.Should().NotBeNull();

        bench.Stop.Pull();

        bench.Bubble.On.Should().BeNull();
        await Eventually.Holds(() => bench.Harness.Halts == 3);
    }

    // ---- the two presses ----------------------------------------------------------------------

    private static int Pulls(params (bool Escape, bool Down, int At)[] keys)
    {
        var pulls = 0;
        var presses = new DoubleEscape(() => pulls++);
        foreach (var (escape, down, at) in keys)
            presses.Key(escape, down, at * Ms);
        return pulls;
    }

    [Fact]
    public void Two_quick_presses_pull_it() => Pulls((true, true, 0), (true, false, 60), (true, true, 200)).Should().Be(1);

    [Fact]
    public void Two_slow_presses_do_not() => Pulls((true, true, 0), (true, false, 60), (true, true, 401)).Should().Be(0);

    [Fact]
    public void A_slow_press_begins_a_new_pair() =>
        Pulls((true, true, 0), (true, false, 60), (true, true, 1000), (true, false, 1060), (true, true, 1200)).Should().Be(1);

    [Fact]
    public void A_key_held_down_is_one_press_however_often_it_repeats() =>
        Pulls((true, true, 0), (true, true, 250), (true, true, 280), (true, true, 310), (true, false, 330)).Should().Be(0);

    [Fact]
    public void Another_key_between_them_parts_them() =>
        Pulls((true, true, 0), (true, false, 40), (false, true, 80), (false, false, 100), (true, true, 150)).Should().Be(0);
}
