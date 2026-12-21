using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

using TheKrystalShip.Agent.Mcp;
using TheKrystalShip.Desktop;
using TheKrystalShip.Desktop.Harness;
using TheKrystalShip.Desktop.Stop;
using TheKrystalShip.Desktop.Tools;
using TheKrystalShip.Desktop.Windows;

if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
{
    Console.Error.WriteLine("tks-desktop works a Windows desktop, from Windows 10 version 2004 on.");
    return 1;
}

DesktopSettings settings;
try
{
    settings = DesktopSettings.From(Environment.GetEnvironmentVariable);
}
catch (FormatException ex)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

var clock = TimeProvider.System;
var desktop = new WindowsDesktop();
var stop = new EmergencyStop(clock, desktop.ReleaseAll);
using var bubble = new BubbleWindow(settings.Accent);
using var http = new HttpClient { BaseAddress = settings.Harness, Timeout = Timeout.InfiniteTimeSpan };
using var work = new Work(new HarnessLink(http, settings.Agent), bubble, clock);
stop.Pulled += work.Stopped;
stop.Pulled += () => Console.Error.WriteLine("The person pulled the emergency stop.");
using var keyboard = new KeyboardWatch(stop);
using var hands = new Operator(desktop, stop, work, settings, clock);

var host = new LocalToolHost(new AgentToolSet { Json = DesktopJson.Default }.AddGeneratedTools(), new LocalOwner(Environment.UserName), clock);
var services = new ToolServices(host, hands);
var options = new McpServerOptions
{
    ServerInfo = new Implementation { Name = "tks-desktop", Version = typeof(DesktopSettings).Assembly.GetName().Version!.ToString(3) },
    ServerInstructions = Instructions.Text,
    ToolCollection = [.. host.Tools],
};
await using var server = McpServer.Create(new StdioServerTransport("tks-desktop"), options, serviceProvider: services);
await server.RunAsync();
return 0;
