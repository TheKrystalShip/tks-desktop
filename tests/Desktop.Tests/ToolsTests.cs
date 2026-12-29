using TheKrystalShip.Agent.Mcp;
using TheKrystalShip.Desktop.Tools;

namespace Desktop.Tests;

public sealed class ToolsTests
{
    [Fact]
    public void Every_tool_can_be_told_to_the_model()
    {
        var host = new LocalToolHost(new AgentToolSet { Json = DesktopJson.Default }.AddGeneratedTools(), new LocalOwner("m"), TimeProvider.System);

        host.Tools.Select(t => t.ProtocolTool.Name).Should().OnlyHaveUniqueItems().And.Contain([ArrangeWindowTool.Name, MoveWindowTool.Name, PasteTool.Name, CaptureTool.Name]);
        host.Tools.Should().OnlyContain(t => t.ProtocolTool.Description!.Length > 0);
    }
}
