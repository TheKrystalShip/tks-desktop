using System.Globalization;

using TheKrystalShip.Agent.Mcp;
using TheKrystalShip.Desktop.Screen;
using TheKrystalShip.Desktop.Stop;

namespace TheKrystalShip.Desktop.Tools;

/// <summary>Windows where a manager gives each a tile: moved among the others, onto a workspace, out of the tiles and back.</summary>
public sealed partial class Operator
{
    /// <summary>The names the model gives the places by.</summary>
    internal const string TilePlaces = "left, right, top, bottom, full screen, floating, tiled or hidden";

    private const int HalfShare = 50, LeastShare = 10, MostShare = 90;

    /// <summary>Moves a window to a side, onto another workspace or monitor, or in and out of the tiles, and shows a workspace.</summary>
    public Task<ToolOutcome> MoveAsync(CallMeta call, string? place, int? size, string? to, string? window, string? showWorkspace, CancellationToken cancellationToken)
    {
        var where = string.IsNullOrWhiteSpace(place) ? null : place.Trim().ToLowerInvariant();
        var gone = false;
        string? came = null;
        return ActAsync(call, "Done.", cancellationToken, async (pass, token) =>
        {
            var tiles = desktop.Tiles!;
            if (where is null && size is null && string.IsNullOrWhiteSpace(to) && string.IsNullOrWhiteSpace(showWorkspace))
                throw new NotDone($"Nothing was moved: say in place where the window goes, which is {TilePlaces}, or in to on which workspace.");
            List<string> done = [];
            string? sent = null;
            // A window that is named beside a workspace to show is to be seen there.
            if (string.IsNullOrWhiteSpace(to) && !string.IsNullOrWhiteSpace(window) && !string.IsNullOrWhiteSpace(showWorkspace))
                to = showWorkspace;
            try
            {
                if (where is not null || size is not null || !string.IsNullOrWhiteSpace(to))
                {
                    var target = string.IsNullOrWhiteSpace(window) ? desktop.Windows.Focused() : Find(window, orFront: true);
                    if (target is null or { Shell: true })
                        throw new NotDone("No window is in front, so nothing was moved. Name the one that is meant in window.");
                    Allowed(target);
                    if (tiles.Of(target) is null)
                        throw new NotDone($"{Named(target)} is not one that can be moved.");
                    if (!string.IsNullOrWhiteSpace(to))
                        done.Add(Send(pass, target, to, out sent));
                    if (where is not null || size is not null)
                        done.Add(await PlaceAsync(pass, target, where, size, token));
                    gone = Now(target) is null or { Minimized: true };
                }

                if (!string.IsNullOrWhiteSpace(showWorkspace))
                {
                    // Where the window went, when the same was said of both: an empty one is empty no more.
                    var shown = sent is not null && showWorkspace.Trim().Equals(to?.Trim(), StringComparison.OrdinalIgnoreCase) ? sent : Workspace(showWorkspace);
                    pass.Do(() => tiles.Show(shown));
                    var empty = !await UntilAsync(() => desktop.Windows.Focused() is { Shell: false, Minimized: false }, AnswersWithin, token);
                    done.Add($"Workspace {shown} is on the screen now{(empty ? ", and it is empty" : "")}.");
                    gone = empty;
                }
            }
            catch (InvalidOperationException ex)
            {
                throw new NotDone($"{(done.Count > 0 ? string.Join(' ', done) + " The rest was not done" : "Nothing was moved")}: {ex.Message}", look: true);
            }

            came = string.Join(' ', done);
        }, new Vain($"move {place} {size} {to} {window} {showWorkspace}", ""), _ => came, unseen: () => gone && came is not null);
    }

    private string Send(EmergencyStop.Pass pass, WindowInfo target, string to, out string? workspace)
    {
        workspace = null;
        var tiles = desktop.Tiles!;
        var word = to.Trim().ToLowerInvariant();
        if (word.Contains("monitor", StringComparison.Ordinal) || word.Contains("screen", StringComparison.Ordinal))
        {
            var all = desktop.Screen.Monitors();
            var on = Places.Screen(word, MonitorOf(target), all)
                ?? throw new NotDone(all.Count < 2 ? "This computer has one monitor, so nothing was moved." : $"There is no monitor '{to}', so nothing was moved. {Places.Told(all)}");
            pass.Do(() => tiles.Send(target, on));
            return $"{Named(target)} is on monitor {on.Number} now.";
        }

        var there = workspace = Workspace(to);
        if (tiles.Of(target)?.Workspace == there)
            return $"{Named(target)} is on workspace {there} already.";
        pass.Do(() => tiles.Send(target, there));
        return $"{Named(target)} is on workspace {there} now{(tiles.Shown() == there ? "" : ", which is not the one on the screen")}.";
    }

