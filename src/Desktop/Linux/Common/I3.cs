using System.Buffers.Binary;
using System.Globalization;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Linux.Common;

/// <summary>The tiles of i3, asked over the socket it has for that (https://i3wm.org/docs/ipc.html). The person's shortcuts have no part in it, so it is all one how they set them.</summary>
/// <param name="socket">Where it listens.</param>
internal sealed class I3(string socket) : ITiles
{
    private const uint Command = 0, Tree = 4;
    // The workspace on which it keeps what is out of sight.
    private const string OutOfSight = "__i3_scratch";

    private static readonly TimeSpan AnswersWithin = TimeSpan.FromSeconds(2);

    public TileStand? Of(WindowInfo window) => StandOf(Read(), window.Id);

    public IReadOnlyList<string> Workspaces() => [.. All(Read()).Select(Called)];

    public string Shown() => ShownIn(Read());

    public void Show(string workspace) => Do("workspace " + Meant(workspace));

    public void Send(WindowInfo window, string workspace) => Do(window, "move container to workspace " + Meant(workspace));

    public void Send(WindowInfo window, MonitorInfo monitor)
    {
        var output = Read().Nodes.FirstOrDefault(o => o.Type == "output" && !o.Name!.StartsWith("__", StringComparison.Ordinal) && o.Rect.Area == monitor.Bounds)
            ?? throw new InvalidOperationException($"i3 has no monitor at {monitor.Bounds}.");
        Do(window, $"move container to output {Quoted(output.Name!)}");
    }

    public void Step(WindowInfo window, Side side) => Do(window, "move " + side switch { Side.Left => "left", Side.Right => "right", Side.Top => "up", _ => "down" });

    public void Size(WindowInfo window, bool across, int percent) => Do(window, $"resize set {(across ? "width" : "height")} {percent.ToString(CultureInfo.InvariantCulture)} ppt");

    public void Fill(WindowInfo window, bool on) => Do(window, on ? "fullscreen enable" : "fullscreen disable");

    public void Float(WindowInfo window, Area? on)
    {
        Do(window, "floating enable");
        Do(window, on is { } at ? FormattableString.Invariant($"resize set {at.Width} px {at.Height} px, move absolute position {at.X} px {at.Y} px") : "move position center");
    }

    public void Tile(WindowInfo window)
    {
        // Out of sight it floats, and has to come back first.
        if (StandOf(Read(), window.Id) is { Workspace: null })
            Do(window, "scratchpad show");
        Do(window, "floating disable");
    }

    public void Hide(WindowInfo window) => Do(window, "move scratchpad");

    // ---- how a window stands -------------------------------------------------------------------

    internal static TileStand? StandOf(I3Node root, nint window)
    {
        if (PathTo(root, window) is not { } path)
            return null;
        var it = path[^1];
        var workspace = path.FirstOrDefault(n => n.Type == "workspace");
        if (workspace is null || workspace.Name == OutOfSight)
            return new TileStand(null);
        var full = path.Any(n => n.FullscreenMode != 0 && n.Type != "workspace");
        if (path.Any(n => n.Type == "floating_con"))
            return new TileStand(Called(workspace), full, Floats: true);
        var alone = Windows(workspace).Count() == 1;
        // A split with one thing in it is that thing.
        var above = path.SkipWhile(n => n != workspace).Where(n => n.Nodes.Count > 1).ToList();
        Side? has = null;
        if (above is [var split])
        {
            var at = split.Nodes.ToList().FindIndex(n => path.Contains(n) || n == it);
            has = (split.Layout, at == 0, at == split.Nodes.Count - 1) switch
            {
                ("splith", true, _) => Side.Left,
                ("splith", _, true) => Side.Right,
                ("splitv", true, _) => Side.Top,
                ("splitv", _, true) => Side.Bottom,
                _ => null,
            };
        }

        return new TileStand(Called(workspace), full, Alone: alone, Has: has);
    }

    internal static string ShownIn(I3Node root)
    {
        // Each node names what of it had the focus last, first, so the way down along these is where the focus is.
        for (var at = root; ;)
        {
            if (at.Type == "workspace")
                return Called(at);
            at = at.Focus is [var first, ..] ? at.Nodes.Concat(at.FloatingNodes).FirstOrDefault(n => n.Id == first) : null;
            if (at is null)
                return "";
        }
    }

