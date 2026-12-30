using Microsoft.Extensions.Time.Testing;

using TheKrystalShip.Agent.Contracts;
using TheKrystalShip.Agent.Mcp;
using TheKrystalShip.Desktop.Linux.Common;
using TheKrystalShip.Desktop.Screen;
using TheKrystalShip.Desktop.Waiting;

namespace Desktop.Tests;

/// <summary>What happens by itself: which thing is meant, that a wait ends as it happens and not before, and what is told of it.</summary>
public sealed class HappeningsTests : IDisposable
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);

    private sealed class System : IRuns, ICalls, IAttention
    {
        public List<Run> Runs { get; } = [];
        public Dictionary<int, int> Codes { get; } = [];
        public List<Caller> Callers { get; } = [];
        public Dictionary<nint, DateTimeOffset> Wanting { get; } = [];
        IReadOnlyList<Run> IRuns.All() => [.. Runs];
        public string Called(Run run) => run.Name;
        public IEnd? Follow(Run run, Action ended) => new End(this, run);
        IReadOnlyList<Caller> ICalls.Now() => [.. Callers];
        IReadOnlyDictionary<nint, DateTimeOffset> IAttention.Now() => new Dictionary<nint, DateTimeOffset>(Wanting);
        public event Action? Stirred { add { } remove { } }
        public void Dispose() { }

        private sealed class End(System of, Run run) : IEnd
        {
            public bool Over => !of.Runs.Contains(run);
            public int? Code => Over && of.Codes.TryGetValue(run.Id, out var code) ? code : null;
            public void Dispose() { }
        }
    }

    private readonly FakeTimeProvider _clock = new(Noon);
    private readonly FakeDesktop _desktop = new();
    private readonly System _system = new();
    private readonly UnderWay _way;
    private DateTimeOffset _used = Noon, _acted = DateTimeOffset.MinValue;
    private int _stirred;

    public HappeningsTests()
    {
        _way = new UnderWay([], _clock, null, new Happenings(_desktop, _desktop, new Signs { Runs = _system, Calls = _system, Attention = _system }, () => _clock.GetUtcNow() - _used, () => _acted, _clock));
        _way.Stirred += () => _stirred++;
    }

    public void Dispose() => _way.Dispose();

    private void Runs(int id, string command, bool terminal = false, int parent = 1) =>
        _system.Runs.Add(new Run(id, parent, _clock.GetUtcNow().ToUnixTimeMilliseconds(), command.Split(' ')[0], command, terminal));

    private void Opens(nint id, string title, string program, uint process = 0) => _desktop.Open.Add(new WindowInfo(id, title, program, "", new Area(0, 0, 10, 10)) { Process = process });

    private void Passes(int seconds)
    {
        for (var i = 0; i < seconds; i++)
            _clock.Advance(TimeSpan.FromSeconds(1));
    }

    private WatchedProgress Asks(string what, string? name = null)
    {
        var made = _way.Look(name, what);
        made.IsError.Should().BeFalse(made.Content);
        return made.Progress!;
    }

    private WatchedProgress Again(WatchedProgress before) => _way.Look((before.State == ProgressStates.Over ? before.Next : before.Again)!["name"]).Progress!;

    // ---- programs -----------------------------------------------------------------------------

    [Theory]
    [InlineData("the build")]
    [InlineData("dotnet build")]
    [InlineData("the command in the terminal")]
    [InlineData(null)]
    public void A_command_in_a_terminal_is_found_by_what_the_person_calls_it_and_its_end_wakes_at_once(string? said)
    {
        Runs(7, "dotnet build tks-desktop.slnx -v q", terminal: true);
        Passes(130);
        var made = Asks("program_ends", said);
        (made.Kind, made.State, made.Detail).Should().Be(("command", ProgressStates.Going, "Terminal · 2 minutes"));
        Passes(5);
        _stirred.Should().Be(0);

        _system.Codes[7] = 0;
        _system.Runs.Clear();
        Passes(1);
        _stirred.Should().Be(1, "the harness is told, and asks no sooner");
        Again(made).Should().Match<WatchedProgress>(p => p.State == ProgressStates.Over && p.Name.EndsWith(" ended") && p.Detail == "After 2 minutes");
    }

    [Fact]
    public void Whoever_names_the_terminal_means_what_runs_in_it()
    {
        Runs(5, "alacritty -e bash");
        Opens(1, "Alacritty", "alacritty", process: 5);
        Asks("program_ends", "alacritty").Name.Should().Be("Alacritty ends", "nothing runs in it");
        Runs(6, "bash", parent: 5);
        Runs(7, "python3 build.py", terminal: true, parent: 6);
        Asks("program_ends", "alacritty").Should().Match<WatchedProgress>(p => p.Name == "python3 build.py ends" && p.Kind == "command");
    }

    [Fact]
    public void One_that_ends_with_an_error_did_not_do_what_it_was_to_do()
    {
        Runs(7, "make all", terminal: true);
        var made = Asks("program_ends", "make");
        made.Name.Should().Be("Make ends");
        _system.Codes[7] = 2;
        _system.Runs.Clear();
        Passes(1);
        Again(made).Should().Match<WatchedProgress>(p => p.State == ProgressStates.Lost && p.Name == "Make ended with an error" && p.Detail.StartsWith("Error code 2"));
    }

    [Fact]
    public void An_installer_that_hands_over_to_another_program_is_over_when_that_one_is()
    {
        Runs(7, "FooSetup.exe");
        Opens(1, "Foo Setup", "foosetup", process: 7);
        var made = Asks("program_ends", "the installer");
        made.Name.Should().Be("The installer ends");
        Runs(8, "foo-real.tmp", parent: 7);
        Passes(2);
        _system.Runs.RemoveAll(r => r.Id == 7);
        Passes(30);
        Again(made).State.Should().Be(ProgressStates.Going);
        _system.Runs.Clear();
        Passes(1);
        Again(made).State.Should().Be(ProgressStates.Over);
    }

    [Fact]
    public void What_does_not_run_is_said_with_what_does()
    {
        Runs(7, "npm run build", terminal: true);
        Opens(1, "Letter to Ana", "mousepad");
        var none = _way.Look("Blender", "program_ends");
        none.IsError.Should().BeTrue();
        none.Content.Should().Contain("npm run build").And.Contain("Letter to Ana");
    }

    // ---- windows ------------------------------------------------------------------------------

    [Fact]
    public void A_window_is_followed_by_what_it_is_and_not_by_its_title()
    {
        Opens(1, "Copying 12%", "explorer");
        Opens(2, "Letter", "mousepad");
        var made = Asks("window_closes", "the copying");
        made.Should().Match<WatchedProgress>(p => p.Name == "The copying closes" && p.Detail == "Open now · Copying 12%");
        _desktop.Open[0] = _desktop.Open[0] with { Title = "88% complete" };
        Passes(1);
        Again(made).Detail.Should().Be("Open now · 88% complete");
        _desktop.Open.RemoveAt(0);
        Passes(1);
        (_stirred, Again(made).Name).Should().Be((1, "The copying closed"));
        _way.Look("the render", "window_closes").IsError.Should().BeTrue();
    }

    [Fact]
    public void A_window_that_is_open_already_does_not_open_and_the_next_one_does_each_time()
    {
        Opens(1, "Photo - Editor", "editor");
        var made = Asks("window_opens", "Editor");
        Passes(3);
        Again(made).Should().Match<WatchedProgress>(p => p.State == ProgressStates.Going && p.Detail.StartsWith("Open already"));
        Opens(2, "Other - Editor", "editor");
        Passes(1);
        var came = Again(made);
        (came.Name, came.Detail).Should().Be(("Editor opened", "Other - Editor"));
        var next = Again(came);
        next.State.Should().Be(ProgressStates.Going, "what was told is not told again");
        Opens(3, "Third - Editor", "editor");
        Passes(1);
        Again(next).Detail.Should().Be("Third - Editor");
    }

    [Fact]
    public void A_window_wants_the_person_when_it_says_so_and_not_because_it_just_opened()
    {
        Opens(1, "Lake Sailing", "sailing");
        var made = Asks("wants_attention", "Lake Sailing");
        made.Detail.Should().Be("Open in the background");
        Passes(5);
        Opens(2, "New - Lake Sailing", "sailing");
        Passes(1);
        _system.Wanting[2] = _clock.GetUtcNow();
        Passes(2);
        Again(made).State.Should().Be(ProgressStates.Going);
        _system.Wanting[1] = _clock.GetUtcNow();
        Passes(1);
        Again(made).Should().Match<WatchedProgress>(p => p.State == ProgressStates.Over && p.Name == "Lake Sailing wants you");
    }

    // ---- music and videos ----------------------------------------------------------------------

    private void Plays(string title, bool plays = true, int at = 0, int? of = null)
    {
        _desktop.Plays.Clear();
        _desktop.Plays.Add(new Playing("firefox", 0, "Firefox", title, "", plays, true, MediaActs.Pause) { Position = TimeSpan.FromSeconds(at), Length = of is { } whole ? TimeSpan.FromSeconds(whole) : null });
    }

    [Fact]
    public void A_video_is_over_at_its_end_and_not_when_it_is_paused()
    {
        Plays("Episode 4", at: 180, of: 900);
        var made = Asks("playing_ends", "this video");
        made.Should().Match<WatchedProgress>(p => p.Name == "Episode 4 ends" && p.Percent == 20 && p.Detail == "Firefox · 12 minutes left");
        Plays("Episode 4", plays: false, at: 300, of: 900);
        Passes(5);
        Again(made).Should().Match<WatchedProgress>(p => p.State == ProgressStates.Going && p.Detail == "Firefox · Paused");
        Plays("Episode 4", plays: false, at: 899, of: 900);
        Passes(1);
        Again(made).Should().Match<WatchedProgress>(p => p.State == ProgressStates.Over && p.Name == "Episode 4 ended");
    }

    [Fact]
    public void A_song_is_over_when_the_next_one_plays_and_when_its_program_has_gone()
    {
        Plays("Harbour");
        var made = Asks("playing_ends", "the song");
        Plays("");
        Passes(1);
        Plays("Harbour");
        Passes(5);
        Again(made).State.Should().Be(ProgressStates.Going, "a page that is loaded anew has no name for a moment");
        Plays("Lighthouse");
        Passes(4);
        Again(made).Should().Match<WatchedProgress>(p => p.State == ProgressStates.Over && p.Detail == "Firefox plays Lighthouse now");

        var other = Asks("playing_ends");
        _desktop.Plays.Clear();
        Passes(4);
        Again(other).Name.Should().Be("Lighthouse ended");
        _way.Look(null, "playing_ends").IsError.Should().BeTrue("nothing plays any more");
    }

    // ---- calls ---------------------------------------------------------------------------------

    [Fact]
    public void A_call_ends_once_the_microphone_stays_free()
    {
        _way.Look(null, "call_ends").IsError.Should().BeTrue();
        _system.Callers.Add(new(5, "Discord"));
        var made = Asks("call_ends", "the call");
        (made.Name, made.Detail).Should().Be(("The call ends", "Discord · Going on"));
        _system.Callers.Clear();
        Passes(5);
        _system.Callers.Add(new(5, "Discord"));
        Passes(20);
        Again(made).State.Should().Be(ProgressStates.Going, "it had let go of it for a moment");
        _system.Callers.Clear();
        Passes(11);
        (_stirred, Again(made).Name).Should().Be((1, "The call ended"));
    }

    [Fact]
    public void A_call_begins_with_a_program_that_did_not_listen_before()
    {
        _system.Callers.Add(new(5, "Recorder"));
        var made = Asks("call_begins");
        Passes(10);
        Again(made).State.Should().Be(ProgressStates.Going);
        _system.Callers.Add(new(6, "Discord"));
        Passes(4);
        Again(made).Should().Match<WatchedProgress>(p => p.State == ProgressStates.Over && p.Name == "A call began" && p.Detail == "Discord");
    }

    // ---- the person ----------------------------------------------------------------------------

    [Fact]
    public void The_person_is_back_with_their_first_movement_after_a_minute_without_any_and_not_with_the_assistants()
    {
        var made = Asks("person_back");
        made.Detail.Should().Be("Here now");
        Passes(30);
        _used = _clock.GetUtcNow();
        Passes(2);
        Again(made).State.Should().Be(ProgressStates.Going, "they had not gone");
        Passes(70);
        Again(made).Detail.Should().Be("Away now");
        _used = _acted = _clock.GetUtcNow();
        Passes(2);
        Again(made).State.Should().Be(ProgressStates.Going, "that was the assistant");
        Passes(100);
        _used = _clock.GetUtcNow();
        Passes(1);
        Again(made).Should().Match<WatchedProgress>(p => p.State == ProgressStates.Over && p.Name == "You are back");
    }

    [Fact]
    public void Somebody_who_was_away_already_is_back_when_they_move_and_not_when_the_clocks_differ_a_little()
    {
        Passes(200);
        var made = Asks("person_back");
        made.Detail.Should().Be("Away now");
        _used += TimeSpan.FromMilliseconds(40);
        Passes(3);
        Again(made).State.Should().Be(ProgressStates.Going);
        _used = _clock.GetUtcNow();
        Passes(1);
        Again(made).Detail.Should().Be("Away for 3 minutes");
    }

    // ---- all of them --------------------------------------------------

    [Theory]
    [InlineData("the budget is closed", "The budget closes")]
    [InlineData("budget closes", "Budget closes")]
    [InlineData("the budget", "The budget closes")]
    public void What_happens_to_a_thing_is_no_part_of_its_name(string said, string name)
    {
        Opens(1, "budget-2026.txt", "mousepad");
        Asks("window_closes", said).Name.Should().Be(name);
    }

    [Fact]
    public void The_same_asked_for_again_is_the_same_and_one_nobody_asks_for_is_let_go()
    {
        Opens(1, "Setup", "setup");
        var made = Asks("window_closes", "Setup");
        Passes(2);
        Asks("window_closes", "Setup").Again.Should().Equal(made.Again);
        Passes((int)Happenings.Forgotten.TotalSeconds + 5);
        _desktop.Open.Clear();
        Passes(5);
        _stirred.Should().Be(0);
        Again(made).State.Should().Be(ProgressStates.Over, "it is found again by its id, and has closed");
    }

    [Theory]
    [InlineData("program_ends", "program_ends")]
    [InlineData("Program end", "program_ends")]
    [InlineData("window-closes", "window_closes")]
    [InlineData("call_end", "call_ends")]
    [InlineData("download", null)]
    [InlineData("game", null)]
    [InlineData("message", null)]
    [InlineData(null, null)]
    public void What_is_meant_is_read_as_a_model_may_write_it(string? written, string? kind) => Happenings.KindOf(written).Should().Be(kind);

    [Fact]
    public void What_a_system_does_not_tell_is_said_at_once()
    {
        using var poor = new UnderWay([], _clock, null, new Happenings(_desktop, null, new Signs(), () => TimeSpan.Zero, () => DateTimeOffset.MinValue, _clock));
        foreach (var what in new[] { "program_ends", "wants_attention", "playing_ends", "call_begins", "call_ends" })
            poor.Look(null, what).IsError.Should().BeTrue(what);
        poor.Look(null, "person_back").IsError.Should().BeFalse();
    }

    [Fact]
    public void On_Linux_only_who_listens_now_is_in_a_call()
    {
        static Recording One(string? process, bool corked = false) => new(corked, new() { ["application.name"] = "Discord", [process is null ? "x" : "application.process.id"] = process ?? "" });
        PulseCalls.Of([One("5"), One("5"), One("6", corked: true), One(null)]).Should().Equal(new Caller(5, "Discord"));
    }
}
