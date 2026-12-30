using TheKrystalShip.Agent.Mcp;
using TheKrystalShip.Desktop.Waiting;

namespace TheKrystalShip.Desktop.Tools;

/// <summary>What a tool call finds in its services: the host that serves it, the one operator, and what goes on by itself.</summary>
internal sealed class ToolServices(IToolHost host, Operator hands, UnderWay underWay) : IServiceProvider
{
    public object? GetService(Type serviceType) =>
        serviceType == typeof(IToolHost) ? host : serviceType == typeof(Operator) ? hands : serviceType == typeof(UnderWay) ? underWay : null;
}
