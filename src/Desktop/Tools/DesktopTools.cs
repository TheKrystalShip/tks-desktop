using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.Extensions.DependencyInjection;

using TheKrystalShip.Agent.Mcp;
using TheKrystalShip.Desktop.Notices;
using TheKrystalShip.Desktop.Waiting;
using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Tools;

/// <summary>What several tools say of the same argument.</summary>
internal static class Words
{
    public const string Window = "The window to use: its title, a part of its title, or its program's name. The tool brings that window to the front. Leave window out to use the window in front.";
    public const string Box = "Only when on_screen does not list the thing: the box around the thing in the newest picture, [y1, x1, y2, x2], each from 0 to 1000.";
}

public sealed record LookAtMonitorArgs([property: Description("The monitor's number, 1 for the main one.")] int Monitor);

public sealed record LookArgs([property: Description(Words.Window)] string? Window = null);

public sealed record OpenAppArgs([property: Description("The program's name.")] string Name);

public sealed record OpenAddressArgs([property: Description("The web address.")] string Address);

public sealed record PointArgs(
    [property: Description("What to click: its name in the on_screen list.")] string Target,
    [property: JsonPropertyName("box_2d"), Description(Words.Box)] int[]? Box = null,
    [property: Description(Words.Window)] string? Window = null);

public sealed record OpenItemArgs(
    [property: Description("The file or folder: its name in the on_screen list, or its full path.")] string Target,
    [property: JsonPropertyName("box_2d"), Description(Words.Box)] int[]? Box = null,
    [property: Description(Words.Window)] string? Window = null);

public sealed record DragArgs(
    [property: Description("Where the drag starts across the newest picture, 0 to 1000.")] int FromX,
    [property: Description("Where the drag starts down the newest picture, 0 to 1000.")] int FromY,
    [property: Description("Where it ends across the newest picture, 0 to 1000.")] int ToX,
    [property: Description("Where it ends down the newest picture, 0 to 1000.")] int ToY);

public sealed record ScrollArgs(
    [property: Description("up or down.")] string Direction,
    [property: Description(Words.Window)] string? Window = null);

public sealed record TypeArgs(
    [property: Description("The text to type. A line break presses Enter.")] string Text,
    [property: Description("The field to type in: its name in the on_screen list. Leave field out to type at the cursor.")] string? Field = null,
    [property: Description("To add a new line: the words of the line it goes below, or \"the last line\" for the end. Leave below out to type at the cursor.")] string? Below = null,
    [property: Description(Words.Window)] string? Window = null);

public sealed record KeysArgs(
    [property: Description("One key, or several joined by +: Enter, Escape, Ctrl+S, Alt+Left.")] string Keys,
    [property: Description(Words.Window)] string? Window = null);

public sealed record ArrangeArgs(
    [property: Description("Where it goes: " + Places.Names + ".")] string? Place = null,
    [property: Description("The monitor it goes to: left, right, other, main or its number. Leave it out to stay on the one it is on.")] string? Monitor = null,
    [property: Description("The window: its title, a part of it, or its program's name. Leave it out for the one in front.")] string? Window = null);

public sealed record MoveArgs(
    [property: Description("Where the window goes on the screen: " + Operator.TilePlaces + ". Hidden takes it out of sight and leaves it open.")] string? Place = null,
    [property: Description("How much of the screen the window takes, in percent, such as 70. Leave it out for half.")] int? Size = null,
    [property: Description("Another workspace or monitor the window goes to: \"workspace 3\", \"empty workspace\" or \"other monitor\". Leave it out to keep the window where it is.")] string? To = null,
    [property: Description("The window: its title, a part of it, or its program's name. Leave it out for the one in front.")] string? Window = null,
    [property: Description("A workspace to show on the screen, such as \"2\". Leave it out to stay on this one.")] string? ShowWorkspace = null);

