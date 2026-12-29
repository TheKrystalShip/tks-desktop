using TheKrystalShip.Agent.Mcp;
using TheKrystalShip.Desktop.Screen;

namespace Desktop.Tests;

/// <summary>That an open menu is shown and read alone, and what is behind it is not waited for.</summary>
public class MenuTests
{
    private static readonly Area Place = new(0, 0, 640, 480), Drops = new(320, 160, 160, 128), Video = new(0, 200, 160, 160);

    private static ControlInfo A(string name, ControlKind kind, int x, int y, MenuInfo? menu = null) => new(name, kind, new Area(x, y, 64, 16), Menu: menu);

    private static List<ControlInfo> Page => [A("Stream", ControlKind.Item, 16, 64), .. Enumerable.Range(1, 40).Select(i => A($"Channel {i}", ControlKind.Link, 200, i * 11))];

    private static List<ControlInfo> Menu(bool apart) => [A("Mute", ControlKind.Menu, 330, 170, new(Drops, apart)), A("Pop out", ControlKind.Menu, 330, 200, new(Drops, apart))];

    // A window whose right click opens a menu, that the system tells of.
    private static WindowInfo Opening(Bench bench, bool apart, bool told = true)
    {
        bench.Desktop.Signals = new WindowSignals();
        var window = bench.Desktop.Put("Discord", "discord", Place);
        bench.Desktop.Says[window.Id] = Page;
        bench.Desktop.OnInput = what =>
        {
            if (what.StartsWith("click", StringComparison.Ordinal))
            {
                var opens = what.Contains("Right", StringComparison.Ordinal);
                bench.Desktop.Says[window.Id] = opens ? [.. Menu(apart), .. Menu(apart: false), .. Page] : Page;
                bench.Desktop.Patches.Remove(Drops);
                if (opens)
                    bench.Desktop.Patches[Drops] = 200;
                if (told)
                    bench.Desktop.Signals.Tell(window.Id, opens ? WindowMoment.MenuOpened : WindowMoment.MenuClosed);
            }
        };
        return window;
    }

    private static Task<ToolOutcome> Click(Bench bench, CallMeta call, string target, MouseButton button) =>
        bench.Hands.ClickAsync(call, target, null, button, 1, "Clicked.", null, default);

    private static (int Width, int Height) Size(ToolOutcome outcome)
    {
        var png = outcome.Pictures.Should().ContainSingle().Which.Bytes.Span;
        return (System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(png[16..]), System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(png[20..]));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_menu_is_shown_alone_and_soon_with_a_video_behind_it(bool apart)
    {
        using var bench = new Bench();
        Opening(bench, apart);
        var call = await bench.LookedAsync();
        byte shade = 60;
        // It shows along the menu's edge too, by a hair.
        bench.Desktop.OnSight = () => bench.Desktop.Patches[Video] = bench.Desktop.Patches[new Area(Drops.X, Drops.Bottom - 2, Drops.Width, 2)] = shade = (byte)(shade >= 220 ? 60 : shade + 40);
        var before = bench.Clock.GetUtcNow();

        var outcome = await Click(bench, call, "Stream", MouseButton.Right);

        Size(outcome).Should().Be((Drops.Width, Drops.Height));
        outcome.Content.Should().Contain("Menus: Mute; Pop out").And.NotContain("Channel 1").And.Contain("shows the menu that is open");
        (bench.Clock.GetUtcNow() - before).Should().BeLessThan(TimeSpan.FromMilliseconds(600));
    }

    [Fact]
    public async Task Once_it_is_closed_the_window_is_shown_again()
    {
        using var bench = new Bench();
        Opening(bench, apart: false);
        var call = await bench.LookedAsync();
        await Click(bench, call, "Stream", MouseButton.Right);
        bench.Reads();

        var outcome = await Click(bench, call, "Mute", MouseButton.Left);

        bench.Desktop.Log.Should().Contain("move 362,178");
        Size(outcome).Should().Be((Place.Width, Place.Height));
        outcome.Content.Should().Contain("Channel 1").And.NotContain("Pop out");
    }

    [Fact]
    public async Task A_menu_that_always_stands_in_a_page_is_part_of_it()
    {
        using var bench = new Bench();
        bench.Desktop.Signals = new WindowSignals();
        var window = bench.Desktop.Put("Shop", "msedge", Place);
        bench.Desktop.Says[window.Id] = [.. Menu(apart: false), .. Page];

        var outcome = await bench.Hands.LookAsync(bench.Ask(), default);

        Size(outcome).Should().Be((Place.Width, Place.Height));
        outcome.Content.Should().Contain("Mute").And.Contain("Channel 1");
    }

    [Fact]
    public async Task What_stands_behind_it_can_still_be_clicked()
    {
        using var bench = new Bench();
        Opening(bench, apart: true);
        var call = await bench.LookedAsync();
        await Click(bench, call, "Stream", MouseButton.Right);
        bench.Reads();

        await Click(bench, call, "Channel 1", MouseButton.Left);

        bench.Desktop.Log.Should().Contain("move 232,19");
    }

    [Fact]
    public async Task What_a_browser_goes_on_naming_of_a_menu_that_is_closed_is_left_out()
    {
        using var bench = new Bench();
        var window = Opening(bench, apart: true);
        var call = await bench.LookedAsync();
        await Click(bench, call, "Stream", MouseButton.Right);
        bench.Reads();
        bench.Desktop.OnInput += what =>
        {
            if (what.StartsWith("click Left", StringComparison.Ordinal))
                bench.Desktop.Says[window.Id] = [.. Page, .. Menu(apart: false).Select(c => c with { Menu = null })];
        };

        var outcome = await Click(bench, call, "Mute", MouseButton.Left);

        outcome.Content.Should().Contain("Channel 1").And.NotContain("Pop out");
    }
}
