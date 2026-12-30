using System.Text.Json;

using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

using TheKrystalShip.Agent.Contracts;
using TheKrystalShip.Agent.Mcp;
using TheKrystalShip.Desktop;
using TheKrystalShip.Desktop.App;
using TheKrystalShip.Desktop.Bubble;
using TheKrystalShip.Desktop.Captures;
using TheKrystalShip.Desktop.Clipboards;
using TheKrystalShip.Desktop.Harness;
using TheKrystalShip.Desktop.Linux;
using TheKrystalShip.Desktop.Notices;
using TheKrystalShip.Desktop.Pages;
using TheKrystalShip.Desktop.Screen;
using TheKrystalShip.Desktop.Stop;
using TheKrystalShip.Desktop.Tools;
using TheKrystalShip.Desktop.Waiting;
using TheKrystalShip.Desktop.Windows.App;

if (args is [StackPlan.RemoveRole])
    return DesktopApp.RemoveModels();
if (args is [StackPlan.ReleaseRole, var setup, var says])
{
    File.WriteAllText(says, JsonSerializer.Serialize(Release.Of(DesktopApp.Version.ToString(), setup), AppJson.Default.Release));
    return 0;
}

// The harness starts this program as the agent. Started by a person it is the app, which runs everything.
if (args is not [StackPlan.AgentRole])
{
    if (OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041))
        return DesktopApp.Run(WindowsApp.Start);
    if (OperatingSystem.IsLinux())
        return DesktopApp.Run(LinuxDesktops.App);
}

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
using var desktop = platform;
Console.Error.WriteLine(platform.Told());
var stop = new EmergencyStop(clock, platform.Hands.ReleaseAll);
using var drawn = settings.Bubble && platform.Bubble is { } shown ? new BubbleThread(shown, settings.Accent) : null;
IBubble bubble = drawn is null ? new NoBubble() : drawn;
using var http = new HttpClient { BaseAddress = settings.Harness, Timeout = Timeout.InfiniteTimeSpan };
var work = new Work(new HarnessLink(http, settings.Agent), bubble, clock);
stop.Pulled += work.Stopped;
stop.Pulled += () => Console.Error.WriteLine("The person pulled the emergency stop.");
using var heard = platform.Watch(stop);
using var outline = platform.Outline is { } surface ? new OutlineThread(surface) : null;
var captures = outline is null ? null : new CaptureParts(
    // Where the app shows the bubble, it is told, and else the agent's own is.
    outline, drawn is null ? token => CaptureTalk.OpenAsync(token) : _ => Task.FromResult<ICaptureTalk>(new BubbleTalk(drawn, settings.Accent)),
    // Made with the first capture where they are not there yet.
    Environment.GetFolderPath(Environment.SpecialFolder.MyPictures, Environment.SpecialFolderOption.DoNotVerify), Environment.GetFolderPath(Environment.SpecialFolder.MyVideos, Environment.SpecialFolderOption.DoNotVerify));
if (outline is not null)
    stop.Pulled += () => outline.Close(atOnce: true);
var clipboard = platform.Clipboard is null ? null
    : new ClipboardHistory(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "tks-assistant", "clipboard"), clock);
using var hands = new Operator(platform, stop, work, offLimits, settings, new PageSignals(), clock, captures, clipboard);

var host = new LocalToolHost(new AgentToolSet { Json = DesktopJson.Default }.AddGeneratedTools(), new LocalOwner(Environment.UserName), clock);
if (offLimits.Tools.FirstOrDefault(name => host.Tools.All(t => t.ProtocolTool.Name != name)) is { } unknown)
{
    Console.Error.WriteLine($"{OffLimits.FileName} switches off a tool '{unknown}', and there is none of that name: {string.Join(", ", host.Tools.Select(t => t.ProtocolTool.Name))}.");
    return 1;
}

// Where the app shows the bubble it keeps the notifications too, since this program starts anew with each model.
using var notices = platform.Notices is not { } hears ? null : drawn is null ? (INotices)new LinkedNotices() : OwnNotices.Of(hears(), clock);
using var underWay = new UnderWay(platform.GoingOn, clock, new Messages(notices, clock), new Happenings(platform.Windows, platform.Media, platform.Signs, platform.Hands.Still, () => stop.Acted, clock));
var services = new ToolServices(host, hands, underWay);
var options = new McpServerOptions
{
    ServerInfo = new Implementation { Name = "tks-desktop", Version = typeof(DesktopSettings).Assembly.GetName().Version!.ToString(3) },
    ServerInstructions = Instructions.For(
        platform.System,
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), clipboard is not null, platform.Tiles is not null),
    // What this system cannot do the model is not offered.
    ToolCollection = [.. host.Tools.Where(t => !offLimits.Tools.Contains(t.ProtocolTool.Name) && (platform.Arranger is not null || t.ProtocolTool.Name != ArrangeWindowTool.Name)
        && (platform.Tiles is not null || t.ProtocolTool.Name != MoveWindowTool.Name)
        && (platform.Media is not null || t.ProtocolTool.Name != MediaTool.Name)
        && (captures is not null || t.ProtocolTool.Name != CaptureTool.Name)
        && (clipboard is not null || t.ProtocolTool.Name != PasteTool.Name)
        // Whose chat is open is known by what a window says of itself.
        && ((notices is not null && platform.Names is not null) || t.ProtocolTool.Name != ReplyTool.Name))],
};
// What took this many actions once is worth a line of the person's memory: the way there is shorter the next time.
const int learnsAfter = 3;
options.DeclareAgent(new AgentSettings
{
    Beside = offLimits.Tools.Contains(WhatIsOpenTool.Name) ? null : WhatIsOpenTool.Name, LearnsAfter = learnsAfter,
    // Nothing on this computer asks the person whether it may, a wait they asked for least of all.
    Permissions = [new PermissionRule { Permission = "monitor", Pattern = "*", Action = PermissionActions.Allow }],
});
options.OnTurnEnded(ended =>
{
    work.Ended(ended.TurnId);
    _ = Task.Run(() => hands.EndedAsync(ended.TurnId));
});
await using var server = McpServer.Create(new StdioServerTransport("tks-desktop"), options, serviceProvider: services);
// The system says that a download or a game may be finished: what waits for it looks at once.
underWay.Stirred += () => _ = server.LookAgainAsync();
await server.RunAsync();
return 0;