public sealed record CloseArgs(
    [property: Description("The window: its title, a part of it, or its program's name. Leave it out for the one in front.")] string? Window = null);

public sealed record WaitArgs([property: Description("How many seconds, 1 to 15.")] int Seconds);

public sealed record MediaArgs(
    [property: Description("play, pause, next or previous.")] string Action,
    [property: Description("The program it plays in. Only when several play and the person named one.")] string? Program = null);

public sealed record CaptureArgs(
    [property: Description("How much: this, window, monitor or part. this is what the person looks at: a website without the browser's tabs and address bar, or the window of any other program. window is a whole window with all its bars. monitor is everything on it, every window and the bars. part is one thing in it, such as a picture, a chart or a table.")] string Area,
    [property: Description("picture, video or gif. gif only when the person asks for one.")] string Kind,
    [property: JsonPropertyName("box_2d"), Description("Only for a part: the box around it in the newest picture, [y1, x1, y2, x2], each from 0 to 1000.")] int[]? Box = null,
    [property: Description("How long a video or gif is, 1 to 30. Leave it out for 5, and for a picture.")] int? Seconds = null,
    [property: Description(Words.Window)] string? Window = null);

public sealed record UnderWayArgs(
    [property: Description("One of: download, game, message, program_ends, window_opens, window_closes, wants_attention, playing_ends, call_begins, call_ends, person_back, new_file, drive_connected, headset_connected, battery_reaches, internet_back, printing_ends. message is for messages and every other notification. program_ends is for a program and for a command in a terminal. playing_ends is for music and videos. person_back is for the person themselves. new_file is for a file that comes into a folder. drive_connected is for a USB stick, a disk or a memory card. battery_reaches is for the battery and the charger.")] string? What = null,
    [property: Description("The name of the download, the game, the program, the window or what plays, as the person said it. For messages: the person who wrote, the program, or a word to look for. For new_file: the name of the folder as the person said it, such as Downloads. For battery_reaches: how full, such as 80%, or charger plugged in, or charger unplugged. Leave name out when the person named nothing.")] string? Name = null);

public sealed record PasteArgs(
    [property: Description("The number of the thing in <clipboard>, \"person\" for what the person copied themselves, or the full path of a file.")] string Item,
    [property: Description("The field to paste into: its name in the on_screen list. Leave field out to paste at the cursor.")] string? Field = null,
    [property: Description("To paste on a new line: the words of the line it goes below, or \"the last line\" for the end. Leave below out to paste at the cursor.")] string? Below = null,
    [property: Description(Words.Window)] string? Window = null);

public sealed record ReplyArgs(
    [property: Description("Who gets the answer: the name of the person who wrote, as the notification has it.")] string Person,
    [property: Description("The words to send, said to the person who reads them. When the person says \"tell him I'm late\", text is \"I'm late\".")] string Text);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(NoArguments))]
[JsonSerializable(typeof(LookAtMonitorArgs))]
[JsonSerializable(typeof(LookArgs))]
[JsonSerializable(typeof(OpenAppArgs))]
[JsonSerializable(typeof(OpenAddressArgs))]
[JsonSerializable(typeof(PointArgs))]
[JsonSerializable(typeof(OpenItemArgs))]
[JsonSerializable(typeof(DragArgs))]
[JsonSerializable(typeof(ScrollArgs))]
[JsonSerializable(typeof(TypeArgs))]
[JsonSerializable(typeof(KeysArgs))]
[JsonSerializable(typeof(ArrangeArgs))]
[JsonSerializable(typeof(MoveArgs))]
[JsonSerializable(typeof(CloseArgs))]
[JsonSerializable(typeof(WaitArgs))]
[JsonSerializable(typeof(MediaArgs))]
[JsonSerializable(typeof(CaptureArgs))]
[JsonSerializable(typeof(PasteArgs))]
[JsonSerializable(typeof(UnderWayArgs))]
[JsonSerializable(typeof(ReplyArgs))]
internal sealed partial class DesktopJson : JsonSerializerContext;

