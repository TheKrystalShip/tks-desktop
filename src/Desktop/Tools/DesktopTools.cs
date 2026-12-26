using System.ComponentModel;
using System.Text.Json;
using System.Text.Json.Serialization;

using Microsoft.Extensions.DependencyInjection;

using TheKrystalShip.Agent.Mcp;
using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Tools;

public sealed record LookAtMonitorArgs([property: Description("The monitor's number, 1 for the main one.")] int Monitor);

public sealed record SwitchArgs([property: Description("The window's title, a part of it, or its program's name.")] string Window);

public sealed record OpenAppArgs([property: Description("The program's name as the computer's menu shows it.")] string Name);

public sealed record OpenAddressArgs([property: Description("The web address.")] string Address);

public sealed record PointArgs(
    [property: Description("What to click, by its name in the on_screen list.")] string Target,
    [property: JsonPropertyName("box_2d"), Description("Only for what the list does not name: the box around it in the newest picture, [y1, x1, y2, x2], each from 0 to 1000.")] int[]? Box = null);

public sealed record DragArgs(
    [property: Description("Where the drag starts across the newest picture, 0 to 1000.")] int FromX,
    [property: Description("Where the drag starts down the newest picture, 0 to 1000.")] int FromY,
    [property: Description("Where it ends across the newest picture, 0 to 1000.")] int ToX,
    [property: Description("Where it ends down the newest picture, 0 to 1000.")] int ToY);

public sealed record ScrollArgs(
    [property: Description("Across the newest picture, 0 to 1000: the part to scroll.")] int X,
    [property: Description("Down the newest picture, 0 to 1000: the part to scroll.")] int Y,
    [property: Description("up or down.")] string Direction,
    [property: Description("How far: 3 is a few lines, 10 about a page.")] int Amount);

public sealed record TypeArgs(
    [property: Description("The text. A line break presses Enter.")] string Text,
    [property: Description("The field to type in, by its name in the on_screen list. Leave it out to type where the cursor is.")] string? Field = null,
    [property: Description("To add it as a new line: the words of the line it goes below, or \"the last line\" to add it at the end. Leave it out to type where the cursor is.")] string? Below = null);

public sealed record KeysArgs([property: Description("One key, or a chord joined by +: Enter, Escape, Ctrl+S, Alt+F4.")] string Keys);

public sealed record WaitArgs([property: Description("How many seconds, 1 to 15.")] int Seconds);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(NoArguments))]
[JsonSerializable(typeof(LookAtMonitorArgs))]
[JsonSerializable(typeof(SwitchArgs))]
[JsonSerializable(typeof(OpenAppArgs))]
[JsonSerializable(typeof(OpenAddressArgs))]
[JsonSerializable(typeof(PointArgs))]
[JsonSerializable(typeof(DragArgs))]
[JsonSerializable(typeof(ScrollArgs))]
[JsonSerializable(typeof(TypeArgs))]
[JsonSerializable(typeof(KeysArgs))]
[JsonSerializable(typeof(WaitArgs))]
internal sealed partial class DesktopJson : JsonSerializerContext;

internal static class ToolContextExtensions
{
    public static Operator Operator(this ToolContext context) => context.Services.GetRequiredService<Operator>();
}

[AgentTool("look", ToolClass.Read, Parallel = false, Order = 1, Title = "Look at the window in front")]
[Description("Shows you the window in front, or the whole monitor when no window is. Every action shows you the screen after it, so look only to begin.")]
internal sealed partial class LookTool : AgentTool<NoArguments>
{
    protected override async ValueTask<ToolOutcome> RunAsync(NoArguments args, ToolContext context) =>
        await context.Operator().LookAsync(context.Call, context.CancellationToken);
}

[AgentTool("look_at_monitor", ToolClass.Read, Parallel = false, Order = 2, Title = "Look at monitor {monitor}")]
[Description("Shows you a whole monitor, with its bars and every window on it. Small text is easier to read in the window in front.")]
internal sealed partial class LookAtMonitorTool : AgentTool<LookAtMonitorArgs>
{
    protected override async ValueTask<ToolOutcome> RunAsync(LookAtMonitorArgs args, ToolContext context) =>
        await context.Operator().LookAtMonitorAsync(context.Call, args.Monitor, context.CancellationToken);
}

[AgentTool("list_windows", ToolClass.Read, Parallel = false, Order = 3, Title = "List the open windows")]
[Description("Lists the open windows by title and program.")]
internal sealed partial class ListWindowsTool : AgentTool<NoArguments>
{
    protected override async ValueTask<ToolOutcome> RunAsync(NoArguments args, ToolContext context) =>
        await context.Operator().WindowsAsync(context.Call, context.CancellationToken);
}

