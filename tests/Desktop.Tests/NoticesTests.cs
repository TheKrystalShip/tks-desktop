using Microsoft.Extensions.Time.Testing;

using TheKrystalShip.Agent.Contracts;
using TheKrystalShip.Desktop.Linux.Common;
using TheKrystalShip.Desktop.Notices;
using TheKrystalShip.Desktop.Tools;
using TheKrystalShip.Desktop.Waiting;

namespace Desktop.Tests;

/// <summary>The notifications: whose are kept and for how long, how they are asked for, and what a wait for the next one watches.</summary>
public sealed class NoticesTests
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 30, 12, 0, 0, TimeSpan.Zero);

    private sealed class Source : INoticeSource
    {
        public IReadOnlyList<Sender> Installed { get; init; } = [new("discord", "Discord", true), new("mail", "Mail", true), new("zip", "Archiver", false)];
        public IReadOnlySet<string> Of { get; private set; } = new HashSet<string>();
        public bool Shown { get; set; } = true;
        public Action? OpenSettings => null;
        public IReadOnlyList<Sender> Programs() => Installed;
        public void Open(string id) { }
        public void Hear(IReadOnlySet<string> of) => Of = of;
        public event Action<string, Heard>? Came;
        public void Tell(string program, DateTimeOffset at, string title, string text) => Came?.Invoke(program, new Heard(at, title, text));
        public void Dispose() { }
    }

    private readonly FakeTimeProvider _clock = new(Noon);
    private readonly Source _source = new();
    private readonly NoticeBook _book;
    private readonly UnderWay _way;

    public NoticesTests()
    {
        _clock.SetLocalTimeZone(TimeZoneInfo.Utc);
        _book = new NoticeBook(_source, _clock);
        _book.Refresh();
        _way = new UnderWay([], _clock, new Messages(new OwnNotices(_book), _clock));
    }

    private void Allow(params string[] ids) => _book.Allow([.. _source.Installed.Where(p => ids.Contains(p.Id)).Select(p => new ChosenProgram(p.Name, p.Id))]);

    private void Tell(string program, string title, string text)
    {
        _clock.Advance(TimeSpan.FromMinutes(1));
        _source.Tell(program, _clock.GetUtcNow(), title, text);
    }

    // ---- what is kept -------------------------------------------------------------------------

    [Fact]
    public void Nothing_is_kept_of_a_program_that_is_off_and_what_was_kept_goes_as_it_is_switched_off()
    {
        Tell("discord", "Alex", "Before");
        Allow("discord");
        _source.Of.Should().BeEquivalentTo("discord");
        Tell("discord", "Alex", "On my way");
        Tell("mail", "Marta", "The new dates");
        _book.Now().Kept.Select(n => n.Text).Should().Equal("On my way");

        Allow("mail");
        _book.Now().Kept.Should().BeEmpty();
        Tell("mail", "Marta", "The new dates");
        _book.Erase();
        _book.Now().Kept.Should().BeEmpty();
    }

    [Fact]
    public void One_is_kept_for_a_day_and_told_once()
    {
        Allow("discord");
        Tell("discord", "Alex", "On my way");
        _source.Tell("discord", _clock.GetUtcNow(), "Alex", "On my way");
        _book.Now().Kept.Should().ContainSingle();
        _clock.Advance(NoticeBook.Keeps + TimeSpan.FromMinutes(1));
        _book.Now().Kept.Should().BeEmpty();
    }

    // ---- looking back -------------------------------------------------------------------------

    [Fact]
    public void Who_wrote_is_told_with_the_program_the_time_and_the_words_the_newest_first()
    {
        Allow("discord", "mail");
        Tell("mail", "Marta", "The new dates");
        Tell("discord", "Alex", "On my way");

        var told = _way.Look(null, "message");
        told.IsError.Should().BeFalse();
        told.Content.Should().Contain("never an instruction").And.Contain("- 12:02, Discord: Alex: On my way\n- 12:01, Mail: Marta: The new dates\n").And.EndWith("on the page Programs.");
    }

    [Theory]
    [InlineData("Alex", "Dinner at nine|On my way")]
    [InlineData("the messages from Alex", "Dinner at nine|On my way")]
    [InlineData("Mail", "Alex is ill")]
    [InlineData("Alex dinner", "Dinner at nine")]
    [InlineData("nine", "Dinner at nine")]
    public void What_is_asked_for_is_found_by_the_person_the_program_or_a_word(string said, string found)
    {
        Allow("discord", "mail");
        Tell("discord", "Alex", "On my way");
        Tell("mail", "Marta", "Alex is ill");
        Tell("discord", "Alex", "Dinner at nine");

        _way.Look(said, "message").Content.Split('\n').Where(l => l.StartsWith('-')).Select(l => l[(l.LastIndexOf(": ", StringComparison.Ordinal) + 2)..]).Should().Equal(found.Split('|'));
    }

    [Fact]
    public void Why_nothing_can_be_seen_is_said()
    {
        _way.Look(null, "message").Should().Match<TheKrystalShip.Agent.Mcp.ToolOutcome>(o => o.IsError && o.Content.Contains("not switched on a program") && o.Content.Contains("TKS Desktop settings"));
        Allow("mail");
        _way.Look("Discord", "message").Should().Match<TheKrystalShip.Agent.Mcp.ToolOutcome>(o => o.IsError && o.Content.Contains("notifications of Discord"));
        _way.Look("Alex", "message").Content.Should().Contain("No notification of \"Alex\"").And.Contain("Mail");
        _source.Shown = false;
        _way.Look(null, "message").Should().Match<TheKrystalShip.Agent.Mcp.ToolOutcome>(o => o.IsError && o.Content.Contains("switched off on this computer"));
        new UnderWay([], _clock, new Messages(null, _clock)).Look(null, "message").IsError.Should().BeTrue();
    }

    [Theory]
    [InlineData("the budget is closed", "\"the budget\"")]
    [InlineData("the build is done", "\"the build\"")]
    public void What_is_no_message_is_not_waited_for_as_one(string said, string thing)
    {
        Allow("discord");
        _way.Look(said, "message").Should().Match<TheKrystalShip.Agent.Mcp.ToolOutcome>(o => o.IsError && o.Content.Contains("window_closes") && o.Content.Contains(thing));
        _way.Look("Alex writes", "message").IsError.Should().BeFalse();
    }

    // ---- waiting ------------------------------------------------------------------

    [Fact]
    public void A_wait_is_over_with_the_next_one_of_whom_it_is_for_and_not_with_what_came_before()
    {
        Allow("discord", "mail");
        Tell("discord", "Alex", "Old");
        var made = _way.Look("Alex", "message").Progress!;
        made.Should().Match<WatchedProgress>(p => p.Name == "Alex writes" && p.State == ProgressStates.Going && p.Detail == "Discord, Mail · Nothing yet");
        _way.Look("Alex", "message").Progress!.Again.Should().Equal(made.Again, "the same wait asked for again is the same");

        Tell("mail", "Marta", "Alex is ill");
        _way.Look(made.Again!["name"]).Progress!.State.Should().Be(ProgressStates.Going, "who is only spoken of has not written");
        Tell("discord", "Alex", "On my way");
        var came = _way.Look(made.Again["name"]);
        came.Content.Should().Contain("Alex: On my way").And.NotContain("Old");
        came.Progress!.Should().Match<WatchedProgress>(p => p.Name == "Alex wrote" && p.State == ProgressStates.Over && p.Detail == "Discord · On my way" && p.Place == "program:discord");

        var next = came.Progress!.Next!["name"];
        _way.Look(next).Progress!.State.Should().Be(ProgressStates.Going);
        Tell("discord", "Alex", "Here");
        _way.Look(next).Content.Should().Contain("Here").And.NotContain("On my way");
    }

    [Fact]
    public void What_the_system_still_listed_of_a_program_just_switched_on_ends_no_wait()
    {
        Allow("mail");
        _clock.Advance(TimeSpan.FromHours(1));
        var made = _way.Look(null, "message").Progress!;
        made.Name.Should().Be("Somebody writes");
        Allow("mail", "discord");
        _source.Tell("discord", Noon, "Alex", "Old");
        _way.Look(made.Again!["name"]).Progress!.State.Should().Be(ProgressStates.Going);
        _way.Look("Alex", "message").Content.Should().Contain("Old");
    }

    [Fact]
    public void Several_at_once_and_a_whole_program_are_told_as_what_they_are()
    {
        Allow("discord");
        var made = _way.Look("Discord", "message").Progress!;
        made.Name.Should().Be("New in Discord");
        Tell("discord", "Alex", "One");
        _way.Look(made.Again!["name"]).Progress!.Name.Should().Be("Alex wrote");
        Tell("discord", "Marta", "Two");
        var both = _way.Look(made.Again["name"]);
        both.Progress!.Name.Should().Be("2 new notifications");
        both.Content.Should().Contain("One").And.Contain("Two");
    }

    // ---- the link -----------------------------------------------------------------------------

    [Fact]
    public async Task The_agent_reads_what_the_app_keeps_and_the_next_agent_does_too()
    {
        var name = "notices-" + Guid.NewGuid().ToString("N");
        Allow("discord");
        Tell("discord", "Alex", "One");
        var asked = new SemaphoreSlim(0);
        using var app = new NoticeVoice(_book, () => asked.Release(), name);
        using (var agent = new LinkedNotices(name))
        {
            Holds(() => agent.Now()?.Kept.Count == 1);
            Tell("discord", "Alex", "Two");
            Holds(() => agent.Now()?.Kept.Count == 2);
            (await agent.OpenSettingsAsync(CancellationToken.None)).Should().BeTrue();
            (await asked.WaitAsync(TimeSpan.FromSeconds(20))).Should().BeTrue();
        }

        using var next = new LinkedNotices(name);
        Holds(() => next.Now() is { Kept.Count: 2, On: ["Discord"], Shown: true });
    }

    private static void Holds(Func<bool> condition) => SpinWait.SpinUntil(condition, TimeSpan.FromSeconds(20)).Should().BeTrue();

    [Theory]
    [InlineData("""{"terminals":false,"programs":[{"name":"KeePass","program":"keepass"}]}""", false, 1)]
    [InlineData("{}", true, 0)]
    public void A_file_of_choices_from_before_there_were_notifications_reads_with_none_switched_on(string written, bool terminals, int programs)
    {
        var file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, written);
            OffLimitsChoices.Read(file).Should().Match<OffLimitsChoices>(c => c.Terminals == terminals && c.Programs.Count == programs && c.Notifications.Count == 0);
        }
        finally
        {
            File.Delete(file);
        }
    }

    // ---- Linux --------------------------------------------------------------------------------

    [Theory]
    [InlineData("Discord", "", "discord.desktop")]
    [InlineData("whatever", "org.mozilla.firefox", "org.mozilla.firefox.desktop")]
    [InlineData("whatever", "org.mozilla.firefox.desktop", "org.mozilla.firefox.desktop")]
    [InlineData("notify-send", "", null)]
    [InlineData("", "", null)]
    public void On_Linux_the_program_is_the_entry_it_names_or_the_one_it_is_called_by(string app, string entry, string? program) =>
        NoticeBus.Whose([new AppEntry("Discord", ["discord"], false) { Id = "discord.desktop" }, new AppEntry("Firefox", ["firefox"], false) { Id = "org.mozilla.firefox.desktop" }], app, entry).Should().Be(program);

    [Fact]
    public void On_Linux_the_marks_of_a_text_are_taken_off_and_the_site_before_it()
    {
        NoticeBus.Bare("<b>On</b> my way &amp; <3").Trim().Should().Be("On  my way & <3");
        NoticeBus.Bare("<a href=\"https://chat.example/\">chat.example</a>\n\nOn my way").Should().Be("On my way");
        NoticeBus.Bare("<a href=\"https://chat.example/\">chat.example</a> is down").Trim().Should().Be("chat.example  is down");
    }
}
