using TheKrystalShip.Agent.Mcp;
using TheKrystalShip.Desktop;
using TheKrystalShip.Desktop.Notices;
using TheKrystalShip.Desktop.Screen;

namespace Desktop.Tests;

/// <summary>Answering somebody who wrote: which chat it is, the way there, and that nothing is sent anywhere else.</summary>
public sealed class ReplyTests : IDisposable
{
    private sealed class Kept(params Notice[] notices) : INotices
    {
        public NoticesTold? Now() => new(true, ["Discord"], [], notices);
        public event Action? Changed { add { } remove { } }
        public Task<bool> OpenSettingsAsync(CancellationToken cancellationToken) => Task.FromResult(false);
        public void Dispose() { }
    }

    private static readonly Area Whole = new(0, 0, 900, 700), Box = new(200, 620, 600, 40);
    private static readonly string[] Keys = ["win", "a"];

    private readonly Bench _bench;
    private readonly WindowInfo _news;
    private readonly WindowInfo _chat;
    private WindowInfo? _list;
    private bool _sends = true;
    private string _open = "Marta";
    private readonly Dictionary<string, List<string>> _said = new() { ["Marta"] = ["See you"], ["Jake"] = ["hello", "will you be on later?"], ["Big Jake"] = ["will you be on later?"] };
    private string _field = "";

    public ReplyTests()
    {
        _bench = new Bench(without: all => all with { NoticeKeys = Keys });
        _chat = Desktop.Put("@Marta - Discord", "discord", Whole);
        _news = Desktop.Put("The news", "firefox", Whole);
        Show("Marta");
        Desktop.Focus(_news);
        Desktop.OnInput = Does;
    }

    public void Dispose() => _bench.Dispose();

    private FakeDesktop Desktop => _bench.Desktop;

    private static Notice From(string who, string text, int minute = 0) => new("discord", "Discord", JumpingClock.Start.AddMinutes(minute), who, text);

    private Task<ToolOutcome> Reply(CallMeta call, string person = "Jake", string text = "I'll be on after dinner", params Notice[] notices) =>
        _bench.Hands.ReplyAsync(call, new Messages(new Kept(notices.Length > 0 ? notices : [From("Jake", "will you be on later?")]), _bench.Clock), person, text, default);

    private string Typed => string.Concat(Desktop.Log.Where(l => l.StartsWith("type ", StringComparison.Ordinal)).Select(l => l[5..]));

    // The chat's window with one of its chats open.
    private void Show(string who)
    {
        (_open, var window) = (who, _chat with { Title = $"@{who} - Discord" });
        Desktop.Open[Desktop.Open.FindIndex(w => w.Id == _chat.Id)] = window;
        if (Desktop.Focused()?.Id == _chat.Id)
            Desktop.Focus(window);
        Draw();
    }

    private void Draw() => Desktop.Says[_chat.Id] =
    [
        new("Jake", ControlKind.Link, new Area(0, 100, 180, 30)), new("will you be on later?", ControlKind.Text, new Area(0, 130, 180, 20)),
        .. _said[_open].Select((t, i) => new ControlInfo(t, ControlKind.Text, new Area(220, 100 + 30 * i, 300, 20))),
        new("Message @" + _open, ControlKind.Field, Box, Focused: Desktop.Focused()?.Id == _chat.Id, Value: "\uFEFF" + _field),
    ];

    // What the system and the chat make of an input.
    private void Does(string input)
    {
        if (input == "a down" && _list is null)
        {
            _list = Desktop.Put("Action center", "shellexperiencehost", new Area(700, 0, 300, 800), shell: true);
            Desktop.Says[_list.Id] = [new("Marta. See you. Received at 11:00", ControlKind.Item, new Area(710, 10, 280, 60)), new("Jake. will you be on later? . Received at 12:00", ControlKind.Item, new Area(710, 80, 280, 60))];
        }
        else if (input.StartsWith("click", StringComparison.Ordinal) && _list is not null)
        {
            Desktop.Open.Remove(_list);
            _list = null;
            Desktop.Focus(Desktop.Open.First(w => w.Id == _chat.Id));
            Show("Jake");
        }
        else if (Desktop.Focused()?.Id == _chat.Id && input.StartsWith("type ", StringComparison.Ordinal))
        {
            _field += input[5..];
            Draw();
        }
        else if (Desktop.Focused()?.Id == _chat.Id && input == "enter down" && _sends)
        {
            _said[_open].Add(_field);
            _field = "";
            Draw();
        }
    }

