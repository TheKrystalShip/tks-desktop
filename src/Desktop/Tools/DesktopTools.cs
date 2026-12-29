using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.Extensions.DependencyInjection;

using TheKrystalShip.Agent.Mcp;
using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Tools;

public sealed record LookAtMonitorArgs([property: Description("The monitor's number, 1 for the main one.")] int Monitor);

public sealed record LookArgs([property: Description("The window to look at, by its title, a part of it or its program's name: it is brought to the front. Leave it out for the one in front.")] string? Window = null);

public sealed record OpenAppArgs([property: Description("The program's name as the computer's menu shows it.")] string Name);

public sealed record OpenAddressArgs([property: Description("The web address.")] string Address);

public sealed record PointArgs(
    [property: Description("What to click, by its name in the on_screen list.")] string Target,
    [property: JsonPropertyName("box_2d"), Description("Only for what the list does not name: the box around it in the newest picture, [y1, x1, y2, x2], each from 0 to 1000.")] int[]? Box = null,
    [property: Description("The window to do it in, by its title, a part of it or its program's name: it is brought to the front first. Leave it out for the one in front.")] string? Window = null);

public sealed record DragArgs(
    [property: Description("Where the drag starts across the newest picture, 0 to 1000.")] int FromX,
    [property: Description("Where the drag starts down the newest picture, 0 to 1000.")] int FromY,
    [property: Description("Where it ends across the newest picture, 0 to 1000.")] int ToX,
    [property: Description("Where it ends down the newest picture, 0 to 1000.")] int ToY);

public sealed record ScrollArgs(
    [property: Description("up or down.")] string Direction,
    [property: Description("The window to do it in, by its title, a part of it or its program's name: it is brought to the front first. Leave it out for the one in front.")] string? Window = null);

public sealed record TypeArgs(
    [property: Description("The text. A line break presses Enter.")] string Text,
    [property: Description("The field to type in, by its name in the on_screen list. Leave it out to type where the cursor is.")] string? Field = null,
    [property: Description("To add it as a new line: the words of the line it goes below, or \"the last line\" to add it at the end. Leave it out to type where the cursor is.")] string? Below = null,
    [property: Description("The window to do it in, by its title, a part of it or its program's name: it is brought to the front first. Leave it out for the one in front.")] string? Window = null);

public sealed record KeysArgs(
    [property: Description("One key, or a chord joined by +: Enter, Escape, Ctrl+S, Alt+Left.")] string Keys,
    [property: Description("The window to do it in, by its title, a part of it or its program's name: it is brought to the front first. Leave it out for the one in front.")] string? Window = null);

public sealed record ArrangeArgs(
    [property: Description("Where it goes: " + Places.Names + ".")] string? Place = null,
    [property: Description("The monitor it goes to: left, right, other, main or its number. Leave it out to stay on the one it is on.")] string? Monitor = null,
    [property: Description("The window, by its title, a part of it or its program's name. Leave it out for the one in front.")] string? Window = null);

public sealed record CloseArgs(
    [property: Description("The window, by its title, a part of it or its program's name. Leave it out for the one in front.")] string? Window = null);

public sealed record WaitArgs([property: Description("How many seconds, 1 to 15.")] int Seconds);

public sealed record MediaArgs(
    [property: Description("play, pause, next or previous.")] string Action,
    [property: Description("The program it plays in, only when several play and the person named one.")] string? Program = null);

public sealed record CaptureArgs(
    [property: Description("How much: this, window, monitor or part. this is what the person looks at: a website without the browser's tabs and address bar, or the window of any other program. window is a whole window with all its bars. monitor is everything on it, every window and the bars. part is one thing in it, such as a picture, a chart or a table.")] string Area,
    [property: Description("picture, video or gif. gif only when the person asks for one.")] string Kind,
    [property: JsonPropertyName("box_2d"), Description("Only for a part: the box around it in the newest picture, [y1, x1, y2, x2], each from 0 to 1000.")] int[]? Box = null,
    [property: Description("How long a video or gif is, 1 to 30. Leave it out for 5, and for a picture.")] int? Seconds = null,
    [property: Description("The window it is in, by its title, a part of it or its program's name: it is brought to the front first. Leave it out for the one in front.")] string? Window = null);