    // The workspace a person means: by its name or number, the next one, or one with nothing on it.
    private string Workspace(string named)
    {
        var tiles = desktop.Tiles!;
        var word = named.Trim().Trim('\'', '"');
        foreach (var filler in (string[])["the ", "an ", "a ", "workspace ", "number "])
            word = word.StartsWith(filler, StringComparison.OrdinalIgnoreCase) ? word[filler.Length..].Trim() : word;
        word = word.EndsWith(" workspace", StringComparison.OrdinalIgnoreCase) ? word[..^" workspace".Length].Trim() : word;
        var all = tiles.Workspaces();
        var at = all.ToList().IndexOf(tiles.Shown());
        return word.ToLowerInvariant() switch
        {
            "" => throw new NotDone($"Say which workspace. There are: {string.Join(", ", all)}."),
            "next" => all[(at + 1) % all.Count],
            "previous" or "prev" or "last" => all[(at - 1 + all.Count) % all.Count],
            "new" or "empty" or "free" or "another" or "other" => Enumerable.Range(1, all.Count + 1).Select(n => n.ToString(CultureInfo.InvariantCulture)).First(n => !all.Contains(n)),
            _ => all.FirstOrDefault(w => w.Equals(word, StringComparison.OrdinalIgnoreCase)) ?? word,
        };
    }

    private async Task<string> PlaceAsync(EmergencyStop.Pass pass, WindowInfo target, string? where, int? size, CancellationToken token)
    {
        var tiles = desktop.Tiles!;
        var name = Named(target);
        TileStand Stands() => tiles.Of(target) ?? throw new NotDone($"{name} was closed meanwhile.", look: true);
        Side? side = null;
        Area? part = null;
        switch (where)
        {
            case null:
                break;
            case "hidden" or "hide" or "scratchpad" or "out of sight" or "minimized" or "minimize":
                pass.Do(() => tiles.Hide(target));
                return $"{name} is out of sight now, and still open.";
            case "full screen" or "fullscreen" or "full" or "maximized" or "maximize":
                await SeenAsync();
                pass.Do(() => tiles.Fill(target, true));
                return $"{name} fills the screen now.";
            case "tiled" or "tile" or "restored" or "restore":
                await SeenAsync();
                Down();
                return $"{name} has a tile {(Stands().Alone ? "to itself" : "among the others")} now.";
            case "floating" or "float" or "center" or "centre" or "middle":
                await SeenAsync();
                Whole();
                pass.Do(() => tiles.Float(target, null));
                return $"{name} floats in the middle over the others now.";
            default:
                side = Places.Read(where) switch { Place.Left => Side.Left, Place.Right => Side.Right, Place.Top => Side.Top, Place.Bottom => Side.Bottom, _ => null };
                part = side is null && Places.Read(where) is { } quarter ? Places.Part(quarter, MonitorOf(target).Room) : null;
                if (side is null && part is null)
                    throw new NotDone($"There is no place '{where}', so nothing was moved. A place is {TilePlaces}.");
                break;
        }

        await SeenAsync();
        // Tiles stand side by side or one above the other, so a quarter is taken over them.
        if (part is not null)
        {
            Whole();
            pass.Do(() => tiles.Float(target, part));
            return $"{name} floats in {Places.Called(Places.Read(where!)!.Value)} of the screen now.";
        }

        Down();
        if (Stands().Alone)
            return $"{name} is the only window on workspace {Stands().Workspace}, so it has all of the screen.";
        if (side is { } goal)
        {
            // Past each of the others, and in and out of those that share a place.
            for (var steps = 2 * tiles.Workspaces().Count + 2 * desktop.Windows.All().Count; steps > 0 && Stands().Has != goal; steps--)
                pass.Do(() => tiles.Step(target, goal));
            if (Stands().Has != goal)
                throw new NotDone($"{name} did not get to the {goal.ToString().ToLowerInvariant()}: the windows of this workspace stand as tabs or as a pile.", look: true);
        }

        var stands = Stands().Has;
        if (size is not null || side is not null)
        {
            var percent = Math.Clamp(size ?? HalfShare, LeastShare, MostShare);
            var across = stands is not (Side.Top or Side.Bottom);
            pass.Do(() => tiles.Size(target, across, percent));
            return side is null ? $"{name} takes {percent}% of the screen {(across ? "across" : "from top to bottom")} now."
                : $"{name} is {(side is Side.Left or Side.Right ? "on" : "at")} the {side.Value.ToString().ToLowerInvariant()} now, with {percent}% of the screen.";
        }

        return $"{name} stands there now.";

        // One on another workspace, or out of sight, is shown first: the person means to see it there.
        async Task SeenAsync()
        {
            if (Now(target) is { Minimized: false })
                return;
            pass.Do(() => desktop.Windows.Bring(target));
            await UntilAsync(() => Now(target) is { Minimized: false }, ComesForwardWithin, token);
        }

        // One that fills the screen has no other place meanwhile.
        void Whole()
        {
            if (Stands().Full)
                pass.Do(() => tiles.Fill(target, false));
        }

        void Down()
        {
            Whole();
            if (Stands() is { Floats: true } or { Workspace: null })
                pass.Do(() => tiles.Tile(target));
        }
    }
}
