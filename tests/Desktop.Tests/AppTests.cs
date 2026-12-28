using System.Text.Json;

using TheKrystalShip.Desktop;
using TheKrystalShip.Desktop.App;
using TheKrystalShip.Desktop.Bubble;
using TheKrystalShip.Desktop.Screen;

namespace Desktop.Tests;

public class AppTests
{
    private static readonly string Folder = Path.Combine(Path.GetTempPath(), "app");

    [Fact]
    public void Settings_are_the_lines_that_set_something_and_a_model_of_the_app_s_folder_is_made_whole()
    {
        var read = SettingsFile.Read(["# the model", "", "LLAMA_ARG_MODEL=models/gemma.gguf", " LLAMA_ARG_PORT = 8081 ", "Speech__GpuSocketPath=", "Llm__Endpoint=http://127.0.0.1:8081/?a=b"], Folder);

        read.Should().Equal(new Dictionary<string, string>
        {
            ["LLAMA_ARG_MODEL"] = Path.Combine(Folder, "models/gemma.gguf"),
            ["LLAMA_ARG_PORT"] = "8081",
            ["Speech__GpuSocketPath"] = "",
            ["Llm__Endpoint"] = "http://127.0.0.1:8081/?a=b",
        });
    }

    [Fact]
    public void A_line_that_sets_nothing_is_named() =>
        FluentActions.Invoking(() => SettingsFile.Read(["A=1", "speech on"], Folder)).Should().Throw<FormatException>().WithMessage("Line 2*speech on*");

    [Fact]
    public void The_harness_starts_this_same_program_as_an_agent_that_draws_no_bubble()
    {
        var plan = StackPlan.For(Folder, "app.exe", new Dictionary<string, string> { ["LLAMA_ARG_PORT"] = "8081", ["Assistant__Agents__desktop__Command"] = "other.exe" }, ("key.file", "secret"), "elsewhere");

        plan.Programs.Select(p => p.Name).Should().Equal("model-server", "harness", "front", "voice");
        plan.Environment["LLAMA_ARG_PORT"].Should().Be("8081");
        plan.Environment["Assistant__Agents__desktop__Command"].Should().Be("app.exe");
        plan.Environment["Assistant__Agents__desktop__Arguments__0"].Should().Be("agent");
        plan.Environment["Assistant__Agents__desktop__Environment__TKS_DESKTOP_BUBBLE"].Should().Be("off");
        plan.Environment["Llm__LlamaCpp__ApiKey"].Should().Be("secret");
        plan.Environment["PATH"].Should().StartWith(Path.Combine(Folder, "llama.cpp")).And.EndWith("elsewhere");
    }

    [Theory]
    [InlineData("9000", "http://127.0.0.1:9000")]
    [InlineData(null, "http://127.0.0.1:8081")]
    public void The_model_server_is_looked_for_where_the_settings_put_it_by_the_app_and_the_harness(string? port, string address)
    {
        var settings = new Dictionary<string, string> { ["Llm__Endpoint"] = "http://127.0.0.1:1" };
        if (port is not null) settings["LLAMA_ARG_PORT"] = port;

        var plan = StackPlan.For(Folder, "app.exe", settings, ("key.file", "secret"), "elsewhere");

        (plan.ModelServer, plan.Environment["Llm__Endpoint"], plan.Environment["LLAMA_ARG_PORT"]).Should().Be((address, address, address[^4..]));
    }

    [Fact]
    public void What_the_page_says_stands_where_is_found_under_the_mouse_on_a_scaled_monitor()
    {
        var window = new Area(1000, 0, 1200, 690);
        var places = new PointerPlaces(
            new BubbleSpot(1600, 82, 36), [PointerPlaces.OnDesktop(new PagePlace(452, 35, 120, 38), window, 1.5)], PointerPlaces.OnDesktop(new PagePlace(220, 104, 360, 120), window, 1.5));

        places.At(1610, 90).Should().Be(PointerOver.Bubble);
        places.At(1700, 60).Should().Be(PointerOver.Side);
        places.At(1600, 200).Should().Be(PointerOver.Card);
        places.At(1200, 60).Should().Be(PointerOver.Nothing);
        PointerPlaces.OnDesktop(null, window, 1.5).Contains(0, 0).Should().BeFalse();
    }

