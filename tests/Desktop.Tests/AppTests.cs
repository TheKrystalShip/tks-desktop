using System.Text.Json;

using TheKrystalShip.Desktop;
using TheKrystalShip.Desktop.App;
using TheKrystalShip.Desktop.Bubble;
using TheKrystalShip.Desktop.Screen;

namespace Desktop.Tests;

public class AppTests
{
    private static readonly string Folder = Path.Combine(Path.GetTempPath(), "app");

    private static readonly Selection Models = new(Path.Combine(Folder, "files"), "gemma-4-12b", "whisper-small", "smart-turn");

    [Fact]
    public void Settings_are_the_app_s_own_and_over_them_the_lines_that_set_something()
    {
        var read = SettingsFile.Read(["# the window", "", "LLAMA_ARG_CTX_SIZE=65536", " LLAMA_ARG_PORT = 9000 ", "Speech__UseGpu=", "Search__Address=http://127.0.0.1:8081/?a=b"]);

        read.Should().Equal(new Dictionary<string, string>(SettingsFile.Defaults)
        {
            ["LLAMA_ARG_CTX_SIZE"] = "65536", ["LLAMA_ARG_PORT"] = "9000", ["Speech__UseGpu"] = "", ["Search__Address"] = "http://127.0.0.1:8081/?a=b",
        });
    }

    [Fact]
    public void A_line_that_sets_nothing_is_named() =>
        FluentActions.Invoking(() => SettingsFile.Read(["A=1", "speech on"])).Should().Throw<FormatException>().WithMessage("Line 2*speech on*");

    [Fact]
    public void The_harness_starts_this_same_program_as_an_agent_that_draws_no_bubble()
    {
        var plan = StackPlan.For(Folder, "kept", "app.exe", SettingsFile.Read(["Assistant__Agents__desktop__Command=other.exe"]), Models, "secret", "elsewhere");

        plan.Programs.Select(p => p.Name).Should().Equal("model-server", "harness", "front", "voice");
        plan.Programs[0].File.Should().Be(Path.Combine(Models.Folder, "llama.cpp", OnThis.Program("llama-server")));
        plan.Environment["Assistant__Agents__desktop__Command"].Should().Be("app.exe");
        plan.Environment["Assistant__Agents__desktop__Arguments__0"].Should().Be("agent");
        plan.Environment["Assistant__Agents__desktop__Environment__TKS_DESKTOP_BUBBLE"].Should().Be("off");
        plan.Environment["Llm__LlamaCpp__ApiKey"].Should().Be("secret");
        plan.Environment[OnThis.Libraries].Should().StartWith(Path.Combine(Models.Folder, "llama.cpp")).And.EndWith("elsewhere");
    }

