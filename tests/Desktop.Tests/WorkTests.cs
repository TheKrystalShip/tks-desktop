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
    public void The_bubble_is_there_until_its_turn_ends()
    {
        var work = new Work(_harness, _bubble, _clock);

        work.On("t1", Main);
        work.Ended("t0");
        _bubble.On.Should().Be(Main);
        work.Ended("t1");

        _bubble.On.Should().BeNull();
    }

    [Fact]
    public void A_call_that_comes_after_its_turn_s_end_brings_no_bubble_and_the_next_turn_does()
    {
        var work = new Work(_harness, _bubble, _clock);
        work.Ended("t1");

        work.On("t1", Main);
        _bubble.On.Should().BeNull();
        work.On("t2", Main);

        _bubble.On.Should().Be(Main);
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
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        })) { BaseAddress = new Uri("http://harness.test") };
        var link = new HarnessLink(http, "desktop");

        (await link.HaltAsync(default)).Should().BeTrue();

        asked.Should().Equal("POST /halt desktop");
    }

    [Fact]
    public async Task A_harness_that_is_not_there_is_no_failure_of_the_agent()
    {
        using var http = new HttpClient(new Answers(_ => throw new HttpRequestException("refused"))) { BaseAddress = new Uri("http://harness.test") };
        var link = new HarnessLink(http, "desktop");

        (await link.HaltAsync(default)).Should().BeFalse();
    }

    [Fact]
    public void Settings_are_read_and_a_wrong_one_is_named()
    {
        var set = new Dictionary<string, string> { ["TKS_DESKTOP_ACCENT"] = "#102030", ["TKS_DESKTOP_PICTURE"] = "1280x720" };
        var settings = DesktopSettings.From(set.GetValueOrDefault);

        (settings.Accent, settings.Picture).Should().Be((((byte)0x10, (byte)0x20, (byte)0x30), (1280, 720)));
        DesktopSettings.From(_ => null).Should().Be(new DesktopSettings());
        FluentActions.Invoking(() => DesktopSettings.From(n => n == "TKS_DESKTOP_HARNESS" ? "nowhere" : null)).Should().Throw<FormatException>().WithMessage("TKS_DESKTOP_HARNESS*");
    }
}