    [Fact]
    public void The_accent_is_remembered_and_a_file_that_does_not_read_remembers_nothing()
    {
        var file = Path.Combine(Path.GetTempPath(), "tks-desktop-tests-" + Guid.NewGuid().ToString("N"), "app.json");
        try
        {
            new Remembered([0x88, 0xc0, 0xd0]).Write(file);
            Remembered.Colour(Remembered.Read(file).Accent).Should().Be(((byte)0x88, (byte)0xc0, (byte)0xd0));
            File.WriteAllText(file, "{");
            Remembered.Colour(Remembered.Read(file).Accent).Should().BeNull();
        }
        finally
        {
            Directory.Delete(Path.GetDirectoryName(file)!, recursive: true);
        }
    }

    [Fact]
    public void The_bubble_stands_on_the_monitor_that_was_chosen_and_on_the_first_while_that_one_is_gone()
    {
        MonitorInfo first = new(1, default, true, 1), second = new(2, default, false, 1);
        new Remembered(Monitor: 2).On([first, second]).Should().Be(second);
        new Remembered(Monitor: 2).On([first]).Should().Be(first);
    }

    [Fact]
    public void The_speech_daemon_runs_with_what_was_chosen_then_what_the_settings_say_then_its_own()
    {
        var settings = new Dictionary<string, string> { ["Speech__SpeechRate"] = "115", ["Speech__UseGpu"] = "true" };

        SpeechTuning.Of(new Remembered(), settings).Should().Be(new SpeechTuning(KeepMemory: false, Threads: 2, Rate: 115));
        var chosen = SpeechTuning.Of(new Remembered(SpeechMemory: true, SpeechThreads: 4, SpeechRate: 90), settings);
        chosen.Should().Be(new SpeechTuning(true, 4, 90));
        chosen.In(settings).Should().BeEquivalentTo(new Dictionary<string, string>
        {
            ["Speech__UseGpu"] = "true", ["Speech__KeepMemory"] = "true", ["Speech__TurnThreads"] = "4", ["Speech__SpeechRate"] = "90",
        });
    }

    [Fact]
    public void The_settings_page_reads_what_the_app_holds()
    {
        var told = new ToSettings("1.2.3", "gemma", [new MonitorChoice(1, 3840, 2160)], 1, false, null, [new("KeePass", "keepass")], [], new SpeechTuning(false, 2, 100), false);
        JsonSerializer.Serialize(told, SettingsJson.Default.ToSettings).Should().Be(
            """{"kind":"settings","version":"1.2.3","model":"gemma","monitors":[{"number":1,"width":3840,"height":2160}],"monitor":1,"startsWithWindows":false,"terminals":null,"programs":[{"name":"KeePass","program":"keepass"}],"open":[],"speech":{"keepMemory":false,"threads":2,"rate":100},"restarting":false}""");
        JsonSerializer.Deserialize("""{"kind":"terminals","on":true}""", SettingsJson.Default.FromSettings).Should().Be(new FromSettings("terminals", On: true));
    }

    [Fact]
    public void The_messages_of_the_page_and_the_app_are_read_as_they_are_written()
    {
        var shown = JsonSerializer.Deserialize("""{"kind":"shown","sides":[{"x":1.5,"y":2,"width":3,"height":4}],"card":null}""", AppJson.Default.FromPage)!;
        shown.Sides.Should().Equal(new PagePlace(1.5, 2, 3, 4));
        shown.Card.Should().BeNull();
        JsonSerializer.Deserialize("""{"kind":"theme","accent":[136,192,208]}""", AppJson.Default.FromPage)!.Accent.Should().Equal(136, 192, 208);
        JsonSerializer.Serialize(ToPage.Point(PointerOver.Card), AppJson.Default.ToPage).Should().Contain("\"kind\":\"point\"").And.Contain("\"over\":\"card\"");
    }

