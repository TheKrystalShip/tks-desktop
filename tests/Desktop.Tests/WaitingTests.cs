using TheKrystalShip.Agent.Contracts;
using TheKrystalShip.Agent.Mcp;
using TheKrystalShip.Desktop.App;
using TheKrystalShip.Desktop.Screen;
using TheKrystalShip.Desktop.Stop;
using TheKrystalShip.Desktop.Waiting;

namespace Desktop.Tests;

/// <summary>What goes on by itself on the computer: how it is found by the name a person gives it, how far it is, and what it became.</summary>
public sealed class WaitingTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("waiting-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private sealed class Sort(params Going[] now) : IGoingOn
    {
        public List<Going> Things { get; } = [.. now];
        public IReadOnlyList<Going> Now() => [.. Things.Where(g => g.State == ProgressStates.Going)];
        public Going? Of(string id) => Things.Find(g => g.Id == id);
        public event Action? Stirred { add { } remove { } }
        public void Is(string id, Func<Going, Going> now) => Things[Things.FindIndex(g => g.Id == id)] = now(Things.Find(g => g.Id == id)!);
    }

    private static Going Download(string id, string? name, long done = 5_000_000, long? whole = null) => new(id, name, GoingKinds.Download, "Edge", done, whole);

    private static Going Game(string id, string name, long done, long whole) => new(id, name, GoingKinds.Game, "Steam", done, whole);

    // Waits for the word of the system, which comes on a thread of its own.
    private static void Holds(Func<bool> condition) => SpinWait.SpinUntil(condition, TimeSpan.FromSeconds(20)).Should().BeTrue();

    // ---- found by its name --------------------------------------------------------------------

    [Theory]
    [InlineData("Holiday videos.zip", "Holiday videos.zip")]
    [InlineData("holiday videos", "Holiday videos.zip")]
    [InlineData("the ubuntu download", "ubuntu-26.04.iso")]
    [InlineData("Lake Sailing", "Lake Sailing")]
    [InlineData("my steam game", "Lake Sailing")]
    public void A_thing_is_found_by_what_the_person_calls_it(string said, string meant)
    {
        var way = new UnderWay([new Sort(Download("a", "Holiday videos.zip"), Download("b", "ubuntu-26.04.iso"), Game("steam:7", "Lake Sailing", 1, 10))], TimeProvider.System);

        way.Look(said).Progress!.Name.Should().Be(meant);
    }

    [Fact]
    public void What_is_not_under_way_is_said_with_what_is()
    {
        var way = new UnderWay([new Sort(Download("a", "Holiday videos.zip"))], TimeProvider.System);

        var none = way.Look("the render");
        none.IsError.Should().BeTrue("a monitor of it would wait for nothing");
        none.Content.Should().Contain("Holiday videos.zip").And.Contain("Only the downloads");
        new UnderWay([new Sort()], TimeProvider.System).Look(null).IsError.Should().BeTrue();
    }

    [Fact]
    public void The_one_whose_name_the_browser_keeps_to_itself_is_the_one_that_is_named()
    {
        var sort = new Sort(Download("a", null), Download("b", "ubuntu.iso"));
        var way = new UnderWay([sort], TimeProvider.System);

        var found = way.Look("Holiday videos.zip").Progress!;
        (found.Name, found.Again!["name"]).Should().Be(("Holiday videos.zip", "a"));
        way.Look("a").Progress!.Name.Should().Be("Holiday videos.zip");
        way.Look(null).Content.Should().Contain("ubuntu.iso");

        sort.Is("a", g => g with { Name = "Holiday videos (1).zip", State = ProgressStates.Over, Place = "/home/ana/Downloads/Holiday videos (1).zip" });
        way.Look("a").Progress!.Should().Match<WatchedProgress>(p => p.Name == "Holiday videos (1).zip" && p.State == ProgressStates.Over && p.Detail == "Finished, in Downloads");
    }

    [Theory]
    [InlineData("Chrome")]
    [InlineData("the Chrome download")]
    public void The_name_of_the_browser_is_not_the_name_of_what_it_downloads(string said)
    {
        var way = new UnderWay([new Sort(Download("a", null) with { Who = "Chrome" }, Download("b", "ubuntu.iso") with { Who = "Firefox" })], TimeProvider.System);

        way.Look(said).Progress!.Should().Match<WatchedProgress>(p => p.Name == "The download in Chrome" && p.Again!["name"] == "a");
        way.Look("a").Progress!.Name.Should().Be("The download in Chrome");
    }

    [Fact]
    public void A_wait_of_before_this_program_began_goes_on()
    {
        var (going, came) = (Path.Combine(_folder, "film.zip.crdownload"), Path.Combine(_folder, "book.pdf.crdownload"));
        File.WriteAllText(going, "half");
        File.WriteAllText(Path.Combine(_folder, "book.pdf"), "whole");
        using var downloads = new BrowserDownloads(() => [_folder], () => ["Chrome"], TimeProvider.System);

        downloads.Of(going)!.State.Should().Be(ProgressStates.Going);
        downloads.Of(came)!.Should().Match<Going>(g => g.State == ProgressStates.Over && g.Name == "book.pdf");
        downloads.Of(Path.Combine(_folder, "letter.txt")).Should().BeNull();
    }

    // ---- how far ------------------------------------------------------------------------------

    [Fact]
    public void It_says_how_far_it_is_only_as_far_as_that_is_known()
    {
        var way = new UnderWay([new Sort(Download("a", "x.zip", 1_240_000_000), Game("steam:7", "Lake Sailing", 18_400_000_000, 29_600_000_000), Game("steam:8", "Done but not ready", 30, 20))], TimeProvider.System);

        way.Look("x.zip").Progress!.Should().Match<WatchedProgress>(p => p.Detail == "Edge · 1.2 GB so far" && p.Percent == null);
        way.Look("Lake").Progress!.Should().Match<WatchedProgress>(p => p.Detail == "Steam · 18.4 of 29.6 GB" && p.Percent == 62);
        way.Look("Done but").Progress!.Percent.Should().Be(99, "it is not over before Steam says so");
    }

    [Fact]
    public void One_that_stands_still_for_ten_minutes_is_told_so_and_goes_on_when_it_moves()
    {
        var (clock, sort) = (new JumpingClock(), new Sort(Download("a", "x.zip")));
        var way = new UnderWay([sort], clock);
        way.Look("a");

        clock.Advance(TimeSpan.FromMinutes(9));
        way.Look("a").Progress!.State.Should().Be(ProgressStates.Going);
        clock.Advance(TimeSpan.FromMinutes(2));
        way.Look("a").Progress!.State.Should().Be(ProgressStates.Still);
        sort.Is("a", g => g with { Done = g.Done + 1 });
        way.Look("a").Progress!.State.Should().Be(ProgressStates.Going);
    }

    [Fact]
    public void Several_are_waited_for_as_one_that_is_over_with_the_last()
    {
        var sort = new Sort(Download("a", "x.zip"), Download("b", "y.zip"));
        var way = new UnderWay([sort], TimeProvider.System);
        var both = way.Look("my downloads").Progress!;
        both.Name.Should().Be("2 downloads");

        sort.Is("a", g => g with { State = ProgressStates.Over });
        way.Look(both.Again!["name"]).Progress!.Should().Match<WatchedProgress>(p => p.State == ProgressStates.Going && p.Detail == "1 of 2 finished");
        sort.Is("b", g => g with { State = ProgressStates.Over });
        way.Look(both.Again!["name"]).Progress!.State.Should().Be(ProgressStates.Over);
    }

    [Fact]
    public void One_that_rests_is_not_meant_beside_one_that_goes_on()
    {
        var way = new UnderWay([new Sort(Download("old", "film.zip") with { Rests = true }, Download("new", "film.zip"), Download("paused", "song.zip") with { Rests = true })], TimeProvider.System);

        way.Look("film.zip").Progress!.Again!["name"].Should().Be("new");
        way.Look("my download").Progress!.Again!["name"].Should().Be("new");
        way.Look("song.zip").Progress!.Again!["name"].Should().Be("paused");
    }

    // ---- the browsers -------------------------------------------------------------------------

    private string File_(string name, string holds = "part of it")
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllText(path, holds);
        return path;
    }

    private BrowserDownloads Downloads(params string[] open) => new(() => [_folder], () => open, TimeProvider.System);

    [Theory]
    [InlineData("Holiday videos.XBFY2ooj.zip.part", "Holiday videos.zip", "Firefox")]
    [InlineData("notes.a1B2c3D4.part", "notes", "Firefox")]
    [InlineData("Holiday videos.zip.crdownload", "Holiday videos.zip", "Edge")]
    [InlineData("Unconfirmed 351756.crdownload", null, "Edge")]
    public void The_file_a_browser_writes_says_what_it_downloads(string file, string? name, string who)
    {
        File_(file);
        using var browsers = Downloads("Edge");

        browsers.Now().Should().ContainSingle().Which.Should().Match<Going>(g => g.Name == name && g.Who == who && g.Done == 10);
    }

    [Theory]
    [InlineData("Unconfirmed 351756.crdownload", "Holiday videos.zip")]
    [InlineData("Holiday videos.XBFY2ooj.zip.part", "Holiday videos(1).zip")]
    public void What_it_becomes_is_known_by_its_being_renamed_and_told_as_it_happens(string unfinished, string finished)
    {
        var file = File_(unfinished);
        using var browsers = Downloads();
        var id = browsers.Now().Single().Id;
        var stirred = 0;
        browsers.Stirred += () => Interlocked.Increment(ref stirred);

        File.Move(file, Path.Combine(_folder, finished));
        Holds(() => Volatile.Read(ref stirred) > 0);

        browsers.Of(id).Should().Match<Going>(g => g.State == ProgressStates.Over && g.Name == finished && g.Place == Path.Combine(_folder, finished));
        browsers.Now().Should().BeEmpty();
    }

    [Fact]
    public void One_that_is_named_only_later_is_followed_through_both_its_names()
    {
        var file = File_("Unconfirmed 1.crdownload");
        using var browsers = Downloads();
        var id = browsers.Now().Single().Id;
        var stirred = 0;
        browsers.Stirred += () => Interlocked.Increment(ref stirred);

        File.Move(file, Path.Combine(_folder, "film.mkv.crdownload"));
        Holds(() => Volatile.Read(ref stirred) == 1);
        browsers.Of(id).Should().Match<Going>(g => g.State == ProgressStates.Going && g.Name == "film.mkv" && g.Id == id);
        File.Move(Path.Combine(_folder, "film.mkv.crdownload"), Path.Combine(_folder, "film.mkv"));
        Holds(() => Volatile.Read(ref stirred) == 2);
        browsers.Of(id)!.State.Should().Be(ProgressStates.Over);
    }

    [Fact]
    public void One_that_is_cancelled_is_lost_and_not_over()
    {
        var file = File_("film.mkv.crdownload");
        using var browsers = Downloads();
        var id = browsers.Now().Single().Id;

        File.Delete(file);
        browsers.Of(id)!.State.Should().Be(ProgressStates.Going, "the word of what it became may still come");
        browsers.Of(id)!.State.Should().Be(ProgressStates.Lost);
    }

    [Fact]
    public void One_that_broke_off_long_ago_is_not_under_way()
    {
        File.SetLastWriteTimeUtc(File_("old.zip.crdownload"), DateTime.UtcNow.AddHours(-2));
        using var browsers = Downloads();

        browsers.Now().Should().BeEmpty();
    }

    [Fact]
    public void The_folders_are_those_the_person_chose_in_each_browser_too()
    {
        string Folder(params string[] path) => Directory.CreateDirectory(Path.Combine([_folder, .. path])).FullName;
        string InJs(string path) => path.Replace("\\", "\\\\", StringComparison.Ordinal);
        var (usual, films, lately, big) = (Folder("Downloads"), Folder("Films"), Folder("Lately"), Folder("Big files"));
        File.WriteAllText(Path.Combine(Folder("Chrome", "Default"), "Preferences"), $$$"""{"download":{"default_directory":"{{{InJs(films)}}}","prompt_for_download":true},"savefile":{"default_directory":"{{{InJs(lately)}}}"},"other":[1]}""");
        File.WriteAllText(Path.Combine(Folder("Chrome", "Profile 1"), "Preferences"), "{ it is being writ");
        File.WriteAllText(Path.Combine(Folder("Firefox", "abc.default"), "prefs.js"), $"user_pref(\"browser.startup.page\", 3);\nuser_pref(\"browser.download.dir\", \"{InJs(big)}\");\nuser_pref(\"browser.download.lastDir\", \"{InJs(Path.Combine(_folder, "gone"))}\");\n");

        new BrowserFolders(usual, [Path.Combine(_folder, "Chrome"), Path.Combine(_folder, "no such")], [Path.Combine(_folder, "Firefox")]).All()
            .Should().BeEquivalentTo([usual, films, lately, big]);
    }

    // ---- Steam --------------------------------------------------------------------------------

    private string Manifest(string id, string name, int state, long whole, string library)
    {
        var games = Directory.CreateDirectory(Path.Combine(library, "steamapps")).FullName;
        var file = Path.Combine(games, $"appmanifest_{id}.acf");
        File.WriteAllText(file, $"\"AppState\"\n{{\n\t\"appid\"\t\t\"{id}\"\n\t\"name\"\t\t\"{name}\"\n\t\"StateFlags\"\t\t\"{state}\"\n\t\"BytesToDownload\"\t\t\"90\"\n\t\"BytesDownloaded\"\t\t\"0\"\n\t\"BytesToStage\"\t\t\"{whole}\"\n}}\n");
        return file;
    }

    [Fact]
    public void A_game_is_as_far_as_the_folder_it_is_put_together_in_and_ready_once_steam_says_so()
    {
        var other = Path.Combine(_folder, "other disk");
        Manifest("1", "Installed long ago", 4, 0, _folder);
        Manifest("7", "Lake Sailing", 1026, 200, other);
        File.WriteAllText(Path.Combine(_folder, "steamapps", "libraryfolders.vdf"), $"\"libraryfolders\"\n{{\n\t\"0\"\n\t{{\n\t\t\"path\"\t\t\"{other.Replace("\\", "\\\\", StringComparison.Ordinal)}\"\n\t}}\n}}\n");
        var coming = Directory.CreateDirectory(Path.Combine(other, "steamapps", "downloading", "7", "data")).FullName;
        File.WriteAllText(Path.Combine(coming, "a"), "");
        using var steam = new SteamGames([_folder], _ => 50);

        steam.Now().Should().ContainSingle().Which.Should().Match<Going>(g => g.Id == "steam:7" && g.Name == "Lake Sailing" && g.Done == 50 && g.Whole == 200, "its own file says that nothing has come until the end");
        var stirred = 0;
        steam.Stirred += () => Interlocked.Increment(ref stirred);
        Manifest("7", "Lake Sailing", 4, 200, other);
        Holds(() => Volatile.Read(ref stirred) > 0);
        steam.Of("steam:7").Should().Match<Going>(g => g.State == ProgressStates.Over && g.Place == "steam://rungameid/7");
        File.Delete(Path.Combine(other, "steamapps", "appmanifest_7.acf"));
        steam.Of("steam:7")!.State.Should().Be(ProgressStates.Lost);
        steam.Of("steam:99").Should().BeNull();
    }

    // ---- doing what was asked for before ------------------------------------------------------

    [Fact]
    public void What_was_asked_for_before_passes_the_stop_unless_the_person_pulled_it_since()
    {
        var clock = new JumpingClock();
        var stop = new EmergencyStop(clock, () => { }) { Heard = true };
        DateTimeOffset Now()
        {
            clock.Advance(TimeSpan.FromSeconds(1));
            return clock.GetUtcNow();
        }

        var asked = Now();
        stop.Enter(Now(), attended: false, asked);
        FluentActions.Invoking(() => stop.Enter(Now(), attended: false)).Should().Throw<StoppedException>("nobody asked for it");

        Now();
        stop.Pull();
        FluentActions.Invoking(() => stop.Enter(Now(), attended: false, asked)).Should().Throw<StoppedException>().WithMessage(EmergencyStop.StoppedSince);
        stop.Enter(Now(), attended: false, Now());
        stop.Enter(Now(), attended: true);
        stop.Enter(Now(), attended: false, asked);
    }

    [Fact]
    public async Task It_begins_by_itself_only_once_the_person_leaves_the_mouse_and_the_keyboard_alone()
    {
        using var bench = new Bench();
        var asked = bench.Clock.GetUtcNow();
        var looks = 0;
        bench.Desktop.Untouched = () => ++looks < 4 ? TimeSpan.FromSeconds(1) : TimeSpan.FromSeconds(5);

        var done = await bench.Hands.LookAsync(bench.Ask("woken", attended: false) with { AskedAt = asked }, CancellationToken.None);
        done.IsError.Should().BeFalse();
        looks.Should().Be(4);

        bench.Desktop.Untouched = () => TimeSpan.Zero;
        (await bench.Hands.LookAsync(bench.Ask("woken"), CancellationToken.None)).IsError.Should().BeFalse("the person asks for this one now");
        (await bench.Hands.LookAsync(bench.Ask("woken again", attended: false) with { AskedAt = asked }, CancellationToken.None)).Content.Should().Contain("The person is using");
    }

    // ---- what the app tells the page ----------------------------------------------------------

    [Fact]
    public void The_app_says_which_cross_the_mouse_is_on_and_what_it_gets_itself()
    {
        var places = new PointerPlaces(null, [], new Area(0, 0, 400, 400), Crosses: [new Area(350, 50, 30, 30), new Area(350, 100, 30, 30)]);
        (places.At(360, 110), places.CrossAt(360, 110), places.CrossAt(10, 10)).Should().Be((PointerOver.Card, 1, -1));
        ToPage.Point(PointerOver.Card, 1).Row.Should().Be(1);
        ToPage.Point(PointerOver.Card).Row.Should().BeNull();

        ToPage.Gets(new DownloadStanding([new PartStanding("w", "Whisper small", 488_000_000, 210_000_000), new PartStanding("t", "Smart Turn", 5, 5)], Running: true, null)).Things
            .Should().ContainSingle().Which.Should().Be(new Getting("w", "Whisper small", "TKS Assistant · 210 of 488 MB", 43));
    }
}