[AgentTool("switch_window", ToolClass.Write, Parallel = false, Replay = false, Order = 4, Title = "Switch to {window}")]
[Description("Brings an open window to the front.")]
internal sealed partial class SwitchWindowTool : AgentTool<SwitchArgs>
{
    protected override async ValueTask<ToolOutcome> RunAsync(SwitchArgs args, ToolContext context) =>
        await context.Operator().SwitchAsync(context.Call, args.Window, context.CancellationToken);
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
        await context.Operator().ClickAsync(context.Call, args.Target, args.Box, MouseButton.Left, 1, "Clicked.", context.CancellationToken);
}

[AgentTool("open_item", ToolClass.Write, Parallel = false, Replay = false, Order = 8, Title = "Open {target}")]
[Description("Opens a file or a folder: by its name on the screen, or by its whole path.")]
internal sealed partial class OpenItemTool : AgentTool<PointArgs>
{
    protected override async ValueTask<ToolOutcome> RunAsync(PointArgs args, ToolContext context) =>
        await (Paths.Is(args.Target)
            ? context.Operator().OpenPathAsync(context.Call, args.Target, context.CancellationToken)
            : context.Operator().ClickAsync(context.Call, args.Target, args.Box, MouseButton.Left, 2, "Double-clicked.", context.CancellationToken));
}

[AgentTool("right_click", ToolClass.Write, Parallel = false, Replay = false, Order = 9, Title = "Right-click {target}")]
[Description("Clicks with the right button, which opens a menu.")]
internal sealed partial class RightClickTool : AgentTool<PointArgs>
{
    protected override async ValueTask<ToolOutcome> RunAsync(PointArgs args, ToolContext context) =>
        await context.Operator().ClickAsync(context.Call, args.Target, args.Box, MouseButton.Right, 1, "Right-clicked.", context.CancellationToken);
}

[AgentTool("drag", ToolClass.Write, Parallel = false, Replay = false, Order = 10, Title = "Drag")]
[Description("Presses at one point, moves to another and lets go: moves a thing, or selects text.")]
internal sealed partial class DragTool : AgentTool<DragArgs>
{
    protected override async ValueTask<ToolOutcome> RunAsync(DragArgs args, ToolContext context) =>
        await context.Operator().DragAsync(context.Call, args.FromX, args.FromY, args.ToX, args.ToY, context.CancellationToken);
}

[AgentTool("scroll", ToolClass.Write, Parallel = false, Replay = false, Order = 11, Title = "Scroll {direction}")]
[Description("Scrolls the part of the window at a point.")]
internal sealed partial class ScrollTool : AgentTool<ScrollArgs>
{
    protected override async ValueTask<ToolOutcome> RunAsync(ScrollArgs args, ToolContext context) =>
        await context.Operator().ScrollAsync(context.Call, args.X, args.Y, args.Direction, args.Amount, context.CancellationToken);
}

[AgentTool("type_text", ToolClass.Write, Parallel = false, Replay = false, TimeoutSeconds = 120, Order = 12, Title = "Type")]
[Description("Types text into a field, or where the cursor is. In a document just opened that is before its first word. Set below to add a line at its end or below another.")]
internal sealed partial class TypeTextTool : AgentTool<TypeArgs>
{
    protected override async ValueTask<ToolOutcome> RunAsync(TypeArgs args, ToolContext context) =>
        await context.Operator().TypeAsync(context.Call, args.Text, args.Field, args.Below, context.CancellationToken);
}

[AgentTool("press_keys", ToolClass.Write, Parallel = false, Replay = false, Order = 13, Title = "Press {keys}")]
[Description("Presses a key or a chord.")]
internal sealed partial class PressKeysTool : AgentTool<KeysArgs>
{
    protected override async ValueTask<ToolOutcome> RunAsync(KeysArgs args, ToolContext context) =>
        await context.Operator().PressAsync(context.Call, args.Keys, context.CancellationToken);
}

[AgentTool("wait", ToolClass.Read, Parallel = false, Repeatable = true, Order = 14, Title = "Wait {seconds} s")]
[Description("Waits for something slow to finish, then shows you the screen.")]
internal sealed partial class WaitTool : AgentTool<WaitArgs>
{
    protected override async ValueTask<ToolOutcome> RunAsync(WaitArgs args, ToolContext context) =>
        await context.Operator().WaitAsync(context.Call, args.Seconds, context.CancellationToken);
}