    [Fact]
    public void The_agent_s_bubble_is_on_unless_it_is_switched_off()
    {
        DesktopSettings.From(_ => null).Bubble.Should().BeTrue();
        DesktopSettings.From(name => name == DesktopSettings.BubbleVariable ? "off" : null).Bubble.Should().BeFalse();
    }

    [Fact]
    public void A_program_that_keeps_ending_waits_longer_each_time_and_one_that_ran_a_while_does_not()
    {
        var retry = new Retry();
        double After(double seconds) => retry.After(TimeSpan.FromSeconds(seconds)).TotalSeconds;

        new[] { After(1), After(1), After(1), After(1), After(1), After(1), After(1) }.Should().Equal(3, 6, 12, 24, 48, 60, 60);
        After(600).Should().Be(3);
    }

    [Theory]
    [InlineData(null, false, true, false)] // loading: faded, and not the person's doing
    [InlineData("starting", false, true, false)]
    [InlineData("listening", false, false, false)]
    [InlineData("reading", false, false, false)]
    [InlineData("off", true, true, true)]
    [InlineData("listening", true, true, true)]
    [InlineData("denied", false, true, true)]
    [InlineData("unavailable", false, true, true)]
    public void The_bubble_is_whole_only_while_the_assistant_hears(string? state, bool muted, bool faded, bool mark)
    {
        var standing = VoiceStanding.Of(state is null ? null : new FromPage("state", state), muted);

        (standing.Faded, standing.Mark).Should().Be((faded, mark));
    }

    [Fact]
    public void The_page_and_the_app_read_each_other_s_messages()
    {
        JsonSerializer.Deserialize("""{"kind":"state","state":"capturing","muted":false,"talking":true}""", AppJson.Default.FromPage)
            .Should().Be(new FromPage("state", "capturing", Talking: true));
        JsonSerializer.Deserialize("""{"kind":"level","level":0.25}""", AppJson.Default.FromPage)!.Level.Should().Be(0.25);
        JsonSerializer.Serialize(ToPage.Mute(true), AppJson.Default.ToPage).Should().Be("""{"kind":"mute","muted":true}""");
    }

    [Fact]
    public void A_press_counts_on_the_core_and_not_beside_it()
    {
        var spot = new BubbleSpot(100, 50, 24);

        spot.Holds(100, 50).Should().BeTrue();
        spot.Holds(100, 74).Should().BeTrue();
        spot.Holds(118, 68).Should().BeFalse("the corner of the square is outside the circle");
    }

    [Fact]
    public void A_muted_bubble_shows_the_crossed_microphone_and_a_loading_one_does_not()
    {
        var model = new SpeakingPresence();
        model.Start(reduced: true);
        model.Mute(true);
        var state = model.Step(0.016, 0);
        var (muted, loading) = (new byte[164 * 164 * 4], new byte[164 * 164 * 4]);

        new BubblePainter().Paint(state, 164, (0x40, 0xA0, 0xC0), muted, mark: true);
        new BubblePainter().Paint(state, 164, (0x40, 0xA0, 0xC0), loading, mark: false);

        // The middle of the line that crosses the icon out, which is light, and a place of the core that no line touches.
        const int centre = (82 * 164 + 82) * 4, beside = ((82 - 30) * 164 + 82) * 4;
        muted[centre].Should().BeGreaterThan(200);
        muted[centre + 3].Should().Be(255);
        loading[centre + 3].Should().BeInRange(110, 120, "the faded bubble alone is there");
        muted[beside + 3].Should().BeGreaterThan(200, "the icon stands on a ground of its own, over whatever is on the desktop");
    }
}