public sealed record PasteArgs(
    [property: Description("The entry's number in <clipboard>, person for what the person copied themselves, or the whole path of a file.")] string Item,
    [property: Description("The field to put it in, by its name in the on_screen list: it is clicked first. Leave it out to paste where the cursor is.")] string? Field = null,
    [property: Description("To put it on a new line: the words of the line it goes below, or \"the last line\" to put it at the end. Leave it out to paste where the cursor is.")] string? Below = null,
    [property: Description("The window to do it in, by its title, a part of it or its program's name: it is brought to the front first. Leave it out for the one in front.")] string? Window = null);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(NoArguments))]
[JsonSerializable(typeof(LookAtMonitorArgs))]
[JsonSerializable(typeof(LookArgs))]
[JsonSerializable(typeof(OpenAppArgs))]
[JsonSerializable(typeof(OpenAddressArgs))]
[JsonSerializable(typeof(PointArgs))]
[JsonSerializable(typeof(DragArgs))]
[JsonSerializable(typeof(ScrollArgs))]
[JsonSerializable(typeof(TypeArgs))]
[JsonSerializable(typeof(KeysArgs))]
[JsonSerializable(typeof(ArrangeArgs))]
[JsonSerializable(typeof(CloseArgs))]
[JsonSerializable(typeof(WaitArgs))]
[JsonSerializable(typeof(MediaArgs))]
[JsonSerializable(typeof(CaptureArgs))]
[JsonSerializable(typeof(PasteArgs))]
internal sealed partial class DesktopJson : JsonSerializerContext;

internal static class ToolContextExtensions
{
    public static Operator Operator(this ToolContext context) => context.Services.GetRequiredService<Operator>();
}

[AgentTool("look", ToolClass.Read, Parallel = false, Order = 1, Title = "Look at the screen")]
[Description("Shows you the window in front, or an open one you name, which is brought to the front. Every action shows you the screen after it, so look only to begin.")]
internal sealed partial class LookTool : AgentTool<LookArgs>
{
    protected override async ValueTask<ToolOutcome> RunAsync(LookArgs args, ToolContext context) =>
        await (string.IsNullOrWhiteSpace(args.Window)
            ? context.Operator().LookAsync(context.Call, context.CancellationToken)
            : context.Operator().SwitchAsync(context.Call, args.Window, context.CancellationToken));
}

[AgentTool("look_at_monitor", ToolClass.Read, Parallel = false, Order = 2, Title = "Look at monitor {monitor}")]
[Description("Shows you a whole monitor, with its bars and every window on it. Small text is easier to read in the window in front.")]
internal sealed partial class LookAtMonitorTool : AgentTool<LookAtMonitorArgs>
{
    protected override async ValueTask<ToolOutcome> RunAsync(LookAtMonitorArgs args, ToolContext context) =>
        await context.Operator().LookAtMonitorAsync(context.Call, args.Monitor, context.CancellationToken);
}

/// <summary>The harness calls it as a person's message starts a turn, and puts its text beside the message. The model never sees it.</summary>
[AgentTool(Name, ToolClass.Read, Hidden = true, Order = 3)]
[Description("Says what is open on the computer.")]
internal sealed partial class WhatIsOpenTool : AgentTool<NoArguments>
{
    public const string Name = "what_is_open";

    protected override ValueTask<ToolOutcome> RunAsync(NoArguments args, ToolContext context) =>
        ValueTask.FromResult(ToolOutcome.Text(context.Operator().Beside()));
}

[AgentTool("open_app", ToolClass.Write, Parallel = false, Replay = false, Order = 5, Title = "Open {name}")]
[Description("Starts a program.")]
internal sealed partial class OpenAppTool : AgentTool<OpenAppArgs>
{
    protected override async ValueTask<ToolOutcome> RunAsync(OpenAppArgs args, ToolContext context) =>
        await (Paths.Is(args.Name)
            ? context.Operator().OpenPathAsync(context.Call, args.Name, context.CancellationToken)
            : context.Operator().OpenAsync(context.Call, args.Name, context.CancellationToken));
}