    private static List<I3Node>? PathTo(I3Node from, nint window)
    {
        if (from.Window == window)
            return [from];
        foreach (var inside in from.Nodes.Concat(from.FloatingNodes))
            if (PathTo(inside, window) is { } path)
                return [from, .. path];
        return null;
    }

    private static IEnumerable<I3Node> Windows(I3Node of) => of.Window is not null ? [of] : of.Nodes.SelectMany(Windows);

    private static IEnumerable<I3Node> All(I3Node of) =>
        of.Type == "workspace" ? of.Name!.StartsWith("__", StringComparison.Ordinal) ? [] : [of] : of.Nodes.SelectMany(All);

    // "3: mail" is 3 to its shortcut.
    private static string Called(I3Node workspace) => workspace.Num is >= 0 and var number ? number.ToString(CultureInfo.InvariantCulture) : workspace.Name ?? "";

    private static string Meant(string workspace) => int.TryParse(workspace, NumberStyles.None, CultureInfo.InvariantCulture, out var number) ? $"number {number}" : Quoted(workspace);

    private static string Quoted(string name) => $"\"{name.Replace("\\", "\\\\", StringComparison.Ordinal).Replace("\"", "\\\"", StringComparison.Ordinal)}\"";

    // ---- the socket ----------------------------------------------------------------------------

    private I3Node Read() => JsonSerializer.Deserialize(Ask(Tree, ""), I3Json.Default.I3Node) ?? throw new InvalidOperationException("i3 does not say how the windows stand.");

    // Each part after a comma is for the same window.
    private void Do(WindowInfo window, string what) => Do($"[id=\"{window.Id}\"] {what}");

    private void Do(string what)
    {
        var refused = (JsonSerializer.Deserialize(Ask(Command, what), I3Json.Default.IReadOnlyListI3Done) ?? []).FirstOrDefault(d => !d.Success);
        if (refused is not null)
            throw new InvalidOperationException($"i3 did not do that: {refused.Error ?? "it does not say why"}");
    }

    private byte[] Ask(uint kind, string what)
    {
        var magic = "i3-ipc"u8;
        const int header = 14;
        try
        {
            using var line = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified) { ReceiveTimeout = (int)AnswersWithin.TotalMilliseconds, SendTimeout = (int)AnswersWithin.TotalMilliseconds };
            line.Connect(new UnixDomainSocketEndPoint(socket));
            var asked = Encoding.UTF8.GetBytes(what);
            var message = new byte[header + asked.Length];
            magic.CopyTo(message);
            BinaryPrimitives.WriteInt32LittleEndian(message.AsSpan(6), asked.Length);
            BinaryPrimitives.WriteUInt32LittleEndian(message.AsSpan(10), kind);
            asked.CopyTo(message.AsSpan(header));
            line.Send(message);
            using var answers = new NetworkStream(line);
            var head = new byte[header];
            answers.ReadExactly(head);
            var answer = new byte[BinaryPrimitives.ReadInt32LittleEndian(head.AsSpan(6))];
            answers.ReadExactly(answer);
            return answer;
        }
        catch (Exception ex) when (ex is SocketException or IOException)
        {
            throw new InvalidOperationException($"i3 does not answer: {ex.Message}", ex);
        }
    }
}

/// <summary>A piece of i3's tree: a monitor, a workspace, a split, a window.</summary>
internal sealed record I3Node(long Id, string Type, string Layout, I3Rect Rect, string? Name = null, long? Window = null, int? Num = null)
{
    [JsonPropertyName("fullscreen_mode")]
    public int FullscreenMode { get; init; }

    public IReadOnlyList<I3Node> Nodes { get; init; } = [];

    [JsonPropertyName("floating_nodes")]
    public IReadOnlyList<I3Node> FloatingNodes { get; init; } = [];

    /// <summary>What is in it, by when each had the focus last, the latest first.</summary>
    public IReadOnlyList<long> Focus { get; init; } = [];
}

internal sealed record I3Rect(int X, int Y, int Width, int Height)
{
    [JsonIgnore]
    public Area Area => new(X, Y, Width, Height);
}

internal sealed record I3Done(bool Success, string? Error = null);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(I3Node))]
[JsonSerializable(typeof(IReadOnlyList<I3Done>))]
internal sealed partial class I3Json : JsonSerializerContext;
