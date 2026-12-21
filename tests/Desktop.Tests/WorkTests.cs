using System.Net;

using Microsoft.Extensions.Time.Testing;

using TheKrystalShip.Desktop;
using TheKrystalShip.Desktop.Harness;
using TheKrystalShip.Desktop.Screen;
using TheKrystalShip.Testing;

namespace Desktop.Tests;

public class WorkTests
{
    private static readonly MonitorInfo Main = new(1, new Area(0, 0, 100, 100), true, 1);
    private readonly FakeTimeProvider _clock = new();
    private readonly FakeHarness _harness = new();
    private readonly FakeBubble _bubble = new();

    [Fact]
    public async Task The_bubble_is_there_until_the_turn_ends()
    {
        using var work = new Work(_harness, _bubble, _clock);

        work.On("t1", Main);
        _bubble.On.Should().Be(Main);
        _harness.Ends.SetResult(true);

        await Eventually.Holds(() => _bubble.On is null);
    }

    [Fact]
    public async Task With_a_harness_that_cannot_say_it_goes_after_a_while_without_a_call()
    {
        using var work = new Work(_harness, _bubble, _clock);
        work.On("t1", Main);
        _harness.Ends.SetResult(false);

        // The wait begins once the harness has failed to say, so the clock is moved until it has run out.
        await Eventually.Holds(() =>
        {
            _clock.Advance(Work.Quiet);
            return _bubble.On is null;
        });
    }

    private sealed class Answers(Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => Task.FromResult(answer(request));
    }

    [Fact]
    public async Task The_harness_is_asked_as_its_protocol_says()
    {
        var asked = new List<string>();
        using var http = new HttpClient(new Answers(r =>
        {
            asked.Add($"{r.Method} {r.RequestUri!.AbsolutePath} {r.Headers.GetValues("X-Assistant-Agent").Single()}");
            return new HttpResponseMessage(r.Method == HttpMethod.Post ? HttpStatusCode.NoContent : HttpStatusCode.OK) { Content = new StringContent("event: turn.final\n\n") };
        })) { BaseAddress = new Uri("http://harness.test") };
        var link = new HarnessLink(http, "desktop");

        (await link.HaltAsync(default)).Should().BeTrue();
        (await link.TurnEndedAsync("turn 1", default)).Should().BeTrue();

        asked.Should().Equal("POST /halt desktop", "GET /turns/turn%201/events desktop");
    }

    [Fact]
    public async Task A_harness_that_is_not_there_is_no_failure_of_the_agent()
    {
        using var http = new HttpClient(new Answers(_ => throw new HttpRequestException("refused"))) { BaseAddress = new Uri("http://harness.test") };
        var link = new HarnessLink(http, "desktop");

        (await link.HaltAsync(default)).Should().BeFalse();
        (await link.TurnEndedAsync("t", default)).Should().BeFalse();
    }

    [Fact]
    public void Settings_are_read_and_a_wrong_one_is_named()
    {
        var set = new Dictionary<string, string> { ["TKS_DESKTOP_TERMINALS"] = "true", ["TKS_DESKTOP_ACCENT"] = "#102030", ["TKS_DESKTOP_PICTURE"] = "1280x720" };
        var settings = DesktopSettings.From(set.GetValueOrDefault);

        (settings.Terminals, settings.Accent, settings.Picture).Should().Be((true, ((byte)0x10, (byte)0x20, (byte)0x30), (1280, 720)));
        DesktopSettings.From(_ => null).Should().Be(new DesktopSettings());
        FluentActions.Invoking(() => DesktopSettings.From(n => n == "TKS_DESKTOP_HARNESS" ? "nowhere" : null)).Should().Throw<FormatException>().WithMessage("TKS_DESKTOP_HARNESS*");
    }
}