    // ---- whose chat it is ----------------------------------------------------------------------

    [Theory]
    [InlineData("Jake", "@Jake - Discord", true)]
    [InlineData("Jake", "(3) Jake | Harbour Chat - Google Chrome", true)]
    [InlineData("Jake", "@Big Jake - Discord", false)]
    [InlineData("Jake", "@Jake Miller - Discord", false)]
    [InlineData("Jake", "#general | Harbour - Discord", false)]
    [InlineData("Jake (#general, Harbour)", "#general | Harbour - Discord", true)]
    [InlineData("Jake (#general, Harbour)", "@Jake - Discord", false)]
    [InlineData("Jake (#general, Harbour)", "#other | Harbour - Discord", false)]
    [InlineData("Jake (they/them)", "@Jake (they/them) - Discord", true)]
    public void A_title_names_the_chat_or_another(string who, string title, bool same) => new Chat("d", "Discord", who, []).IsTitled(title).Should().Be(same);

    [Theory]
    [InlineData("Jake", "Message @Jake", true)]
    [InlineData("Jake", "Message Jake", true)]
    [InlineData("Jake", "Enviar mensaje a @Jake", true)]
    [InlineData("Jake", "Type a message to Jake", true)]
    [InlineData("Jake", "Message Big Jake", false)]
    [InlineData("Jake", "Message @Jake Miller", false)]
    [InlineData("Jake (#general, Harbour)", "Message #general", true)]
    [InlineData("Jake (#general, Harbour)", "Message @Jake", false)]
    public void A_field_writes_to_the_chat_or_to_another(string who, string field, bool same) => new Chat("d", "Discord", who, []).IsWrittenIn(field).Should().Be(same);

    [Theory]
    [InlineData("ok", "ok", true)]
    [InlineData("a book", "ok", false)]
    [InlineData("Jake 17:20 will you be on later?", "will you be on later?", true)]
    [InlineData("On my way", "Jake: On my way", true)]
    public void A_short_message_is_known_only_where_it_stands_alone(string shown, string text, bool same) => new Chat("d", "Discord", "Jake", [text]).IsOneOf(shown).Should().Be(same);

    // ---- the way there -------------------------------------------------------------------------

    [Fact]
    public async Task By_the_notification_it_is_sent_and_the_window_before_comes_back()
    {
        var outcome = await Reply(_bench.Ask());
        outcome.IsError.Should().BeFalse(outcome.Content);
        outcome.Content.Should().Contain("Sent to Jake in Discord").And.Contain("stands in the chat").And.Contain("The news");
        outcome.Pictures.Should().BeEmpty();
        _said["Jake"].Should().EndWith("I'll be on after dinner");
        Desktop.Focused()!.Id.Should().Be(_news.Id);
    }

    [Fact]
    public async Task A_chat_that_is_open_already_needs_no_notification()
    {
        Desktop.Focus(Desktop.Open.First(w => w.Id == _chat.Id));
        Show("Jake");
        (await Reply(_bench.Ask())).Content.Should().Contain("Sent to Jake");
        Desktop.Log.Should().NotContain("win down");
        Desktop.Focused()!.Id.Should().Be(_news.Id, "nothing is told of a chat that is open in front");
    }

    [Fact]
    public async Task A_message_that_has_no_name_of_its_own_is_seen_where_it_is_written()
    {
        _said["Jake"].Clear();
        Desktop.Focus(Desktop.Open.First(w => w.Id == _chat.Id));
        Show("Jake");
        Desktop.Unnamed.Add(new("will you be on later?", ControlKind.Text, new Area(0, 100, 150, 20)));
        (await Reply(_bench.Ask())).Content.Should().Contain("may be another one", "it stands in the list of chats");
        Desktop.Unnamed.Add(new("will you be on later?", ControlKind.Text, new Area(220, 100, 300, 20)));
        (await Reply(_bench.Ask("t2"))).Content.Should().Contain("Sent to Jake");
    }