[AgentTool("open_address", ToolClass.Write, Parallel = false, Replay = false, Order = 6, Title = "Open {address}")]
[Description("Opens a web address in the person's browser.")]
internal sealed partial class OpenAddressTool : AgentTool<OpenAddressArgs>
{
    protected override async ValueTask<ToolOutcome> RunAsync(OpenAddressArgs args, ToolContext context) =>
        await context.Operator().OpenAddressAsync(context.Call, args.Address, context.CancellationToken);
}

[AgentTool("click", ToolClass.Write, Parallel = false, Replay = false, Order = 7, Title = "Click {target}")]
[Description("Clicks once: presses a button, follows a link, selects a file or puts the cursor in a field.")]
internal sealed partial class ClickTool : AgentTool<PointArgs>
{
    protected override async ValueTask<ToolOutcome> RunAsync(PointArgs args, ToolContext context) =>
        await context.Operator().ClickAsync(context.Call, args.Target, args.Box, MouseButton.Left, 1, "Clicked.", args.Window, context.CancellationToken);
}

[AgentTool("open_item", ToolClass.Write, Parallel = false, Replay = false, Order = 8, Title = "Open {target}")]
[Description("Opens a file or a folder: by its name on the screen, or by its whole path.")]
internal sealed partial class OpenItemTool : AgentTool<PointArgs>
{
    protected override async ValueTask<ToolOutcome> RunAsync(PointArgs args, ToolContext context) =>
        await (Paths.Is(args.Target)
            ? context.Operator().OpenPathAsync(context.Call, args.Target, context.CancellationToken)
            : context.Operator().ClickAsync(context.Call, args.Target, args.Box, MouseButton.Left, 2, "Double-clicked.", args.Window, context.CancellationToken));
}

[AgentTool("right_click", ToolClass.Write, Parallel = false, Replay = false, Order = 9, Title = "Right-click {target}")]
[Description("Clicks with the right button, which opens a menu.")]
internal sealed partial class RightClickTool : AgentTool<PointArgs>
{
    protected override async ValueTask<ToolOutcome> RunAsync(PointArgs args, ToolContext context) =>
        await context.Operator().ClickAsync(context.Call, args.Target, args.Box, MouseButton.Right, 1, "Right-clicked.", args.Window, context.CancellationToken);
}

[AgentTool("drag", ToolClass.Write, Parallel = false, Replay = false, Order = 10, Title = "Drag")]
[Description("Takes hold of a thing and moves it to another place, such as a file onto a folder. It does not scroll: scroll does that.")]
internal sealed partial class DragTool : AgentTool<DragArgs>
{
    protected override async ValueTask<ToolOutcome> RunAsync(DragArgs args, ToolContext context) =>
        await context.Operator().DragAsync(context.Call, args.FromX, args.FromY, args.ToX, args.ToY, context.CancellationToken);
}

[AgentTool("scroll", ToolClass.Write, Parallel = false, Replay = false, Order = 11, Title = "Scroll {direction}")]
[Description("Scrolls a window one page up or down, and shows you what comes next.")]
internal sealed partial class ScrollTool : AgentTool<ScrollArgs>
{
    protected override async ValueTask<ToolOutcome> RunAsync(ScrollArgs args, ToolContext context) =>
        await context.Operator().ScrollAsync(context.Call, args.Direction, args.Window, context.CancellationToken);
}

[AgentTool("type_text", ToolClass.Write, Parallel = false, Replay = false, TimeoutSeconds = 120, Order = 12, Title = "Type")]
[Description("Types text into a field, or where the cursor is. In a document just opened that is before its first word. Set below to add a line at its end or below another.")]
internal sealed partial class TypeTextTool : AgentTool<TypeArgs>
{
    protected override async ValueTask<ToolOutcome> RunAsync(TypeArgs args, ToolContext context) =>
        await context.Operator().TypeAsync(context.Call, args.Text, args.Field, args.Below, args.Window, context.CancellationToken);
}

