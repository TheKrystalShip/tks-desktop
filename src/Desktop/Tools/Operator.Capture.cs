using System.Globalization;

using TheKrystalShip.Agent.Mcp;
using TheKrystalShip.Desktop.Captures;
using TheKrystalShip.Desktop.Clipboards;
using TheKrystalShip.Desktop.Screen;
using TheKrystalShip.Desktop.Stop;

namespace TheKrystalShip.Desktop.Tools;

/// <summary>What a capture needs beside the desktop.</summary>
/// <param name="Outline">What the person sees of it on the screen.</param>
/// <param name="Talk">Finds whoever shows the rest: the app, or the agent's own bubble.</param>
/// <param name="Pictures">The person's folder for pictures.</param>
/// <param name="Videos">And the one for videos.</param>
public sealed record CaptureParts(IOutline Outline, Func<CancellationToken, Task<ICaptureTalk>> Talk, string Pictures, string Videos);

public sealed partial class Operator
{
    /// <summary>The longest recording, and how long one is when nobody says, in seconds.</summary>
    public const int LongestClip = 30, UsualClip = 5;

    private const int VideoPerSecond = 30, GifPerSecond = 12;

    // A video plays everywhere at this size and a chat takes it whole. A GIF is many times as heavy.
    private static readonly (int Longest, int Shortest) VideoSize = (1920, 1200), GifSize = (640, 480);

    // How often it is looked at whether the window that is recorded is still where it was.
    private static readonly TimeSpan Follows = TimeSpan.FromMilliseconds(200);

    // What was captured last in this turn, and whether a box that went through things was refused.
    private string? _captured;
    private bool _cut;

    private enum Much
    {
        This,
        Window,
        Monitor,
        Part,
    }

    // What is captured: where it stands, the window it is in, and what it is called to the model and in the file's name.
    private sealed record Captured(Area Area, WindowInfo? Window, string What, string Name);

    /// <summary>
    /// Saves what the screen shows as a picture or a film, for the person. The model says how much and gives a box for a part alone: where a page or a window ends is
    /// known here better than it can be read off a picture.
    /// </summary>
    public Task<ToolOutcome> CaptureAsync(CallMeta call, string area, string kind, int[]? box, int? seconds, string? window, CancellationToken cancellationToken) =>
        RunAsync(call, cancellationToken, async (pass, token) =>
        {
            if (captures is null)
                throw new NotDone("This computer has no way to capture the screen.");
            var much = area.Trim().ToLowerInvariant() switch
            {
                "this" or "page" => Much.This,
                "window" => Much.Window,
                "monitor" or "screen" => Much.Monitor,
                "part" => Much.Part,
                _ => throw new NotDone($"The area is this, window, monitor or part, not '{area}'. Nothing was saved."),
            };
            var ending = kind.Trim().ToLowerInvariant() switch
            {
                "picture" or "screenshot" or "image" => "png",
                "video" => "mp4",
                "gif" => "gif",
                _ => throw new NotDone($"The kind is picture, video or gif, not '{kind}'. Nothing was saved."),
            };
            if (much != Much.Part)
                box = null;
            var exactly = $"{much} {ending} {seconds} {string.Join(' ', box ?? [])} {window}";
            if (_captured == exactly)
                throw new NotDone("Exactly this was captured a moment ago and is saved. It was not done again.");

            _brought = false;
            var brought = string.IsNullOrWhiteSpace(window) ? null : await ToFrontAsync(pass, window, token);
            var it = await CapturedAsync(much, box, brought, token);
            pass.Check();
            await Console.Error.WriteLineAsync($"Captures {ending} {seconds} at {it.Area.X} {it.Area.Y} {it.Area.Width} {it.Area.Height} in {it.Window?.Program ?? "all"}: {it.What}");
            var outcome = ending == "png" ? await PictureAsync(it, box is not null, token) : await ClipAsync(pass, it, ending, seconds, token);
            _captured = exactly;
            return outcome;
        });

    // ---- what is meant -------------------------------------------------------------------------

