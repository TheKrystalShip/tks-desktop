using System.Text;

using Microsoft.Extensions.Time.Testing;

using TheKrystalShip.Agent.Contracts;
using TheKrystalShip.Desktop.Linux.Common;
using TheKrystalShip.Desktop.Waiting;

namespace Desktop.Tests;

/// <summary>Files, drives, headsets, the battery, the internet and the printer: when each has happened, and what is told of it.</summary>
public sealed class DevicesTests : IDisposable
{
    private sealed class Queue : IPrinting
    {
        public List<Printout> All { get; } = [];
        public HashSet<string> Broken { get; } = [];
        public IReadOnlyList<Printout> Now() => [.. All];
        public bool Failed(string id) => Broken.Contains(id);
    }

    // The files are the disk's, and so is their time: this clock begins as the test does.
    private readonly FakeTimeProvider _clock = new(DateTimeOffset.UtcNow);
    private readonly string _home = Directory.CreateTempSubdirectory("devices-").FullName;
    private readonly FakeDesktop _desktop = new();
    private readonly List<Plugged> _drives = [], _headsets = [];
    private readonly HashSet<string> _written = [];
    private readonly Queue _queue = new();
    private readonly UnderWay _way;
    private Power? _power;
    private Reach _reach = Reach.Internet;
    private int _stirred;

    public DevicesTests()
    {
        foreach (var folder in new[] { "Downloads", "Documents/Office/Scans", "Documents/Scans of 2020", "Pictures" })
            Directory.CreateDirectory(Path.Combine(_home, folder));
        _way = Begin();
        _way.Stirred += () => _stirred++;
    }

    private UnderWay Begin(TimeProvider? clock = null) => new([], _clock, null, new Happenings(_desktop, _desktop, new Signs
    {
        Folders = new Folders(() => [("Downloads", In("Downloads")), ("Documents", In("Documents")), ("Pictures", In("Pictures"))], () => [_home], files => [.. files.Where(_written.Contains)]),
        Drives = () => [.. _drives], Headsets = () => [.. _headsets], Power = () => _power, Internet = () => _reach, Printing = _queue,
    }, () => TimeSpan.Zero, () => DateTimeOffset.MinValue, clock ?? _clock));

    public void Dispose()
    {
        _way.Dispose();
        Directory.Delete(_home, recursive: true);
    }

    private string In(string path) => Path.Combine(_home, path.Replace('/', Path.DirectorySeparatorChar));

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

    private static string Id(WatchedProgress before) => (ProgressStates.Ends(before.State) ? before.Next : before.Again)!["name"];

    private WatchedProgress Again(WatchedProgress before) => _way.Look(Id(before)).Progress!;

    // ---- files --------------------------------------------------------------------------------

    [Theory]
    [InlineData("Downloads", "Downloads")]
    [InlineData("my download folder", "Downloads")]
    [InlineData("Scans", "Documents/Office/Scans")]
    [InlineData("the Scans folder in Documents", "Documents/Office/Scans")]
    [InlineData("scans of 2020", "Documents/Scans of 2020")]
    public void A_folder_is_found_by_what_the_person_calls_it(string said, string folder)
    {
        File.WriteAllText(In(folder + "/new.txt"), "x");
        File.SetCreationTimeUtc(In(folder + "/new.txt"), DateTime.UtcNow);
        Id(Asks("new_file", said)).Should().Contain($"|{In(folder)}|");
        Id(Asks("new_file", In(folder))).Should().Contain($"|{In(folder)}|");
    }

    [Fact]
    public void A_folder_with_a_long_path_is_found_whole()
    {
        var deep = In("Documents/The papers of the old house by the harbour/Everything that was scanned since the spring of 2019/Scans");
        Directory.CreateDirectory(deep);
        Id(Asks("new_file", deep)).Should().Contain($"|{deep}|");
    }

    [Fact]
    public void A_path_that_was_guessed_leads_to_the_folder_of_its_name()
    {
        Id(Asks("new_file", In("Scans"))).Should().Contain($"|{In("Documents/Office/Scans")}|");
        _way.Look(In("Invoices"), "new_file").IsError.Should().BeTrue();
    }

