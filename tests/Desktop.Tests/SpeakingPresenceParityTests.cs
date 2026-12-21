using System.Text.Json;
using System.Text.Json.Serialization;

using TheKrystalShip.Desktop.Bubble;

namespace Desktop.Tests;

/// <summary>
/// The bubble's model is held to the reference, krystal-chat's <c>speakingPresence.js</c>: the reference's states for the
/// level traces every port shares are the expected values, frame by frame
/// (<c>kgsm-docs/decisions/0193-the-speaking-bubble-is-the-same-on-every-surface.md</c>).
/// </summary>
/// <remarks>
/// Both compute in doubles with the same operations in the same order, so only the last bit of sin and exp can differ,
/// through springs that damp it, and the traces are written to twelve digits. The smallest motion drawn in a frame is about 1e-3.
/// </remarks>
public class SpeakingPresenceParityTests
{
    private const double Tolerance = 1e-6;

    internal sealed record Trace(string Reference, Row[] Frames);

    internal sealed record Row(double Dt, double Level, string[] Events, Pose State, double[]? Field);

    internal sealed record Pose(
        string Phase, bool Alive, bool Calm, double Y, double Opacity, double Scale, double Level, double Slow, double CoreR, double[][] Points,
        double[][] Rings, double GlowOpacity, double GlowScale, double Back, bool Muted, double Mute, double Mark, double Depth, double LevelDepth);

    internal sealed record Constants(
        double BOX, double CORE, double REST, double TOP, double EDGE, int STEP, double MUTED_OPACITY, double POSE_EASE);

    private static readonly PresenceJson Json = new(new JsonSerializerOptions(JsonSerializerDefaults.Web));

    private static string Resource(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "presence", name + ".json"));

    [Fact]
    public void The_constants_are_the_reference_s()
    {
        var c = JsonSerializer.Deserialize(Resource("constants"), Json.Constants)!;

        (SpeakingPresence.Box, SpeakingPresence.Core, SpeakingPresence.Rest, SpeakingPresence.Top).Should().Be((c.BOX, c.CORE, c.REST, c.TOP));
        (BubbleShape.Edge, BubbleShape.Step).Should().Be((c.EDGE, c.STEP));
        (SpeakingPresence.MutedOpacity, SpeakingPresence.PoseEase).Should().Be((c.MUTED_OPACITY, c.POSE_EASE));
    }

    [Theory]
    [InlineData("envelope")]
    [InlineData("drawBack")]
    [InlineData("mute")]
    [InlineData("dropAndRise")]
    [InlineData("reduced")]
    [InlineData("pacing")]
    public void Every_frame_is_the_reference_s(string name)
    {
        var trace = JsonSerializer.Deserialize(Resource(name), Json.Trace)!;
        var model = new SpeakingPresence();
        var field = new float[BubbleShape.Side * BubbleShape.Side];
        var fields = 0;
        for (var i = 0; i < trace.Frames.Length; i++)
        {
            var row = trace.Frames[i];
            foreach (var e in row.Events)
            {
                Action told = e switch
                {
                    "start" => () => model.Start(),
                    "start-reduced" => () => model.Start(reduced: true),
                    "stop" => model.Stop,
                    "back" => () => model.DrawBack(true),
                    "front" => () => model.DrawBack(false),
                    "mute" => () => model.Mute(true),
                    "unmute" => () => model.Mute(false),
                    _ => throw new InvalidOperationException($"unknown event {e}"),
                };
                told();
            }

            var s = model.Step(row.Dt, row.Level);
            var x = row.State;
            (s.Phase.ToString().ToLowerInvariant(), s.Alive, s.Calm, s.Muted).Should().Be((x.Phase, x.Alive, x.Calm, x.Muted), $"{name} frame {i}");
            double[] mine =
            [
                s.Y, s.Opacity, s.Scale, s.Level, s.Slow, s.CoreR, s.GlowOpacity, s.GlowScale, s.Back, s.Mute, s.Mark, s.Depth, s.LevelDepth,
                .. s.Points.SelectMany(p => new[] { p.X, p.Y, p.R }), .. s.Rings.SelectMany(r => new[] { r.Opacity, r.Scale }),
            ];
            double[] theirs =
            [
                x.Y, x.Opacity, x.Scale, x.Level, x.Slow, x.CoreR, x.GlowOpacity, x.GlowScale, x.Back, x.Mute, x.Mark, x.Depth, x.LevelDepth,
                .. x.Points.SelectMany(p => p), .. x.Rings.SelectMany(r => r),
            ];
            mine.Zip(theirs, (a, b) => Math.Abs(a - b)).Max().Should().BeLessThan(Tolerance, $"{name} frame {i}");

            if (row.Field is not { } expected)
                continue;
            BubbleShape.Field(s, field);
            field.Zip(expected, (a, b) => Math.Abs(a - b)).Max().Should().BeLessThan(Tolerance, $"the field of {name} frame {i}");
            fields++;
        }

        fields.Should().BePositive();
    }

    [Fact]
    public void At_rest_it_is_drawn_as_a_plain_circle_of_the_accent()
    {
        var model = new SpeakingPresence();
        model.Start(reduced: true);
        var state = model.Step(0.016, 0);
        var pixels = new byte[164 * 164 * 4];

        new BubblePainter().Paint(state, 164, (0x40, 0xA0, 0xC0), pixels);

        (byte B, byte G, byte R, byte A) At(int x, int y) => (pixels[(y * 164 + x) * 4], pixels[(y * 164 + x) * 4 + 1], pixels[(y * 164 + x) * 4 + 2], pixels[(y * 164 + x) * 4 + 3]);
        At(82, 82).Should().Be((0xC0, 0xA0, 0x40, 255));
        At(82 + 30, 82).A.Should().Be(255);
        At(82, 82 - 30).A.Should().Be(255);
        At(82 + 48, 82).A.Should().BeLessThan(20, "outside the core there is the glow alone");
        At(1, 1).A.Should().Be(0);
    }
}

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(SpeakingPresenceParityTests.Trace))]
[JsonSerializable(typeof(SpeakingPresenceParityTests.Constants))]
internal sealed partial class PresenceJson : JsonSerializerContext;
