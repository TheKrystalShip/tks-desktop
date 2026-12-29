using TheKrystalShip.Agent.Mcp;
using TheKrystalShip.Desktop.Screen;
using TheKrystalShip.Desktop.Tools;
using TheKrystalShip.Desktop.Windows;

namespace Desktop.Tests;

/// <summary>Which note on how things are done the model is given, and when.</summary>
public class HowToTests
{
    private const string Opens = "How to do common things in this window:";

    private static string? For(string program, string type = "Window", params ControlInfo[] controls)
    {
        var window = new WindowInfo(1, "it", program, type, new Area(0, 0, 1000, 800)) { Sort = FileExplorer.SortOf(program, type) };
        return HowTo.For(window, OnScreen.Of(controls, window.Bounds));
    }

    [Fact]
    public void A_note_goes_by_the_kind_of_window()
    {
        For("explorer", "CabinetWClass").Should().Be("files-and-folders");
        For("explorer", "Progman").Should().BeNull();
        For("firefox").Should().Be("web-pages");
        For("winword").Should().Be("text-documents");
        For("an-editor", "Window", new ControlInfo("Text", ControlKind.Field, new Area(0, 100, 1000, 700))).Should().Be("text-documents");
        For("a-chat", "Window", new ControlInfo("Message", ControlKind.Field, new Area(200, 740, 780, 50))).Should().BeNull();
    }

    [Theory]
    [InlineData("files-and-folders")]
    [InlineData("web-pages")]
    [InlineData("text-documents")]
    public void Each_line_of_a_note_says_what_it_is_for_and_stands_alone(string note)
    {
        var lines = HowTo.Told(note).Trim().Split('\n');
        lines[0].Should().Be(Opens);
        lines[1..].Should().NotBeEmpty().And.OnlyContain(l => l.StartsWith("- To ") && l.Contains(": ") && l.EndsWith('.')).And.NotContain(l => l.Contains("the same", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task It_is_given_once_in_a_request_for_each_kind_of_window()
    {
        using var bench = new Bench();
        bench.Desktop.Put("Mill Lane Market", "msedge");
        bench.Desktop.Put("Letter", "notepad");
        async Task<string> Look(CallMeta call, string? window)
        {
            bench.Reads();
            bench.Desktop.Shade++;
            return (window is null ? await bench.Hands.LookAsync(call, default) : await bench.Hands.SwitchAsync(call, window, default)).Content;
        }

        var call = bench.Ask();
        (await Look(call, null)).Should().Contain(Opens).And.Contain("the end of a document");
        (await Look(call, null)).Should().NotContain(Opens);
        (await Look(call, "Mill Lane Market")).Should().Contain("browser tab");
        (await Look(call, "Letter")).Should().NotContain(Opens);
        (await Look(bench.Ask("t2"), null)).Should().Contain(Opens);
    }
}