    [Fact]
    public void A_folder_that_is_not_there_is_said_with_those_that_are()
    {
        foreach (var said in new[] { "Invoices", null })
        {
            var none = _way.Look(said, "new_file");
            none.IsError.Should().BeTrue();
            none.Content.Should().Contain(In("Downloads"));
        }
    }

    [Fact]
    public void A_new_file_is_told_once_nobody_writes_it_any_more_and_each_one_once()
    {
        File.WriteAllText(In("Downloads/old.pdf"), "old");
        _clock.Advance(TimeSpan.FromSeconds(30));
        var made = Asks("new_file", "Downloads");
        (made.Name, made.Kind, made.Detail).Should().Be(("New files in Downloads", "file", "Nothing yet"));
        Passes(3);
        Again(made).State.Should().Be(ProgressStates.Going, "that one was there");

        var scan = In("Downloads/Scan 12.pdf");
        File.WriteAllText(scan, "half");
        _written.Add(scan);
        Passes(20);
        Again(made).Detail.Should().Be("Scan 12.pdf is coming");
        _stirred.Should().Be(0);
        _written.Clear();
        Passes(2);
        _stirred.Should().Be(1);
        var came = Again(made);
        (came.State, came.Name, came.Detail, came.Place).Should().Be((ProgressStates.Over, "New file in Downloads", "Scan 12.pdf", scan));
        _way.Look(Id(made)).Content.Should().Contain(scan);

        // What comes between the word of one and the wait for the next is not lost, and nothing is told twice.
        File.WriteAllText(In("Downloads/a.jpg"), "a");
        File.WriteAllText(In("Downloads/b.jpg"), "b");
        var next = Again(came);
        next.State.Should().Be(ProgressStates.Going);
        Passes(12);
        var two = Again(next);
        two.Name.Should().Be("2 new files in Downloads");
        two.Detail.Should().Contain("a.jpg").And.Contain("b.jpg");
        var last = Again(two);
        Passes(15);
        Again(last).State.Should().Be(ProgressStates.Going);
    }

    [Fact]
    public void A_download_is_no_new_file_before_its_end()
    {
        var made = Asks("new_file", "Downloads");
        File.WriteAllText(In("Downloads/film.mp4"), "");
        File.WriteAllText(In("Downloads/film.Xa3B9kLm.mp4.part"), "some");
        Passes(30);
        Again(made).State.Should().Be(ProgressStates.Going);
        File.Move(In("Downloads/film.Xa3B9kLm.mp4.part"), In("Downloads/film.mp4"), overwrite: true);
        Passes(15);
        Again(made).Detail.Should().Be("film.mp4");
    }