internal static class ToolContextExtensions
{
    public static Operator Operator(this ToolContext context) => context.Services.GetRequiredService<Operator>();
}

[AgentTool("look", ToolClass.Read, Parallel = false, Order = 1, Title = "Look at the screen")]
[Description("Shows you the window in front, or another open window that you name. Call look to begin a task: after that, every action shows you the screen by itself.")]
internal sealed partial class LookTool : AgentTool<LookArgs>
{
    protected override async ValueTask<ToolOutcome> RunAsync(LookArgs args, ToolContext context) =>
        await (string.IsNullOrWhiteSpace(args.Window)
            ? context.Operator().LookAsync(context.Call, context.CancellationToken)
            : context.Operator().SwitchAsync(context.Call, args.Window, context.CancellationToken));
}

[AgentTool("look_at_monitor", ToolClass.Read, Parallel = false, Order = 2, Title = "Look at monitor {monitor}")]
[Description("Shows you a whole monitor and every window on it. Small text is easier to read with look.")]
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
[Description("Opens a program by its name. You need not look for the program on the screen.")]
internal sealed partial class OpenAppTool : AgentTool<OpenAppArgs>
{
    protected override async ValueTask<ToolOutcome> RunAsync(OpenAppArgs args, ToolContext context) =>
        await (Messages.AreSettings(args.Name) && ((UnderWay)context.Services.GetService(typeof(UnderWay))!).Messages is { There: true } messages
            ? context.Operator().ShowSettingsAsync(context.Call, messages, context.CancellationToken)
            : Paths.Is(args.Name)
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
[Description("Clicks a button, a link or a field. Clicking a file only selects the file. To open a file, call open_item.")]
internal sealed partial class ClickTool : AgentTool<PointArgs>
{
    protected override async ValueTask<ToolOutcome> RunAsync(PointArgs args, ToolContext context) =>
        await context.Operator().ClickAsync(context.Call, args.Target, args.Box, MouseButton.Left, 1, "Clicked.", args.Window, context.CancellationToken);
}

[AgentTool("open_item", ToolClass.Write, Parallel = false, Replay = false, Order = 8, Title = "Open {target}")]
[Description("Opens a file or a folder, by its name on the screen or by its full path.")]
internal sealed partial class OpenItemTool : AgentTool<OpenItemArgs>
{
    protected override async ValueTask<ToolOutcome> RunAsync(OpenItemArgs args, ToolContext context) =>
        await (Paths.Is(args.Target)
            ? context.Operator().OpenPathAsync(context.Call, args.Target, context.CancellationToken)
            : context.Operator().ClickAsync(context.Call, args.Target, args.Box, MouseButton.Left, 2, "Double-clicked.", args.Window, context.CancellationToken));
}

[AgentTool("right_click", ToolClass.Write, Parallel = false, Replay = false, Order = 9, Title = "Right-click {target}")]
[Description("Clicks with the right button to open a menu.")]
internal sealed partial class RightClickTool : AgentTool<PointArgs>
{
    protected override async ValueTask<ToolOutcome> RunAsync(PointArgs args, ToolContext context) =>
        await context.Operator().ClickAsync(context.Call, args.Target, args.Box, MouseButton.Right, 1, "Right-clicked.", args.Window, context.CancellationToken);
}

[AgentTool("drag", ToolClass.Write, Parallel = false, Replay = false, Order = 10, Title = "Drag")]
[Description("Drags from one point to another: moves a file onto a folder, or selects the text in between. To scroll, use scroll.")]
internal sealed partial class DragTool : AgentTool<DragArgs>
{
    protected override async ValueTask<ToolOutcome> RunAsync(DragArgs args, ToolContext context) =>
        await context.Operator().DragAsync(context.Call, args.FromX, args.FromY, args.ToX, args.ToY, context.CancellationToken);
}

[AgentTool("scroll", ToolClass.Write, Parallel = false, Replay = false, Order = 11, Title = "Scroll {direction}")]
[Description("Scrolls one page up or down and shows you what is there.")]
internal sealed partial class ScrollTool : AgentTool<ScrollArgs>
{
    protected override async ValueTask<ToolOutcome> RunAsync(ScrollArgs args, ToolContext context) =>
        await context.Operator().ScrollAsync(context.Call, args.Direction, args.Window, context.CancellationToken);
}

[AgentTool("type_text", ToolClass.Write, Parallel = false, Replay = false, TimeoutSeconds = 120, Order = 12, Title = "Type")]
[Description("Types text into a field or at the cursor. In a document just opened the cursor is at the very start: to add a line at the end or under another line, set below.")]
internal sealed partial class TypeTextTool : AgentTool<TypeArgs>
{
    protected override async ValueTask<ToolOutcome> RunAsync(TypeArgs args, ToolContext context) =>
        await context.Operator().TypeAsync(context.Call, args.Text, args.Field, args.Below, args.Window, context.CancellationToken);
}

[AgentTool("press_keys", ToolClass.Write, Parallel = false, Replay = false, Order = 13, Title = "Press {keys}")]
[Description("Presses a key or a keyboard shortcut.")]
internal sealed partial class PressKeysTool : AgentTool<KeysArgs>
{
    protected override async ValueTask<ToolOutcome> RunAsync(KeysArgs args, ToolContext context) =>
        await context.Operator().PressAsync(context.Call, args.Keys, args.Window, context.CancellationToken);
}

[AgentTool(Name, ToolClass.Write, Parallel = false, Replay = false, Order = 14, Title = "Arrange a window")]
[Description("Minimizes, maximizes or restores a window, puts it in a half or a quarter of the screen, or moves it to another monitor. The window stays open.")]
internal sealed partial class ArrangeWindowTool : AgentTool<ArrangeArgs>
{
    public const string Name = "arrange_window";

    protected override async ValueTask<ToolOutcome> RunAsync(ArrangeArgs args, ToolContext context) =>
        await context.Operator().ArrangeAsync(context.Call, args.Place, args.Monitor, args.Window, context.CancellationToken);
}

[AgentTool(Name, ToolClass.Write, Parallel = false, Replay = false, Order = 14, Title = "Move a window")]
[Description("Moves a window to a side of the screen, changes how much of the screen it takes, fills the screen with it, hides it, or sends it to another workspace. Shows another workspace too. The window stays open.")]
internal sealed partial class MoveWindowTool : AgentTool<MoveArgs>
{
    public const string Name = "move_window";

    protected override async ValueTask<ToolOutcome> RunAsync(MoveArgs args, ToolContext context) =>
        await context.Operator().MoveAsync(context.Call, args.Place, args.Size, args.To, args.Window, args.ShowWorkspace, context.CancellationToken);
}

[AgentTool("close_window", ToolClass.Write, Parallel = false, Replay = false, Order = 15, Title = "Close a window")]
[Description("Closes a window. Close a window only when the person asked you to close it.")]
internal sealed partial class CloseWindowTool : AgentTool<CloseArgs>
{
    protected override async ValueTask<ToolOutcome> RunAsync(CloseArgs args, ToolContext context) =>
        await context.Operator().CloseAsync(context.Call, args.Window, context.CancellationToken);
}

[AgentTool("wait", ToolClass.Read, Parallel = false, Repeatable = true, Order = 16, Title = "Wait {seconds} s")]
[Description("Waits for something slow, then shows you the screen.")]
internal sealed partial class WaitTool : AgentTool<WaitArgs>
{
    protected override async ValueTask<ToolOutcome> RunAsync(WaitArgs args, ToolContext context) =>
        await context.Operator().WaitAsync(context.Call, args.Seconds, context.CancellationToken);
}

[AgentTool(Name, ToolClass.Write, Parallel = false, Replay = false, Order = 17, Title = "Media: {action}")]
[Description("Plays, pauses or skips the music or video that is open on the computer, whatever window it is in. It needs no look at the screen. What is not open yet has to be opened and started in its program first.")]
internal sealed partial class MediaTool : AgentTool<MediaArgs>
{
    public const string Name = "media";

    protected override async ValueTask<ToolOutcome> RunAsync(MediaArgs args, ToolContext context) =>
        await context.Operator().MediaAsync(context.Call, args.Action, args.Program, context.CancellationToken);
}

// The longest recording, with the outline before it and the file's end after it.
[AgentTool(Name, ToolClass.Write, Parallel = false, Replay = false, TimeoutSeconds = 120, Order = 18, Title = "Capture a {kind}")]
[Description("Saves a picture or a short video of the screen as a file for the person. The file goes into your clipboard too, ready to paste. To see the screen yourself, call look.")]
internal sealed partial class CaptureTool : AgentTool<CaptureArgs>
{
    public const string Name = "capture";

    protected override async ValueTask<ToolOutcome> RunAsync(CaptureArgs args, ToolContext context) =>
        await context.Operator().CaptureAsync(context.Call, args.Area, args.Kind, args.Box, args.Seconds, args.Window, context.CancellationToken);
}

[AgentTool(Name, ToolClass.Write, Parallel = false, Replay = false, Order = 19, Title = "Paste")]
[Description("Puts a thing from your clipboard into a field, a document, a chat or a folder. To send a thing in a chat: paste the thing first, then type the words that go with it, then press Enter to send both.")]
internal sealed partial class PasteTool : AgentTool<PasteArgs>
{
    public const string Name = "paste";

    protected override async ValueTask<ToolOutcome> RunAsync(PasteArgs args, ToolContext context) =>
        await context.Operator().PasteAsync(context.Call, args.Item, args.Field, args.Below, args.Window, context.CancellationToken);
}

/// <summary>It uses no hands and shows no picture, so it neither passes the emergency stop nor changes what the operator knows of the turn.</summary>
[AgentTool(Name, ToolClass.Read, Order = 20, Title = "See what is under way")]
[Description("Tells what goes on at the computer without a look at the screen: the messages and other notifications that came in the last day, and how far a download of the browser or a game of Steam is. When the person asks who wrote to them or what they missed, call this with what set to message. To tell the person when something happens, call monitor with watch set to a call of this and without until, such as under_way(what='window_closes', name='its title'), under_way(what='program_ends', name='its name') or under_way(what='message', name='who writes').")]
internal sealed partial class UnderWayTool : AgentTool<UnderWayArgs>
{
    public const string Name = "under_way";

    protected override ValueTask<ToolOutcome> RunAsync(UnderWayArgs args, ToolContext context) =>
        ValueTask.FromResult(((UnderWay)context.Services.GetService(typeof(UnderWay))!).Look(string.IsNullOrWhiteSpace(args.Name) ? null : args.Name, args.What));
}

// The way to the chat, the typing and the look whether it was sent.
[AgentTool(Name, ToolClass.Write, Parallel = false, Replay = false, TimeoutSeconds = 120, Order = 21, Title = "Reply to {person}")]
[Description("Answers somebody who wrote to the person: opens the chat their notification came from, types the words and sends them. When the person says \"tell Jake I'm on my way\", call this. It needs no look at the screen, and it sends nothing unless the right chat is open.")]
internal sealed partial class ReplyTool : AgentTool<ReplyArgs>
{
    public const string Name = "reply";

    protected override async ValueTask<ToolOutcome> RunAsync(ReplyArgs args, ToolContext context) =>
        await context.Operator().ReplyAsync(context.Call, ((UnderWay)context.Services.GetService(typeof(UnderWay))!).Messages!, args.Person, args.Text, context.CancellationToken);
}
