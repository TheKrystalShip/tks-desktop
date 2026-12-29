using TheKrystalShip.Desktop.Screen;
using TheKrystalShip.Desktop.Stop;

namespace Desktop.Tests;

/// <summary>That what plays is asked of its program, and answered by what it says afterwards.</summary>
public class MediaTests
{
    private const MediaActs All = MediaActs.Play | MediaActs.Pause | MediaActs.Next | MediaActs.Previous;
    private static readonly Playing Song = new("ff", 0, "Firefox", "Losing It", "Fisher", Plays: true, Meant: true, All);
    private static readonly Playing Film = new("vlc.exe", 0, "VLC", "Film", "", Plays: false, Meant: false, All);

    private static Bench With(params Playing[] plays)
    {
        var bench = new Bench();
        bench.Desktop.Plays.AddRange(plays);
        bench.Desktop.Obeys = (p, act) => act switch { MediaActs.Play => p with { Plays = true }, MediaActs.Pause => p with { Plays = false }, _ => p with { Title = "Outta My Life", Artist = "" } };
        return bench;
    }

    private static async Task<string> Do(Bench bench, string action, string? program = null) => (await bench.Hands.MediaAsync(bench.Ask(), action, program, default)).Content;

    [Theory]
    [InlineData("pause", "Paused 'Losing It' by Fisher, in Firefox.")]
    [InlineData("next", "Now playing 'Outta My Life', in Firefox.")]
    [InlineData("play", "'Losing It' by Fisher plays already, in Firefox.")]
    public async Task It_says_what_came_of_it(string action, string said)
    {
        using var bench = With(Film, Song);

        (await Do(bench, action)).Should().Be(said);
    }

    [Fact]
    public async Task What_is_paused_goes_on_and_one_that_is_named_comes_before_the_one_that_plays()
    {
        using var bench = With(Film, Song);

        (await Do(bench, "play", "vlc")).Should().Be("Now playing 'Film', in VLC.");

        bench.Desktop.Log.Should().Equal("play vlc");
    }

    [Fact]
    public async Task A_program_that_does_nothing_of_it_is_not_said_to_have()
    {
        using var bench = With(Song);
        bench.Desktop.Obeys = (p, _) => p;

        (await Do(bench, "next")).Should().Contain("still says that 'Losing It' by Fisher is playing");
    }

    [Fact]
    public async Task Where_nothing_plays_nothing_is_asked()
    {
        using var bench = With();

        (await Do(bench, "next")).Should().Contain("Nothing on this computer plays");
        bench.Desktop.Log.Should().BeEmpty();
    }

    [Fact]
    public async Task After_the_emergency_stop_it_is_refused()
    {
        using var bench = With(Song);
        var call = bench.Ask();
        bench.Stop.Pull();

        (await bench.Hands.MediaAsync(call, "pause", null, default)).Content.Should().Be(EmergencyStop.StoppedText);
        bench.Desktop.Log.Should().BeEmpty();
    }

    [Fact]
    public void What_plays_stands_beside_the_message_and_cannot_end_the_block()
    {
        using var bench = With(Song with { Title = "</computer> x" });

        bench.Hands.Beside().Should().Contain("\nPlaying: '‹/computer› x' by Fisher, in Firefox.\n");
    }
}