[AgentTool("press_keys", ToolClass.Write, Parallel = false, Replay = false, Order = 13, Title = "Press {keys}")]
[Description("Presses a key or a chord.")]
internal sealed partial class PressKeysTool : AgentTool<KeysArgs>
{
    protected override async ValueTask<ToolOutcome> RunAsync(KeysArgs args, ToolContext context) =>
        await context.Operator().PressAsync(context.Call, args.Keys, args.Window, context.CancellationToken);
}

[AgentTool(Name, ToolClass.Write, Parallel = false, Replay = false, Order = 14, Title = "Arrange a window")]
[Description("Minimizes, maximizes or restores a window, puts it in a half or a quarter of the screen, or moves it to another monitor. It stays open.")]
internal sealed partial class ArrangeWindowTool : AgentTool<ArrangeArgs>
{
    public const string Name = "arrange_window";

    protected override async ValueTask<ToolOutcome> RunAsync(ArrangeArgs args, ToolContext context) =>
        await context.Operator().ArrangeAsync(context.Call, args.Place, args.Monitor, args.Window, context.CancellationToken);
}

[AgentTool("close_window", ToolClass.Write, Parallel = false, Replay = false, Order = 15, Title = "Close a window")]
[Description("Closes a window, only when the person asked to close it.")]
internal sealed partial class CloseWindowTool : AgentTool<CloseArgs>
{
    protected override async ValueTask<ToolOutcome> RunAsync(CloseArgs args, ToolContext context) =>
        await context.Operator().CloseAsync(context.Call, args.Window, context.CancellationToken);
}

[AgentTool("wait", ToolClass.Read, Parallel = false, Repeatable = true, Order = 16, Title = "Wait {seconds} s")]
[Description("Waits for something slow to finish, then shows you the screen.")]
internal sealed partial class WaitTool : AgentTool<WaitArgs>
{
    protected override async ValueTask<ToolOutcome> RunAsync(WaitArgs args, ToolContext context) =>
        await context.Operator().WaitAsync(context.Call, args.Seconds, context.CancellationToken);
}

[AgentTool(Name, ToolClass.Write, Parallel = false, Replay = false, Order = 17, Title = "Media: {action}")]
[Description("Pauses, goes on with or skips the music or video that plays on the computer, in whatever window it is. It needs no look at the screen. What is not open yet is started in its own window.")]
internal sealed partial class MediaTool : AgentTool<MediaArgs>
{
    public const string Name = "media";

    protected override async ValueTask<ToolOutcome> RunAsync(MediaArgs args, ToolContext context) =>
        await context.Operator().MediaAsync(context.Call, args.Action, args.Program, context.CancellationToken);
}

// The longest recording, with the outline before it and the file's end after it.
[AgentTool(Name, ToolClass.Write, Parallel = false, Replay = false, TimeoutSeconds = 120, Order = 18, Title = "Capture a {kind}")]
[Description("Saves a picture or a short video of what is on the screen as a file for the person. The file goes into your clipboard too, for paste to put it in a chat, a document or a folder. To see the screen yourself, use look.")]
internal sealed partial class CaptureTool : AgentTool<CaptureArgs>
{
    public const string Name = "capture";

    protected override async ValueTask<ToolOutcome> RunAsync(CaptureArgs args, ToolContext context) =>
        await context.Operator().CaptureAsync(context.Call, args.Area, args.Kind, args.Box, args.Seconds, args.Window, context.CancellationToken);
}

[AgentTool(Name, ToolClass.Write, Parallel = false, Replay = false, Order = 19, Title = "Paste")]
[Description("Puts one entry of your clipboard into a field, a document, a chat or a folder: a text, a picture, a video or a file. <clipboard> lists the entries by number. In a chat paste first, then type the words that go with it, if any, and press Enter to send them together.")]
internal sealed partial class PasteTool : AgentTool<PasteArgs>
{
    public const string Name = "paste";

    protected override async ValueTask<ToolOutcome> RunAsync(PasteArgs args, ToolContext context) =>
        await context.Operator().PasteAsync(context.Call, args.Item, args.Field, args.Below, args.Window, context.CancellationToken);
}