    private async Task<Captured> CapturedAsync(Much much, int[]? box, WindowInfo? brought, CancellationToken token)
    {
        if (much == Much.Part)
        {
            if (box is null)
                throw new NotDone("Nothing is saved yet: for a part, call capture again with box_2d, the box around it on this picture.", look: true);
            if (_view is null || brought is not null)
                throw new NotDone($"{(brought is null ? "You have not seen the screen in this turn" : $"{Named(brought)} is in front now")}, so nothing is saved yet: call capture again with the box read on this picture.", look: true);
            if (box is not [>= 0 and var top, >= 0 and var left, <= Scale and var bottom, <= Scale and var right] || bottom <= top || right <= left)
                throw new NotDone("The box has no size, so nothing was saved. Give it as [y1, x1, y2, x2]: its top, left, bottom and right on the newest picture, each from 0 to 1000.");
        }

        if (much == Much.Monitor)
        {
            var on = _view is { Window: null } whole ? MonitorAt(whole.Area) : MonitorOf(desktop.Windows.Focused());
            return new Captured(on.Bounds, null, desktop.Screen.Monitors().Count > 1 ? $"the whole of monitor {on.Number}" : "the whole monitor", "Screen");
        }

        // The person who clicked the desktop, or talks with nothing in front, means what they see, which is the topmost window.
        var target = desktop.Windows.Focused() is { Shell: false, Minimized: false } front ? front : desktop.Windows.All().FirstOrDefault(w => !w.Minimized);
        if (target is null)
            throw new NotDone("No window is open on the screen, so nothing was saved. To save the whole monitor, set area to monitor.");
        Allowed(target);
        // A browser names its page a moment after it is first asked.
        if (target.Id == desktop.Windows.Focused()?.Id)
            await SaidAsync(page: false, token);
        var page = (await Task.Run(() => desktop.Names?.Controls(target) ?? [], CancellationToken.None).WaitAsync(token)).Where(c => c.Kind == ControlKind.Page && !c.Area.IsEmpty)
            .MaxBy(c => (long)c.Area.Width * c.Area.Height);
        // A program may show a small page beside what it is for.
        if (page is not null && (long)page.Area.Width * page.Area.Height * 2 < (long)target.Bounds.Width * target.Bounds.Height)
            page = null;
        var monitor = MonitorOf(target).Bounds;
        var name = page is { Name.Length: > 0 } ? page.Name : target.Title;
        if (much != Much.Part)
            return page is null || much == Much.Window
                ? new Captured(target.Bounds.Within(monitor), target, $"the window {Named(target)}", name)
                : new Captured(page.Area.Within(monitor), target, $"the page '{ComputerState.Plain(name)}'", name);

        var asked = Boxed(box);
        var shapes = _view!.Window?.Id == target.Id ? await Task.Run(() => desktop.Names?.Shapes(target) ?? [], CancellationToken.None).WaitAsync(token) : [];
        var meant = CaptureArea.Meant(asked, shapes);
        if (meant is null && !_cut && CaptureArea.Cut(asked, shapes) is { Count: > 0 } cut)
        {
            _cut = true;
            throw new NotDone($"Nothing is saved yet: that box goes through {string.Join(" and ", cut.Select(s => $"{(s.Kind == ShapeKind.Table ? "a table" : "a picture")}{(s.Name.Length > 0 ? $" '{OnScreen.Shown(s.Name)}'" : "")} at {OnView(s.Area)}"))}. Call capture again with the box of what the person asked for.", look: true);
        }

        return new Captured((meant?.Area ?? asked).Within(monitor), target, $"a part of {Named(target)}{(meant is { Name.Length: > 0 } ? $", '{OnScreen.Shown(meant.Name)}'" : "")}", meant is { Name.Length: > 0 } ? meant.Name : name);
    }

    // Where an area stands on the newest picture, as a box is given.
    private string OnView(Area area)
    {
        var view = _view!.Area;
        int Of(int at, int from, int extent) => Math.Clamp((at - from) * Scale / extent, 0, Scale);
        return $"[{Of(area.Y, view.Y, view.Height)}, {Of(area.X, view.X, view.Width)}, {Of(area.Bottom, view.Y, view.Height)}, {Of(area.Right, view.X, view.Width)}]";
    }

    // A place where nothing stands, or a film that its program keeps from being captured: a file of it would be worth nothing.
    private static void NotEmpty(Frame shown, bool part)
    {
        if (CaptureArea.OneColour(shown) is not var (red, green, blue))
            return;
        // A page in dark colours is hardly ever this dark.
        if ((red, green, blue) == (0, 0, 0))
            throw new NotDone("It comes out black, as a protected video does, so nothing was saved. Tell the person that this cannot be captured.");
        if (part)
            throw new NotDone("That area is empty on the screen, so nothing is saved: the box was beside the thing. Read it anew on this picture and call capture again.", look: true);
    }

    // ---- a picture -----------------------------------------------------------------------------

    private async Task<ToolOutcome> PictureAsync(Captured it, bool part, CancellationToken token)
    {
        var shown = desktop.Screen.Capture(it.Area);
        NotEmpty(shown, part);
        // It is taken already, so nobody waits for the outline that says what it was.
        var accent = await SaveAsync();
        _ = ShowAsync(accent);
        return Said($"Saved a picture of {it.What}", _saved, Captures(EntryKind.Picture, _saved, it, null), shown, "The picture shows it.");

        async Task<(byte, byte, byte)?> SaveAsync()
        {
            using var talk = await captures!.Talk(token);
            var path = CaptureArea.PathFor(FolderOf(captures.Pictures), it.Name, clock.GetLocalNow(), "png");
            await File.WriteAllBytesAsync(path, shown.Png(), token);
            _saved = path;
            talk.Tell(Told(path, null, shown));
            return talk.Accent;
        }

        async Task ShowAsync((byte R, byte G, byte B)? accent)
        {
            await captures!.Outline.OpenAsync(it.Area, MonitorAt(it.Area), accent ?? settings.Accent, CancellationToken.None);
            captures.Outline.Close();
        }
    }