    [Theory]
    [InlineData("Marta")]
    [InlineData("Big Jake")]
    public async Task Where_another_chat_is_open_nothing_is_typed_and_the_model_looks_for_the_right_one(string other)
    {
        Desktop.OnInput = i => { if (!i.StartsWith("a ", StringComparison.Ordinal)) Does(i); };
        Show(other);
        var call = _bench.Ask();
        var not = await Reply(call);
        not.Content.Should().Contain("Nothing was sent to Jake in Discord").And.Contain("Ctrl+K").And.Contain("call reply again");
        not.Pictures.Should().ContainSingle();
        Typed.Should().BeEmpty();

        _bench.Reads();
        (await _bench.Hands.TypeAsync(call, "I'll be on after dinner!", null, null, null, default)).Content.Should().Contain("Only reply sends it");
        Show("Jake");
        _bench.Reads();
        (await Reply(call)).Content.Should().Contain("Sent to Jake");
        Desktop.Focused()!.Id.Should().Be(_news.Id);
    }

    [Fact]
    public async Task One_of_the_same_name_without_the_message_is_not_believed_and_the_search_ends()
    {
        Desktop.OnInput = null;
        _said["Jake"] = ["Who is this?"];
        Desktop.Focus(Desktop.Open.First(w => w.Id == _chat.Id));
        Show("Jake");
        var call = _bench.Ask();
        for (var i = 0; i < 2; i++)
        {
            (await Reply(call)).Content.Should().Contain("may be another one of that name");
            _bench.Reads();
        }

        (await Reply(call)).Content.Should().Contain("Stop here");
        Typed.Should().BeEmpty();
    }

    [Theory]
    [InlineData(60, true)]
    [InlineData(0, false)]
    public async Task A_request_that_ends_without_sending_leaves_the_chat_too_unless_the_person_is_at_it(int still, bool leaves)
    {
        Desktop.OnInput = null;
        var call = _bench.Ask();
        await Reply(call);
        Desktop.Focused()!.Id.Should().Be(_chat.Id);
        Desktop.Untouched = () => TimeSpan.FromSeconds(still);
        await _bench.Hands.EndedAsync("another");
        Desktop.Focused()!.Id.Should().Be(_chat.Id);
        await _bench.Hands.EndedAsync(call.TurnId);
        Desktop.Focused()!.Id.Should().Be(leaves ? _news.Id : _chat.Id);
    }

    [Fact]
    public async Task With_no_other_window_the_chat_is_minimized()
    {
        Desktop.Open.RemoveAll(w => w.Id == _news.Id);
        Desktop.Focus(Desktop.Open.First(w => w.Id == _chat.Id));
        Show("Jake");
        (await Reply(_bench.Ask())).Content.Should().Contain("Sent to Jake");
        Desktop.Open.Single(w => w.Id == _chat.Id).Minimized.Should().BeTrue();
    }

    // ---- what keeps it from being sent -----------------------------------------------------------

    [Fact]
    public async Task What_the_person_began_to_write_there_stays()
    {
        _field = "dear";
        var outcome = await Reply(_bench.Ask());
        outcome.Content.Should().Contain("not sent yet, \"dear\"");
        Typed.Should().BeEmpty();
    }

    [Fact]
    public async Task Another_chat_that_opens_while_it_is_typed_gets_nothing_sent()
    {
        Desktop.OnInput = i =>
        {
            Does(i);
            if (_field == "I'll")
                Show("Marta");
        };
        (await Reply(_bench.Ask())).Content.Should().Contain("so it was not sent");
        Desktop.Log.Should().NotContain("enter down");
        _said["Marta"].Should().Equal("See you");
    }

    [Fact]
    public async Task What_Enter_does_not_send_is_told_as_not_sent()
    {
        _sends = false;
        (await Reply(_bench.Ask())).Content.Should().Contain("Enter did not send it");
    }

    [Fact]
    public async Task Who_is_meant_is_asked_where_two_wrote_and_named_whole_it_is_known()
    {
        Notice[] both = [From("Jake (#general, Harbour)", "Anyone?"), From("Jake", "will you be on later?", 1)];
        var asked = await Reply(_bench.Ask(), notices: both);
        asked.IsError.Should().BeTrue();
        asked.Content.Should().Contain("- Jake in Discord, who").And.Contain("- Jake (#general, Harbour) in Discord, who");
        Desktop.Log.Should().BeEmpty();
        (await Reply(_bench.Ask("t2"), "Jake in Discord", notices: both)).Content.Should().Contain("Sent to Jake in Discord");
    }

    [Fact]
    public async Task Whoever_has_not_written_is_not_answered()
    {
        (await Reply(_bench.Ask(), "Ana")).Content.Should().Contain("Nobody called \"Ana\"").And.Contain("Jake in Discord");
        Desktop.Log.Should().BeEmpty();
    }
}
