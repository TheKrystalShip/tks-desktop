using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

using TheKrystalShip.Agent.Mcp;
using TheKrystalShip.Desktop;
using TheKrystalShip.Desktop.App;
using TheKrystalShip.Desktop.Bubble;
using TheKrystalShip.Desktop.Captures;
using TheKrystalShip.Desktop.Clipboards;
using TheKrystalShip.Desktop.Harness;
using TheKrystalShip.Desktop.Pages;
using TheKrystalShip.Desktop.Screen;
using TheKrystalShip.Desktop.Stop;
using TheKrystalShip.Desktop.Tools;
using TheKrystalShip.Desktop.Windows;
using TheKrystalShip.Desktop.Windows.App;

if (args is [StackPlan.RemoveRole] && OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
    return DesktopApp.RemoveModels();

// The harness starts this program as the agent. Started by a person on Windows it is the app, which runs everything.
if (args is not [StackPlan.AgentRole] && OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
    return DesktopApp.Run();

DesktopSettings settings;
OffLimits offLimits;
Platform platform;
try
{
    settings = DesktopSettings.From(Environment.GetEnvironmentVariable);
    offLimits = OffLimits.Read(AppContext.BaseDirectory, Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));
    platform = Platform.Here();
}
catch (Exception ex) when (ex is FormatException or PlatformNotSupportedException or InvalidOperationException)
{
    Console.Error.WriteLine(ex.Message);
    return 1;
}

var clock = TimeProvider.System;
using var desktop = platform.Desktop as IDisposable;
var stop = new EmergencyStop(clock, platform.Desktop.ReleaseAll);
using var drawn = settings.Bubble ? new BubbleThread(platform.Bubble, settings.Accent) : null;
IBubble bubble = drawn is null ? new NoBubble() : drawn;
using var http = new HttpClient { BaseAddress = settings.Harness, Timeout = Timeout.InfiniteTimeSpan };
var work = new Work(new HarnessLink(http, settings.Agent), bubble, clock);
stop.Pulled += work.Stopped;
stop.Pulled += () => Console.Error.WriteLine("The person pulled the emergency stop.");
using var keyboard = platform.Watch(stop);
using var button = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041) ? new StopSignal(stop) : null;
using var outline = platform.Outline is { } surface ? new OutlineThread(surface) : null;
var captures = outline is null ? null : new CaptureParts(
    // Where the app shows the bubble, it is told, and else the agent's own is.
    outline, drawn is null ? token => CaptureTalk.OpenAsync(token) : _ => Task.FromResult<ICaptureTalk>(new BubbleTalk(drawn, settings.Accent)),
    Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), Environment.GetFolderPath(Environment.SpecialFolder.MyVideos));
if (outline is not null)
    stop.Pulled += () => outline.Close(atOnce: true);
var clipboard = platform.Desktop.Clipboard is null ? null
    : new ClipboardHistory(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "tks-assistant", "clipboard"), clock);
using var hands = new Operator(platform.Desktop, stop, work, offLimits, settings, new PageSignals(), clock, captures, clipboard);

var host = new LocalToolHost(new AgentToolSet { Json = DesktopJson.Default }.AddGeneratedTools(), new LocalOwner(Environment.UserName), clock);
if (offLimits.Tools.FirstOrDefault(name => host.Tools.All(t => t.ProtocolTool.Name != name)) is { } unknown)
{
    Console.Error.WriteLine($"{OffLimits.FileName} switches off a tool '{unknown}', and there is none of that name: {string.Join(", ", host.Tools.Select(t => t.ProtocolTool.Name))}.");
    return 1;
}

var services = new ToolServices(host, hands);
var options = new McpServerOptions
{
    ServerInfo = new Implementation { Name = "tks-desktop", Version = typeof(DesktopSettings).Assembly.GetName().Version!.ToString(3) },
    ServerInstructions = Instructions.For(
        ComputerState.System(),
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), clipboard is not null),
    // What this system cannot do the model is not offered.
    ToolCollection = [.. host.Tools.Where(t => !offLimits.Tools.Contains(t.ProtocolTool.Name) && (platform.Desktop.Arranges || t.ProtocolTool.Name != ArrangeWindowTool.Name)
        && (platform.Desktop.KnowsMedia || t.ProtocolTool.Name != MediaTool.Name)
        && (captures is not null || t.ProtocolTool.Name != CaptureTool.Name)
        && (clipboard is not null || t.ProtocolTool.Name != PasteTool.Name))],
};
// What took this many actions once is worth a line of the person's memory: the way there is shorter the next time.
const int learnsAfter = 3;
options.DeclareAgent(new AgentSettings { Beside = offLimits.Tools.Contains(WhatIsOpenTool.Name) ? null : WhatIsOpenTool.Name, LearnsAfter = learnsAfter });
options.OnTurnEnded(ended => work.Ended(ended.TurnId));
await using var server = McpServer.Create(new StdioServerTransport("tks-desktop"), options, serviceProvider: services);
await server.RunAsync();
return 0;