    [Fact]
    public void A_file_that_came_while_the_agent_started_anew_is_told()
    {
        // Asked a minute ago.
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow.AddMinutes(-1));
        string id;
        using (var before = Begin(clock))
            id = Id(before.Look("Downloads", "new_file").Progress!);
        File.WriteAllText(In("Downloads/new.pdf"), "new");
        using var anew = Begin(clock);
        anew.Look(id);
        for (var i = 0; i < 4; i++)
            clock.Advance(TimeSpan.FromSeconds(1));
        anew.Look(id).Progress!.Detail.Should().Be("new.pdf");
    }

    // ---- what is plugged in ------------------------------------------------------------------------

    [Fact]
    public void A_drive_that_is_there_already_is_not_the_one_and_the_next_is_told_with_its_folder()
    {
        _drives.Add(new("sda", "BACKUP", "/backup"));
        var made = Asks("drive_connected", "the USB stick");
        (made.Name, made.Kind).Should().Be(("A USB drive", "drive"));
        made.Detail.Should().StartWith("BACKUP is plugged in already");
        Passes(5);
        _drives.Add(new("sdb", "PHOTOS"));
        Passes(3);
        Again(made).Detail.Should().Be("Being opened");
        _drives[1] = _drives[1] with { Place = "/media/PHOTOS" };
        Passes(1);
        Again(made).Should().Match<WatchedProgress>(p => p.State == ProgressStates.Over && p.Name == "A USB drive was plugged in" && p.Detail == "PHOTOS" && p.Place == "/media/PHOTOS");
    }

    [Fact]
    public void A_drive_nobody_opens_is_told_all_the_same()
    {
        var made = Asks("drive_connected");
        made.Detail.Should().Be("None plugged in");
        _drives.Add(new("sdb", "PHOTOS"));
        Passes(8);
        Again(made).Should().Match<WatchedProgress>(p => p.State == ProgressStates.Over && p.Place == null);
        _way.Look(Id(made)).Content.Should().Contain("has not opened it");
    }

    [Fact]
    public void A_headset_that_goes_for_a_moment_was_never_away()
    {
        _headsets.Add(new("speakers", "Speakers", Certain: false));
        var made = Asks("headset_connected", "my headset");
        made.Detail.Should().Be("None plugged in", "speakers are no headset");
        _headsets.Add(new("bt", "WH-1000"));
        Passes(2);
        var came = Again(made);
        (came.Name, came.Detail).Should().Be(("A headset was connected", "WH-1000"));
        var next = Again(came);
        next.Detail.Should().StartWith("WH-1000 is connected already");
        _headsets.RemoveAt(1);
        Passes(2);
        _headsets.Add(new("bt", "WH-1000"));
        Passes(5);
        Again(next).State.Should().Be(ProgressStates.Going, "a call took it over");
        _headsets.RemoveAt(1);
        Passes(10);
        _headsets.Add(new("bt", "WH-1000"));
        Passes(2);
        Again(next).State.Should().Be(ProgressStates.Over);
    }

    // ---- the battery -------------------------------------------------------------------------------

    [Theory]
    [InlineData("80%", 61, true, "Battery at 80%", "Charging · 61%", 80, "The battery is at 80%")]
    [InlineData("20 percent", 61, false, "Battery at 20%", "On battery · 61%", 19, "The battery is at 19%")]
    [InlineData("low", 61, false, "Battery at 20%", "On battery · 61%", 20, "The battery is at 20%")]
    [InlineData("full", 61, true, "The battery is full", "Charging · 61%", 100, "The battery is full")]
    [InlineData(null, 61, true, "The battery is full", "Charging · 61%", 100, "The battery is full")]
    public void The_battery_is_waited_for_from_the_side_it_stands_on(string? said, int from, bool charging, string name, string detail, int to, string came)
    {
        _power = new(from, charging, charging, false);
        var made = Asks("battery_reaches", said);
        (made.Name, made.Detail, made.Percent).Should().Be((name, detail, from));
        Passes(3);
        _power = _power with { Percent = to };
        Passes(1);
        Again(made).Should().Match<WatchedProgress>(p => p.State == ProgressStates.Over && p.Name == came);
    }

    [Fact]
    public void Each_time_the_battery_is_low_is_told_once_until_it_was_charged_between()
    {
        _power = new(21, false, false, false);
        var made = Asks("battery_reaches", "20%");
        _power = _power with { Percent = 20 };
        Passes(1);
        var next = Again(Again(made));
        Passes(5);
        Again(next).State.Should().Be(ProgressStates.Going);
        _power = new(40, true, true, false);
        Passes(2);
        _power = new(20, false, false, false);
        Passes(1);
        Again(next).State.Should().Be(ProgressStates.Over);
    }

    [Theory]
    [InlineData("charger plugged in", false, "The charger is plugged in")]
    [InlineData("charger unplugged", true, "The charger is unplugged")]
    [InlineData("the power goes out", true, "The charger is unplugged")]
    public void The_charger_is_waited_for_too(string said, bool outlet, string name)
    {
        _power = new(50, outlet, outlet, false);
        var made = Asks("battery_reaches", said);
        (made.Name, made.State, made.Percent).Should().Be((name, ProgressStates.Going, null));
        _power = new(50, !outlet, !outlet, false);
        Passes(1);
        Again(made).State.Should().Be(ProgressStates.Over);
    }

    [Fact]
    public void A_computer_without_a_battery_says_so() => _way.Look("80%", "battery_reaches").Content.Should().Be("This computer has no battery.");

    // ---- the internet -----------------------------------------------------------------------------

    [Fact]
    public void The_internet_is_back_once_it_was_gone_and_stays()
    {
        var made = Asks("internet_back");
        (made.Name, made.Detail).Should().Be(("The internet is back", "Connected now"));
        Passes(5);
        _reach = Reach.Local;
        Passes(125);
        Again(made).Detail.Should().Be("Only the local network");
        _reach = Reach.Internet;
        Passes(1);
        _reach = Reach.None;
        Passes(2);
        Again(made).Should().Match<WatchedProgress>(p => p.State == ProgressStates.Going && p.Detail == "Not connected");
        _reach = Reach.Internet;
        Passes(5);
        Again(made).Should().Match<WatchedProgress>(p => p.State == ProgressStates.Over && p.Detail == "Gone for 2 minutes");
    }

    [Fact]
    public void The_internet_that_came_back_while_the_agent_started_anew_is_told()
    {
        _reach = Reach.None;
        var made = Asks("internet_back");
        _way.Dispose();
        _reach = Reach.Internet;
        using var anew = Begin();
        anew.Look(Id(made));
        Passes(5);
        anew.Look(Id(made)).Progress!.State.Should().Be(ProgressStates.Over);
    }

    // ---- printing ------------------------------------------------------------------------------------

    [Fact]
    public void Printing_ends_with_the_last_document_and_says_what_holds_it_up()
    {
        _way.Look(null, "printing_ends").Content.Should().StartWith("Nothing is being printed now");
        _queue.All.AddRange([new("1", "Tickets", "Office"), new("2", "Letter to Ana", "Office")]);
        _way.Look("the budget", "printing_ends").Content.Should().Contain("'Tickets' on Office");
        Asks("printing_ends", "the letter").Detail.Should().Be("1 document left");
        var made = Asks("printing_ends", "the printer");
        (made.Name, made.Detail).Should().Be(("Printing ends", "2 documents left"));
        _queue.All.RemoveAt(0);
        _queue.All[0] = _queue.All[0] with { Trouble = "The printer is out of paper" };
        Passes(5);
        Again(made).Should().Match<WatchedProgress>(p => p.State == ProgressStates.Going && p.Detail == "1 document left · The printer is out of paper");
        Passes(20);
        Again(made).State.Should().Be(ProgressStates.Still);
        _stirred.Should().BePositive("the person is told that it waits for them");
        _queue.All[0] = _queue.All[0] with { Trouble = null };
        Passes(1);
        Again(made).State.Should().Be(ProgressStates.Going);
        _queue.All.Clear();
        Passes(1);
        Again(made).Should().Match<WatchedProgress>(p => p.State == ProgressStates.Over && p.Name == "Printing ended" && p.Detail == "Tickets and 1 more");
    }

    [Fact]
    public void What_was_cancelled_was_not_printed()
    {
        _queue.All.Add(new("1", "Tickets", "Office"));
        var made = Asks("printing_ends");
        _queue.All.Clear();
        _queue.Broken.Add("1");
        Passes(1);
        Again(made).Should().Match<WatchedProgress>(p => p.State == ProgressStates.Lost && p.Name == "Printing failed");
    }

    // ---- what a Linux says -------------------------------------------------------------------------

    private void Says(string file, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(In(file))!);
        File.WriteAllText(In(file), text + "\n");
    }

    [Fact]
    public void On_Linux_the_battery_is_the_computers_and_not_the_mouses()
    {
        Says("sys/class/power_supply/mouse/type", "Battery");
        Says("sys/class/power_supply/mouse/scope", "Device");
        Says("sys/class/power_supply/mouse/capacity", "5");
        Devices.Power(_home).Should().BeNull();
        Says("sys/class/power_supply/BAT0/type", "Battery");
        Says("sys/class/power_supply/BAT0/capacity", "61");
        Says("sys/class/power_supply/BAT0/status", "Charging");
        Says("sys/class/power_supply/AC/type", "Mains");
        Says("sys/class/power_supply/AC/online", "1");
        Devices.Power(_home).Should().Be(new Power(61, true, true, false));
        Says("sys/class/power_supply/AC/online", "0");
        Says("sys/class/power_supply/BAT0/status", "Discharging");
        Devices.Power(_home).Should().Be(new Power(61, false, false, false));
    }

    [Fact]
    public void On_Linux_a_way_to_everywhere_is_the_internet_where_nobody_knows_better()
    {
        const string head = "Iface\tDestination\tGateway \tFlags\tRefCnt\tUse\tMetric\tMask", home = "eth0\t0002000A\t00000000\t0001\t0\t0\t1024\t00FFFFFF", all = "eth0\t00000000\t0202000A\t0003\t0\t0\t1024\t00000000";
        const string nowhere = "00000000000000000000000000000000 00 00000000000000000000000000000000 00 00000000000000000000000000000000 ffffffff 00000001 00000000 00200200       lo";
        Network.OfRoutes([head, home, all], []).Should().Be(Reach.Internet);
        Network.OfRoutes([head, home], [nowhere]).Should().Be(Reach.Local);
        Network.OfRoutes([head], [nowhere]).Should().Be(Reach.None);
        Network.OfRoutes([head], [nowhere.Replace("lo", "wlan0")]).Should().Be(Reach.Internet);
    }

    [Fact]
    public void On_Linux_a_headset_is_what_was_plugged_in_and_no_screen()
    {
        static Sink One(string name, string bus, string? form, params Port[] ports) => new(name, name, new() { ["device.api"] = "alsa", ["device.bus"] = bus, ["device.form_factor"] = form ?? "" }, ports, ports.Length > 0 ? ports[0].Name : null);
        PulseSinks.Of([
            One("usb", "usb", null, new Port("out", "Analog Output", "Analog", "availability unknown")), One("bluez_output.1", "bluetooth", "headset"),
            One("card", "pci", "internal", new Port("speaker", "Speaker", "Speaker", "availability unknown"), new Port("phones", "Headphones", "Headphones", "available")),
            One("other", "pci", "internal", new Port("phones", "Headphones", "Headphones", "not available")), One("tv", "pci", "internal", new Port("hdmi", "HDMI", "HDMI", "available")),
            new("echo", "Echo", []),
        ]).Should().Equal(new Plugged("usb", "usb", Certain: false), new Plugged("bluez_output.1", "bluez_output.1"), new Plugged("card#phones", "Headphones"));
    }

    [Fact]
    public void An_answer_of_CUPS_is_read_document_by_document()
    {
        static byte[] Said(byte type, string name, byte[] value) => [type, 0, (byte)name.Length, .. Encoding.ASCII.GetBytes(name), 0, (byte)value.Length, .. value];
        static byte[] Text(string text) => Encoding.UTF8.GetBytes(text);
        byte[] answer =
        [
            2, 0, 0, 0, 0, 0, 0, 1, 1, .. Said(0x47, "attributes-charset", Text("utf-8")),
            2, .. Said(0x21, "job-id", [0, 0, 1, 2]), .. Said(0x42, "job-name", Text("Letter to Ana")), .. Said(0x45, "job-printer-uri", Text("ipp://localhost/printers/Office")), .. Said(0x23, "job-state", [0, 0, 0, 5]),
            2, .. Said(0x21, "job-id", [0, 0, 1, 3]), .. Said(0x23, "job-state", [0, 0, 0, 3]), 3,
        ];
        byte[] stands = [2, 0, 0, 0, 0, 0, 0, 1, 1, .. Said(0x47, "attributes-charset", Text("utf-8")), 4, .. Said(0x23, "printer-state", [0, 0, 0, 5]), .. Said(0x44, "printer-state-reasons", Text("toner-low-report")), .. Said(0x44, "", Text("media-empty-error")), 3];
        CupsJobs.Of(answer, printer => printer == "ipp://localhost/printers/Office" ? stands : []).Should().Equal(new Printout("258", "Letter to Ana", "Office", "The printer is out of paper"), new Printout("259", "A document", ""));
        CupsJobs.Of([], _ => []).Should().BeEmpty();
        CupsJobs.Of(answer[..40], _ => []).Should().BeEmpty("it broke off");
    }
}
