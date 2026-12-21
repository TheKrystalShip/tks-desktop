using TheKrystalShip.Agent.Mcp;

namespace TheKrystalShip.Desktop.Tools;

/// <summary>What a tool call finds in its services: the host that serves it and the one operator.</summary>
internal sealed class ToolServices(IToolHost host, Operator hands) : IServiceProvider
{
    public object? GetService(Type serviceType) =>
        serviceType == typeof(IToolHost) ? host : serviceType == typeof(Operator) ? hands : null;
}