    [Fact]
    public void The_model_server_is_looked_for_where_the_settings_put_it_by_the_app_and_the_harness()
    {
        var plan = StackPlan.For(Folder, "kept", "app.exe", SettingsFile.Read(["Llm__Endpoint=http://127.0.0.1:1", "LLAMA_ARG_PORT=9000"]), Models, "secret", "elsewhere");

        (plan.ModelServer, plan.Environment["Llm__Endpoint"], plan.Environment["LLAMA_ARG_PORT"]).Should().Be(("http://127.0.0.1:9000", "http://127.0.0.1:9000", "9000"));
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
        var told = new ToSettings("1.2.3", "gemma", [new MonitorChoice(1, 3840, 2160)], 1, "Linux", false, null, [new("KeePass", "keepass")], [], new SpeechTuning(false, 2, 100), false,
            new ModelsTold(false, new("RTX 3060", 12, null), "D:", 5, 0, "a", [new("a", "A", 7, "used", 0, true, null, null)], [], [], [new("c", "C", "Them", 9, "used", 0, null, new OutsideTold("ready", Used: [new("PT5H", 11.5)]), [new("quick", "Quick", "true")], 3, new([1, 2, 3], [4, 5, 6], ["#."], 2.7, 1.8))], DownloadStanding.None, [new("f", "F", 3, "used", 0, true, null, null)], new RemoteTold("m.test", "m.test", true, "here", "g", [new("g", true)], false, true, null, null, null, false, null, false)),
            new FilesTold([new("dir-1", "Documents", "D", 5, 1, null)], ["Downloads"], new("done", 4, 0, 0, 1, [new("a.pdf", "Damaged")], Match: 72, MatchAtFirst: 72)),
            new NoticesShown(true, null, [new("d", "Discord", true, true, 2, new DateTimeOffset(2026, 12, 30, 14, 0, 0, TimeSpan.Zero))]),
            new UpdateTold("available", "1.3.0", 9, 0, new DateTimeOffset(2026, 12, 30, 14, 0, 0, TimeSpan.Zero), null, 2, true));
        JsonSerializer.Serialize(told, SettingsJson.Default.ToSettings).Should().Be(
            """{"kind":"settings","version":"1.2.3","model":"gemma","monitors":[{"number":1,"width":3840,"height":2160}],"monitor":1,"system":"Linux","startsAtSignIn":false,"terminals":null,"programs":[{"name":"KeePass","program":"keepass"}],"open":[],"speech":{"keepMemory":false,"threads":2,"rate":100},"restarting":false,"models":{"first":false,"card":{"name":"RTX 3060","gigabytes":12,"problem":null},"folder":"D:","free":5,"needed":0,"model":"a","list":[{"id":"a","name":"A","bytes":7,"state":"used","got":0,"recommended":true,"unfit":null,"failed":null,"own":false}],"hearing":[],"turn":[],"online":[{"id":"c","name":"C","goes":"Them","bytes":9,"state":"used","got":0,"failed":null,"standing":{"state":"ready","until":null,"account":null,"email":null,"options":null,"used":[{"window":"PT5H","percent":11.5,"until":null,"what":null,"count":null,"most":null}],"lacks":null,"credits":null},"options":[{"id":"quick","name":"Quick","value":"true","category":null,"choices":null}],"disk":3,"look":{"colour":[1,2,3],"ink":[4,5,6],"rows":["#."],"width":2.7,"height":1.8},"problem":null,"installed":true,"page":true}],"download":{"parts":[],"running":false,"problem":null},"finding":[{"id":"f","name":"F","bytes":3,"state":"used","got":0,"recommended":true,"unfit":null,"failed":null,"own":false}],"remote":{"address":"m.test","host":"m.test","keyed":true,"state":"here","model":"g","models":[{"id":"g","loaded":true}],"asking":false,"plain":true,"addressProblem":null,"keyProblem":null,"modelProblem":null,"away":false,"failed":null,"chosen":false}},"files":{"folders":[{"id":"dir-1","name":"Documents","path":"D","files":5,"online":1,"problem":null}],"near":["Downloads"],"index":{"state":"done","files":4,"done":0,"minutes":0,"byName":1,"unread":[{"name":"a.pdf","why":"Damaged"}],"download":0,"got":0,"stops":false,"problem":null,"match":72,"matchAtFirst":72}},"notices":{"shown":true,"goes":null,"programs":[{"id":"d","name":"Discord","on":true,"sends":true,"kept":2,"last":"2026-12-30T14:00:00+00:00"}]},"update":{"state":"available","version":"1.3.0","bytes":9,"got":0,"checked":"2026-12-30T14:00:00+00:00","problem":null,"waits":2,"alone":true}}""");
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

    [Theory]
    [InlineData("""{"kind":"state","state":"listening"}""", AvatarPose.Rests)]
    [InlineData("""{"kind":"state","state":"capturing","talking":true,"working":true}""", AvatarPose.Hears)]
    [InlineData("""{"kind":"state","state":"listening","working":true}""", AvatarPose.Works)]
    [InlineData("""{"kind":"state","state":"listening","working":true,"saying":true}""", AvatarPose.Talks)]
    [InlineData("""{"kind":"state","state":"listening","stuck":true}""", AvatarPose.Sleeps)]
    [InlineData("""{"kind":"state","state":"starting"}""", AvatarPose.Sleeps)]
    public void The_one_in_the_bubble_does_what_the_voice_does(string told, AvatarPose pose) =>
        VoiceStanding.Of(JsonSerializer.Deserialize(told, AppJson.Default.FromPage), false).Avatar.Should().Be(pose);

    [Fact]
    public void An_avatar_stands_in_the_middle_of_the_bubble_and_moves_by_its_pictures()
    {
        var avatar = Avatar.Read(["; one", "ink 250 240 230", "cell 4 4", "rests 100", "###", "###", "###", "rests 50", "...", "...", "...", "works 10", "#..", "...", "..."]);
        avatar.At(AvatarPose.Rests, 0.05, still: false).Cover(0, 0, 1).Should().Be(1);
        avatar.At(AvatarPose.Rests, 0.12, still: false).Cover(0, 0, 1).Should().Be(0);
        avatar.At(AvatarPose.Rests, 0.12, still: true).Cover(0, 0, 1).Should().Be(1);
        avatar.At(AvatarPose.Sleeps, 0, still: false).Cover(-4, -4, 1).Should().Be(1, "a pose without pictures is the one at rest");
        avatar.At(AvatarPose.Works, 0, still: false).Cover(4, 4, 1).Should().Be(0);
        FluentActions.Invoking(() => Avatar.Read(["ink 1 2 3", "cell 1 1", "works 5", "#", "##"])).Should().Throw<FormatException>();

        var model = new SpeakingPresence();
        model.Start(reduced: true);
        var pixels = new byte[164 * 164 * 4];
        new BubblePainter().Paint(model.Step(0.016, 0), 164, (0xD7, 0x77, 0x57), pixels, avatar: avatar.At(AvatarPose.Rests, 0, still: true));
        const int centre = (82 * 164 + 82) * 4, beside = (82 * 164 + 82 + 20) * 4;
        pixels[centre..(centre + 4)].Should().Equal(230, 240, 250, 255);
        pixels[beside..(beside + 3)].Should().Equal(0x57, 0x77, 0xD7);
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

    [Fact]
    public void A_press_at_the_bubble_s_foot_is_on_what_stands_there_and_not_on_the_bubble_behind_it()
    {
        var places = new PointerPlaces(new BubbleSpot(100, 100, 40), [], default, Voice: new Area(70, 110, 32, 32), Stop: new Area(110, 110, 32, 32));

        (places.At(80, 120), places.At(120, 120), places.At(100, 90), places.At(105, 125)).Should().Be((PointerOver.Voice, PointerOver.Stop, PointerOver.Bubble, PointerOver.Bubble));
        (places with { Voice = default, Stop = default }).At(80, 120).Should().Be(PointerOver.Bubble);
        ToPage.Point(PointerOver.Stop).Over.Should().Be("stop");
    }
}