    private string _saved = "";

    // ---- a film --------------------------------------------------------------------------------

    private async Task<ToolOutcome> ClipAsync(EmergencyStop.Pass pass, Captured it, string ending, int? seconds, CancellationToken token)
    {
        NotEmpty(desktop.Screen.Capture(it.Area), part: it.What.StartsWith("a part", StringComparison.Ordinal));
        var length = TimeSpan.FromSeconds(Math.Clamp(seconds ?? UsualClip, 1, LongestClip));
        var gif = ending == "gif";
        var (width, height) = CaptureArea.Fitted(it.Area, gif ? GifSize.Longest : VideoSize.Longest, gif ? GifSize.Shortest : VideoSize.Shortest);
        var path = CaptureArea.PathFor(FolderOf(captures!.Videos), it.Name, clock.GetLocalNow(), ending);
        var perSecond = gif ? GifPerSecond : VideoPerSecond;
        using var talk = await captures.Talk(token);
        ClipTaken taken;
        var whole = false;
        try
        {
            // The file is made ready while the outline opens.
            var made = Task.Run(() => gif ? new GifFile(File.Create(path), width, height) : (desktop.Video ?? throw new PlatformNotSupportedException("This computer has nothing to write a video with.")).Begin(path, width, height, perSecond), CancellationToken.None);
            try
            {
                await captures.Outline.OpenAsync(it.Area, MonitorAt(it.Area), talk.Accent ?? settings.Accent, token);
            }
            catch (OperationCanceledException)
            {
                (await made).Dispose();
                throw;
            }

            using var writer = await made;
            using var film = desktop.Screen.Film(it.Area, width, height);
            pass.Check();
            captures.Outline.Records();
            talk.Tell(new CaptureTold(CaptureTold.Records));
            taken = await ClipTaken.OfAsync(film, writer, length, perSecond, Following(it), clock, token);
            whole = true;
        }
        catch (PlatformNotSupportedException ex)
        {
            throw new NotDone($"{ex.Message} Nothing was saved. A gif can be made all the same.");
        }
        finally
        {
            captures.Outline.Close(atOnce: !whole);
            talk.Tell(new CaptureTold(CaptureTold.Ends));
            if (!whole)
                File.Delete(path);
        }

        await Console.Error.WriteLineAsync($"Recorded {taken.Frames} pictures of {width}x{height} in {taken.Length.TotalSeconds:0.0} s.");
        talk.Tell(Told(path, taken.Length, taken.Middle));
        var lasts = Math.Max(1, (int)Math.Round(taken.Length.TotalSeconds));
        return Said($"Recorded {lasts} second{(lasts == 1 ? "" : "s")} of {it.What}", path, Captures(EntryKind.Video, path, it, lasts), taken.Middle,
            (seconds > LongestClip ? $"One recording is {LongestClip} seconds at most. " : taken.Length < length - TimeSpan.FromSeconds(0.5) ? "It ends there because the window went away. " : "") + "The picture is from its middle.");
    }

    // Where the area is by now: it goes with its window, and is gone when that is closed or out of sight.
    private Func<Area?> Following(Captured it)
    {
        if (it.Window is not { } window)
            return () => it.Area;
        var (now, looked) = ((Area?)it.Area, clock.GetUtcNow());
        return () =>
        {
            if (clock.GetUtcNow() - looked < Follows)
                return now;
            looked = clock.GetUtcNow();
            if (desktop.Windows.All().FirstOrDefault(w => w.Id == window.Id) is not { Minimized: false } by)
                return now = null;
            var there = it.Area with { X = it.Area.X + by.Bounds.X - window.Bounds.X, Y = it.Area.Y + by.Bounds.Y - window.Bounds.Y };
            if (there != now)
                captures!.Outline.Follow(there);
            return now = there;
        };
    }

    // ---- what is said of it --------------------------------------------------------------------

    private static string FolderOf(string folder)
    {
        Directory.CreateDirectory(folder);
        return folder;
    }

    // Small: it stands under the bubble.
    private static CaptureTold Told(string path, TimeSpan? length, Frame shown) =>
        new(CaptureTold.Saved, path, length?.TotalSeconds, new FileInfo(path).Length, shown.FitIn(660, 360).Png());

    private ToolOutcome Said(string done, string path, string kept, Frame shown, string picture)
    {
        var bytes = new FileInfo(path).Length;
        var weight = bytes < 1_000_000 ? $"{Math.Max(1, bytes / 1000)} KB" : (bytes / 1e6).ToString("0.0", CultureInfo.InvariantCulture) + " MB";
        return ToolOutcome.Text($"{done}: {path}, {weight}.{kept} {picture}").WithPicture(shown.FitIn(settings.Picture.Width, settings.Picture.Height).PngWithin(Frame.MostBytes), "image/png");
    }
}
