using System.Globalization;
using System.Text;

using TheKrystalShip.Agent.Mcp;
using TheKrystalShip.Desktop.Clipboards;
using TheKrystalShip.Desktop.Harness;
using TheKrystalShip.Desktop.Pages;
using TheKrystalShip.Desktop.Screen;
using TheKrystalShip.Desktop.Stop;

namespace TheKrystalShip.Desktop.Tools;

/// <summary>
/// The agent's eyes and hands: every tool runs through here, one at a time. It passes the emergency stop before each input,
/// keeps the picture the model last saw, which its points are read on, and answers each action with what the screen shows then.
/// </summary>
public sealed partial class Operator(
    Platform desktop, EmergencyStop stop, Work work, OffLimits offLimits, DesktopSettings settings, PageSignals pages, TimeProvider clock, CaptureParts? captures = null,
    ClipboardHistory? clipboard = null) : IDisposable
{
    /// <summary>What a point's coordinates run to, across and down the screenshot, whatever its size.</summary>
    public const int Scale = 1000;

    /// <summary>The most characters one call types.</summary>
    public const int MostText = 4000;

    private const int MostWait = 15;

    // Two calls this close come from one step of the model, which saw no picture in between.
    private static readonly TimeSpan OneStep = TimeSpan.FromMilliseconds(120);
    private static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(100);
    private static readonly TimeSpan Breath = TimeSpan.FromMilliseconds(10);
    // How long a program may take before what it was given counts as having done nothing.
    private static readonly TimeSpan AnswersWithin = TimeSpan.FromMilliseconds(700);
    private static readonly TimeSpan SettleAtMost = TimeSpan.FromSeconds(2);
    // How many looks tell what never rests from what is on its way, such as a window that slides into place: some six tenths of a second.
    private const int TellsApart = 5;
    // How long what plays is asked for beside a message, which has a second in all, and how long a program is given to do what it was asked.
    private static readonly TimeSpan PlayingWithin = TimeSpan.FromMilliseconds(300);
    private static readonly TimeSpan PlaysWithin = TimeSpan.FromMilliseconds(2500);
    // How long a window that names next to nothing, or a browser that names no page, is given to say what is on it.
    private static readonly TimeSpan NamedWithin = TimeSpan.FromMilliseconds(2500);
    // How long a page that is loading is waited for.
    private static readonly TimeSpan LoadsWithin = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan OpensWithin = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan ComesForwardWithin = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan TabsFoundWithin = TimeSpan.FromMilliseconds(600);
    private static readonly TimeSpan LetsGoWithin = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan BetweenCharacters = TimeSpan.FromMilliseconds(8);
    private static readonly TimeSpan Hover = TimeSpan.FromMilliseconds(40);

    private readonly SemaphoreSlim _one = new(1, 1);
    private string _turn = "";
    private View? _view;
    private DateTimeOffset _answered;

    private readonly LiveComputer _computer = new(desktop);

    // The menu that is open in front of the window, which is then looked at and read alone; the menus a page has standing in it all the time;
    // and how many menus had come and gone when that was read.
    private OpenMenu? _menu;
    private (nint Window, HashSet<Area> Menus) _standing = (0, []);
    private int _menusRead;

    // The notes on how things are done that the model was given in this turn.
    private readonly HashSet<string> _told = [];

    // What the menu says stands in it, read while the screen came to rest and so right for the picture that follows.
    private OnScreen? _menuSaid;

    // What changed on the screen between the model's picture and its action, and so by itself.
    private Moving? _stirs;

    private sealed record OpenMenu(nint Window, Area Area);

    // What was open when the model was last told of it in this turn.
    private ComputerState? _known;

    // Whether a window was closed in this turn, and whether another was then held back, which is done once.
    private bool _closed, _spared;

    // Whether the action that runs brought its window to the front, which the model has seen no picture of.
    private bool _brought;

    // Whether the step of the model that is running was already given a picture it has not read.
    private bool _unread;

    // The action that last left the screen as it was, until one is made that does not.
    private string? _didNothing;

    // What one click selected, now and before the action that runs: any other action ends it.
    private string? _selected;
    private string? _selectedBefore;

    // What the action before this one was, when it was a click or when it put a text into a field that says it holds it.
    private Clicked? _clicked;
    private Typed? _typed;

    // The window that was scrolled while its cursor stayed where it was, now and before the action that runs.
    private nint? _scrolled;
    private nint? _scrolledBefore;

    private sealed record Clicked(nint? Window, string Target);

    private sealed record Typed(nint? Window, string Into, string Text);

    // What the model was last shown: the part of the desktop, the window it is (null for a whole monitor), a glance at it then, and
    // the names that came with it (null when none were asked for) and the dialogs that were open over its page.
    private sealed record View(Area Area, WindowInfo? Window, Frame Seen, OnScreen? Names, IReadOnlyList<string> Dialogs);

    // The window whose page was waited for in vain: some never say that they are loaded. It is waited for again once it did.
    private nint? _endless;

    // Whether this system names anything at all.
    private bool _named;

    // The windows that have said what is on them before, or were given the time to.
    private readonly HashSet<nint> _asked = [];

    // The cells of a window that never come to rest, such as a video's. They are no reaction to what the agent does.
    private sealed record Moving(nint? Window, Area Area, HashSet<int> Cells);

    private Moving? _moving;

    // Whether the action that runs changed no more than a line that lights up and its name elsewhere do, in the same window.
    private bool _little;

    // Those that moved before the action that runs: what it set in motion is its doing.
    private HashSet<int>? _before;

    // Where the last click went, and the one before it, which loses its light as the pointer leaves.
    private Area _touched, _left;

    // The window the model has read a picture of, whatever was shown to it since in the same step.
    private nint? _read;

    // An action that may leave the screen as it was: what it is, to know it again, and what the model reads then.
    private sealed record Vain(string What, string Hint);

    // How far apart two points are the same one, on the scale, and two edges of a window in pixels.
    private const int Near = 20;

    // Nothing was done, and the text says why.
    private sealed class NotDone(string message, bool look = false) : Exception(message)
    {
        public bool Look { get; } = look;
    }

    // ---- looking -------------------------------------------------------------------------------

    public Task<ToolOutcome> LookAsync(CallMeta call, CancellationToken cancellationToken) =>
        RunAsync(call, cancellationToken, (_, token) => LookAsync(token));

    public Task<ToolOutcome> LookAtMonitorAsync(CallMeta call, int number, CancellationToken cancellationToken) =>
        RunAsync(call, cancellationToken, (_, token) =>
        {
            var monitors = desktop.Screen.Monitors();
            var monitor = monitors.FirstOrDefault(m => m.Number == number)
                ?? throw new NotDone($"There is no monitor {number}. This computer has {monitors.Count}, numbered from 1.");
            return LookAsync(token, monitor);
        });

    /// <summary>
    /// What is open as a person writes. It is no call of the turn's: it waits for none that runs, shows no bubble, and leaves the
    /// emergency stop as it is, which only what acts has to pass.
    /// </summary>
    public string Beside()
    {
        // A program that does not answer at once is not waited for: nothing else would be told either.
        var playing = desktop.Media is { } media ? Task.Run(media.Now) : null;
        var open = _computer.Now().Beside(playing?.Wait(PlayingWithin) == true ? Playing.Told(playing.Result) : "");
        // What does not fit is lost at the end, where the oldest stand.
        return Board is { } board && clipboard!.Told(MostBeside - open.Length - 1, board.Sort) is { Length: > 0 } holds ? $"{open}\n{holds}" : open;
    }

    // ---- the pointer ---------------------------------------------------------------------------

    /// <summary>
    /// Clicks what is called <paramref name="target"/>, where its program says it stands at that moment. What has no name is
    /// clicked in the middle of its box on the newest picture, given as the model was trained to give one: top, left, bottom and
    /// right, each from 0 to <see cref="Scale"/>. Of two with one name, the box tells which.
    /// </summary>
    public Task<ToolOutcome> ClickAsync(CallMeta call, string target, int[]? box, MouseButton button, int count, string done, string? window, CancellationToken cancellationToken)
    {
        OnScreen.Thing? clicked = null;
        string? title = null;
        // Where nothing has a name, nobody can say that a thing is chosen: a file that is selected looks to a small model like one that is open.
        var hint = (_view?.Names is { IsEmpty: true } && count == 1 && button == MouseButton.Left
                ? $" If '{target}' is a file or a folder, it is selected and not open: open_item opens it."
                : $" '{target}' is probably open or chosen already, or is no button.")
            + " What you look for may be further down the page: scroll down.";
        return ActAsync(call, done, cancellationToken, async (pass, token) =>
        {
            await HandsOffAsync("nothing was clicked", token);
            await NotForGoodAsync("nothing was clicked", null, token);
            var (px, py) = await PlaceAsync(target, box, it => clicked = it, token);
            if (button == MouseButton.Left)
                await NotForGoodAsync("nothing was clicked", clicked?.Control.Name ?? target, token);
            _touched = clicked?.Control.Area ?? Boxed(box);
            // One click has selected it already, so whoever clicks it once more wants it open.
            if (button == MouseButton.Left && count == 1 && clicked is { Control: { Kind: ControlKind.Item, Selected: true, Opens: true } } && clicked.Called == _selectedBefore)
                (count, done) = (2, "Double-clicked.");
            title = desktop.Windows.Focused()?.Title;
            pass.Do(() => desktop.Hands.MoveTo(px, py));
            await Task.Delay(Hover, clock, token);
            // A line of a menu, or a button, may be the one that copies or the one that pastes.
            var works = Board is not null && button == MouseButton.Left && (_menu is not null || clicked?.Control.Kind is ControlKind.Button or ControlKind.Menu);
            if (works && _menu is not null)
                await KeepPersonsAsync(token);
            if (works && _newest is { } newest && desktop.Windows.Focused() is { Shell: false } into)
            {
                if (await LentAsync(newest, into, MayTakeWithin, () => { Click(); return Task.CompletedTask; }, token))
                    _went = $"That pasted {newest.Number} of your clipboard, the {newest.Called}.";
            }
            else
                Click();
            _clicked = new Clicked(desktop.Windows.Focused()?.Id, target);

            void Click() => pass.Do(() =>
            {
                // The person's own hand may have moved the pointer, or a window come under it, since.
                desktop.Hands.MoveTo(px, py);
                var under = desktop.Windows.At(px, py);
                Allowed(under);
                if (clicked is not null && desktop.Windows.Focused() is { } front && under?.Id != front.Id && under?.Program != front.Program)
                    throw new NotDone($"'{clicked.Called}' is behind another window, {(under is null ? "which has no name" : Named(under))}, so it was not clicked.");
                desktop.Hands.Click(button, count);
            });
        }, new Vain($"click {button} {count} {(box is [var top, var left, var bottom, var right] ? $"{(left + right) / 2 / Near} {(top + bottom) / 2 / Near}" : target)} {window}", hint),
            now =>
            {
                if (clicked is null)
                    return (now.IsEmpty || desktop.Windows.Focused()?.Sort == WindowSort.Folder) && count == 1 && button == MouseButton.Left && _little ? "Clicked once. One click only selects a file or a folder: open_item opens it." : null;
                if (count == 1 && button == MouseButton.Left && now.Again(clicked)?.Control is { Kind: ControlKind.Item, Selected: true, Opens: true })
                    _selected = clicked.Called;
                return Came(clicked, now, count, done, opened: desktop.Windows.Focused()?.Title != title);
            }, window: window);
    }

    // Where a click goes: to what has the name, or to the box.
    private async Task<(int X, int Y)> PlaceAsync(string target, int[]? box, Action<OnScreen.Thing> found, CancellationToken cancellationToken, bool fields = false)
    {
        if (_view is null)
            throw new NotDone("You have not seen the screen in this turn, so there is nothing to click yet. Look at the picture first.", look: true);
        // It was read on the picture of another window.
        if (_brought)
            box = null;
        var names = await NamesAsync(cancellationToken);
        // A page's notice may come seconds after the page, while the model reads the picture without it.
        if (_view.Window is { } shown && pages.Dialogs(shown.Id).Except(_view.Dialogs).FirstOrDefault() is { } opened
            && names.Find(target, fields: fields).One?.Control.Dialog is null)
            throw new NotDone($"{(opened.Length > 0 ? $"The dialog '{ComputerState.Plain(opened)}'" : "A dialog")} has opened since your picture, so nothing was clicked.", look: true);
        if (names.IsEmpty)
            return Point(box ?? throw new NotDone($"This window does not say what stands in it, so nothing was clicked. Give box_2d, the box around '{target}' in the newest picture."));

        if (desktop.Windows.Focused()?.Id != _view.Window?.Id && _view.Window is not null)
            throw new NotDone("The window in front is not the one in your picture, so nothing was done.", look: true);
        if (_unread && _view.Window?.Id != _read)
            throw new NotDone("Another window has come to the front since the picture you read, so nothing was clicked. Read the newest picture, one action at a time.");
        (int, int)? at = box is null || _unread ? null : Point(box);
        var (one, several) = names.Find(target, at, fields);
        // What is behind an open menu can be meant all the same: the click closes the menu.
        if (one is null && several.Count == 0 && names.Behind?.Find(target, null, fields).One is { } behind)
            one = behind;
        if (fields && one is not null && !OnScreen.TakesText(one.Control))
            one = names.FieldIn(one) ?? one;
        if (one is not null)
        {
            if (!one.Control.Enabled)
                throw new NotDone($"'{one.Called}' is greyed out: it cannot be used now, so it was not clicked.");
            found(one);
            return Middle(one.Control);
        }

        if (several.Count > 0)
            throw new NotDone($"{several.Count} things here are called '{target}', so none was clicked: {string.Join("; ", several.Take(10).Select(t => t.Called))}. Name one of them as it stands here.");
        var like = names.Find(target).Like;
        if (at is not var (x, y))
            throw new NotDone($"Nothing on the screen is called '{target}', so nothing was clicked.{Alike(like)} Name it as the list under the newest picture does; what the list does not hold takes box_2d too.");
        if (names.At(x, y) is { } there && !fields && there.Control.Enabled && names.Describes(target, there))
        {
            found(there);
            return Middle(there.Control);
        }

        if (names.At(x, y) is { } other)
            throw new NotDone($"Nothing on the screen is called '{target}', and what stands at that box is '{other.Called}', so nothing was clicked.{Alike(like)}");
        return (x, y);
    }

    private static string Alike(IReadOnlyList<OnScreen.Thing> like) => like.Count == 0 ? "" : $" There is {string.Join(", ", like.Take(6).Select(t => $"'{t.Called}'"))}.";

    // The middle of a thing; of a line of a list, which may run far past its words, near its start.
    private static (int X, int Y) Middle(ControlInfo control)
    {
        var area = control.Area;
        var across = control.Kind == ControlKind.Item ? Math.Min(area.Width / 2, area.Height * 3) : area.Width / 2;
        return (area.X + across, area.Y + area.Height / 2);
    }

    // What a click did, as the thing itself says afterwards. A window with another title than before shows something else: what was clicked did open.
    private static string Came(OnScreen.Thing clicked, OnScreen now, int count, string done, bool opened)
    {
        var verb = $"{done.TrimEnd('.')} '{clicked.Called}'.";
        return now.Again(clicked)?.Control switch
        {
            { On: { } on } => $"{verb} It is {(on ? "on" : "off")} now.",
            { Kind: ControlKind.Item, Selected: true, Opens: true } when count == 1 && !opened => $"{verb} It is selected, and not opened: one click only selects it.",
            { Selected: true } => $"{verb} It is selected now.",
            { Kind: ControlKind.Field or ControlKind.Choice, Focused: true } => $"{verb} It has the cursor.",
            _ => verb,
        };
    }

    public Task<ToolOutcome> DragAsync(CallMeta call, int fromX, int fromY, int toX, int toY, CancellationToken cancellationToken) =>
        ActAsync(call, "Dragged.", cancellationToken, async (pass, token) =>
        {
            const int steps = 12;
            var (ax, ay) = Point(fromX, fromY);
            var (bx, by) = Point(toX, toY);
            await HandsOffAsync("nothing was dragged", token);
            await NotForGoodAsync("nothing was dragged", _view?.Names?.At(bx, by)?.Control.Name, token);
            Allowed(desktop.Windows.At(bx, by));
            pass.Do(() => desktop.Hands.MoveTo(ax, ay));
            await Task.Delay(Hover, clock, token);
            pass.Do(() =>
            {
                desktop.Hands.MoveTo(ax, ay);
                Allowed(desktop.Windows.At(ax, ay));
                desktop.Hands.Button(MouseButton.Left, true);
            });
            for (var i = 1; i <= steps; i++)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(16), clock, token);
                var (x, y) = (ax + (bx - ax) * i / steps, ay + (by - ay) * i / steps);
                pass.Do(() => desktop.Hands.MoveTo(x, y));
            }

            await Task.Delay(Hover, clock, token);
            pass.Do(() => desktop.Hands.Button(MouseButton.Left, false));
        }, selects: () => true);

    /// <summary>
    /// Scrolls the window in front by one page, <c>up</c> or <c>down</c>. The model says no more: which part of the window it is, and how far
    /// a page goes, are measured here, so that nothing is passed over unseen on any screen.
    /// </summary>
    public Task<ToolOutcome> ScrollAsync(CallMeta call, string direction, string? window, CancellationToken cancellationToken)
    {
        var way = direction.Trim().ToLowerInvariant();
        string? came = null;
        return ActAsync(call, $"Scrolled {way} one page.", cancellationToken, async (pass, token) =>
        {
            if (way is not ("up" or "down"))
                throw new NotDone($"The direction is up or down, not '{direction}'.");
            await HandsOffAsync("nothing was scrolled", token);
            if (desktop.Windows.Focused() is not { Shell: false, Minimized: false } front)
                throw new NotDone("No window is in front, so there is nothing to scroll.");
            Allowed(front);
            (_moving, _scrolled) = (null, front.Id);
            var down = way == "down";
            came = await ScrollPartAsync(pass, front, down, token) ?? await ScrollPictureAsync(pass, front, down, token);
        }, new Vain($"scroll {way} {window}", ""), _ => came, window: window);
    }

    // A page is a little less than what shows, so that a line cut at the edge is read whole on the next.
    private const double Page = 0.85;

    // The most notches one page takes, where each goes next to nowhere.
    private const int MostNotches = 60;

    // By what the program says of itself: the part that scrolls, and whether it is at its end. Null when it says nothing.
    private async Task<string?> ScrollPartAsync(EmergencyStop.Pass pass, WindowInfo front, bool down, CancellationToken token)
    {
        const int least = 60, tries = 3;
        var names = await NamesAsync(token);
        var parts = (await PartsAsync(front, token)).Where(p => p.Area.Width >= least && p.Area.Height >= least).ToList();
        var (dialog, menus) = (names.DialogArea, desktop.Windows.Popups(front));
        // What is in front of the rest is meant, then the largest.
        var ordered = parts.OrderByDescending(p => menus.Any(m => MostlyWithin(p.Area, m))).ThenByDescending(p => MostlyWithin(p.Area, dialog)).ThenByDescending(p => (long)p.Area.Width * p.Area.Height).ToList();
        if (ordered.Count == 0)
            return null;
        if (!ordered[0].Goes(down))
            return down ? "This is its end: there is nothing further down." : "This is its top: there is nothing further up.";

        // A page behind a dialog says that it scrolls and may not.
        foreach (var part in ordered.Where(p => p.Goes(down)).Take(tries))
        {
            var (x, y) = SpotIn(part, parts, names, front);
            await PointToAsync(pass, x, y, token);
            var (_, by) = await NotchAsync(pass, part.Area, down, token);
            // Where a program is slow to say how far it has come, half the way is easily taken for the whole: the picture is asked first.
            if ((by ?? await ToldAsync(front, part, token)) is not { } step)
                continue;
            var more = Math.Clamp((int)(Page * part.Area.Height / step) - 1, 0, MostNotches);
            // What is in the part has slid under the pointer. A box that stands there now would take the turns that are left.
            if (SpotIn(part, parts, names, front, down ? step : -step) is var clear && clear != (x, y))
                await PointToAsync(pass, clear.X, clear.Y, token);
            await TurnAsync(pass, down, more, token);
            await StillAsync(part.Area, desktop.Screen.Glance(part.Area), token);
            return Same(part, await PartsAsync(front, token))?.Goes(down) != false ? $"Scrolled {(down ? "down" : "up")} one page. {Left(part, (more + 1) * step)}" : down ? "Scrolled down to the end." : "Scrolled up to the top.";
        }

        return "It did not scroll.";

        // A small model takes a few pages of a long list for all of it. What was turned is counted, as the program may tell of it late.
        string Left(ScrollPart part, double gone)
        {
            var left = (int)Math.Max(1, Math.Ceiling(((down ? part.Below : part.Above) - gone) / gone));
            return $"This is not {(down ? "the end" : "the top")}: about {left} more page{(left == 1 ? "" : "s")} {(down ? "below" : "above")}.";
        }
    }

    // A page behind a dialog may have its middle there too.
    private static bool MostlyWithin(Area inner, Area outer) => inner.Within(outer) is var both && (long)both.Width * both.Height * 10 > (long)inner.Width * inner.Height * 6;

    private static bool Within(Area inner, Area outer) => outer.Contains(inner.X + inner.Width / 2, inner.Y + inner.Height / 2);

    private async Task<IReadOnlyList<ScrollPart>> PartsAsync(WindowInfo front, CancellationToken token) =>
        await Task.Run(() => desktop.Names?.Scrolling(front) ?? [], CancellationToken.None).WaitAsync(token);

    // Where the wheel turns this part and no other: not over a part within it, nor over a list of choices, which it would change.
    // What is in the part has gone up by the pixels in slid since the parts and the names were read, but for what a page keeps in its place.
    private (int X, int Y) SpotIn(ScrollPart part, List<ScrollPart> parts, OnScreen names, WindowInfo front, int slid = 0)
    {
        double[] places = [0.5, 0.3, 0.7, 0.12, 0.88];
        var area = part.Area;
        bool Taken(int x, int y) => names.ChangesByWheel(x, y) || parts.Any(p => p != part && p.Area.Contains(x, y) && Within(p.Area, area) && p.Area.Height < area.Height);
        var spots = (from down in places from across in places select (X: area.X + (int)(area.Width * across), Y: area.Y + (int)(area.Height * down)))
            .Where(s => !Taken(s.X, s.Y + slid) && desktop.Windows.At(s.X, s.Y) is { } at && (at.Id == front.Id || at.Program == front.Program)).ToList();
        return spots.Where(s => !Taken(s.X, s.Y)).Concat(spots).Append((area.X + area.Width / 2, area.Y + area.Height / 2)).First();
    }

    // The same part, as its program tells of it later.
    private static ScrollPart? Same(ScrollPart part, IReadOnlyList<ScrollPart> now) =>
        now.Where(p => p.Name == part.Name && MostlyWithin(p.Area, part.Area)).MaxBy(p => (long)p.Area.Width * p.Area.Height);

    // How far a part has come, once it says nothing else for a while: a browser tells of it up to half a second late. Null when it has not moved.
    private async Task<int?> ToldAsync(WindowInfo front, ScrollPart before, CancellationToken token)
    {
        var (start, since, last) = (clock.GetUtcNow(), clock.GetUtcNow(), before.Above);
        while (clock.GetUtcNow() - since < AnswersWithin && clock.GetUtcNow() - start < SettleAtMost)
        {
            await Task.Delay(Poll, clock, token);
            if (Same(before, await PartsAsync(front, token))?.Above is { } now && Math.Abs(now - last) >= 1)
                (since, last) = (clock.GetUtcNow(), now);
        }

        return Math.Abs(last - before.Above) is >= 1 and var gone ? (int)gone : null;
    }

    // Turns the wheel by one notch, and says what changed in an area and by how many pixels it went, null when the picture does not say.
    private async Task<(Area Part, int? By)> NotchAsync(EmergencyStop.Pass pass, Area area, bool down, CancellationToken token)
    {
        // What lights up under the pointer has no part in it.
        await Task.Delay(Poll, clock, token);
        var before = desktop.Screen.Glance(area);
        await TurnAsync(pass, down, 1, token);
        return (await StillAsync(area, before, token)).SlidSince(before, down);
    }

    // What an area shows once it has changed and come to rest, or has not changed within the time.
    private async Task<Frame> StillAsync(Area area, Frame before, CancellationToken token)
    {
        var (last, until) = (before, clock.GetUtcNow() + AnswersWithin);
        while (true)
        {
            await Task.Delay(Poll, clock, token);
            var now = desktop.Screen.Glance(area);
            if ((!now.DiffersFrom(last) && now.DiffersFrom(before)) || clock.GetUtcNow() >= until)
                return now;
            last = now;
        }
    }

    // Where a window was seen to scroll.
    private readonly Dictionary<nint, (double Across, double Down)> _scrolls = [];

    // By the picture: what one turn of the wheel moves in it, and how far.
    private async Task<string?> ScrollPictureAsync(EmergencyStop.Pass pass, WindowInfo front, bool down, CancellationToken token)
    {
        const int notch = 120, small = 100;
        var area = Showing(null).Area;
        // The middle, then the sides, where a list may be the one part that scrolls. Where one has scrolled, no other is tried: at the end
        // of a text, the list beside it is not what is meant.
        (double Across, double Down)[] places = _scrolls.TryGetValue(front.Id, out var known) ? [known] : [(0.5, 0.5), (0.2, 0.5), (0.8, 0.5)];
        foreach (var place in places)
        {
            await PointToAsync(pass, area.X + (int)(area.Width * place.Across), area.Y + (int)(area.Height * place.Down), token);
            var (part, by) = await NotchAsync(pass, area, down, token);
            if (part.IsEmpty)
                continue;
            _scrolls[front.Id] = place;
            var step = by ?? notch * MonitorOf(front).Scale;
            await TurnAsync(pass, down, Math.Min(MostNotches, (int)(Page * Math.Max(small, part.Height) / step) - 1), token);
            return null;
        }

        return $"Nothing scrolls further {(down ? "down" : "up")}: it is at its end, or does not scroll.";
    }

    private async Task PointToAsync(EmergencyStop.Pass pass, int x, int y, CancellationToken token)
    {
        pass.Do(() =>
        {
            desktop.Hands.MoveTo(x, y);
            Allowed(desktop.Windows.At(x, y));
        });
        await Task.Delay(Hover, clock, token);
    }

    private async Task TurnAsync(EmergencyStop.Pass pass, bool down, int notches, CancellationToken token)
    {
        for (var i = 0; i < notches; i++)
        {
            pass.Do(() => desktop.Hands.Wheel(down ? -1 : 1));
            await Task.Delay(TimeSpan.FromMilliseconds(20), clock, token);
        }
    }

    // ---- the keyboard --------------------------------------------------------------------------

    /// <summary>
    /// Types where the keyboard is, or into the field called <paramref name="field"/>: what a field of one line held is typed over, and
    /// a longer one is typed on where the click puts the cursor. With <paramref name="below"/> it goes onto a new line, below the one
    /// that reads so or, where that is <c>the last line</c>, behind all that is there.
    /// </summary>
    public Task<ToolOutcome> TypeAsync(CallMeta call, string text, string? field, string? below, string? window, CancellationToken cancellationToken)
    {
        text = Meant(text);
        below = string.IsNullOrWhiteSpace(below) ? null : Folded(Meant(below));
        // A page may have a line that reads so, but nobody means that one.
        var atEnd = below is not null && IsTheLast(below);
        return ActAsync(call, "Typed it.", cancellationToken, async (pass, token) =>
        {
            var (clicked, last) = (_clicked, _typed);
            (_clicked, _typed) = (null, null);
            if (text.Length == 0)
                throw new NotDone("There is no text to type.");
            NotByHand(text);
            if (text.Length > MostText)
                throw new NotDone($"That is {text.Length} characters, and one call types at most {MostText}. Type it in parts.");
            await HandsOffAsync("nothing was typed", token);
            await NotForGoodAsync("nothing was typed", null, token);
            if (below is null && string.IsNullOrWhiteSpace(field))
                await NotScrolledAsync("nothing was typed", token);
            if (last?.Text == text && last.Window == desktop.Windows.Focused()?.Id && await ThereAsync(last, field, token))
            {
                _typed = last;
                throw new NotDone($"'{last.Into}' holds this text already, from your last action, so it was not typed again.");
            }

            if (!string.IsNullOrWhiteSpace(field))
                await EnterAsync(pass, field, clicked, token);
            var into = Front();
            if (into is null or { Shell: true })
                throw new NotDone("No window has the focus, so the text would go nowhere. Name its window in window.");

            var typed = 0;
            var line = text;
            if (atEnd)
                line = await ToTheEndAsync(pass, text, token);
            else if (below is not null)
                (below, line) = await ToBelowAsync(pass, below, text, token);
            var runes = line.ReplaceLineEndings("\n").EnumerateRunes().ToList();
            foreach (var rune in runes)
            {
                await HandsOffAsync(typed == 0 ? "nothing was typed" : $"only the first {typed} of {runes.Count} characters were typed", token);
                pass.Do(() =>
                {
                    if (desktop.Windows.Focused()?.Id != into.Id)
                        throw new NotDone($"The focus left '{ComputerState.Plain(into.Title)}' after {typed} characters, so the rest was not typed.", look: true);
                    if (rune.Value is '\n' or '\t')
                    {
                        var key = rune.Value == '\n' ? "enter" : "tab";
                        desktop.Hands.Key(key, true);
                        desktop.Hands.Key(key, false);
                    }
                    else
                    {
                        desktop.Hands.Type(rune);
                    }
                });
                typed++;
                await Task.Delay(BetweenCharacters, clock, token);
            }
        }, came: now =>
        {
            if (now.WithKeyboard is not { } at || at.Control.Kind == ControlKind.Text)
                return null;
            if (!OnScreen.TakesText(at.Control))
                return $"Typed it, but the keyboard is at '{at.Called}', which is no field.";
            // Nobody can say what a password is, and a tab has gone on to another field.
            if (at.Control.Value is not { } held || text.Contains('\t'))
                return $"Typed it into '{at.Called}'.";
            if (Holds(held, text))
            {
                _typed = new Typed(desktop.Windows.Focused()?.Id, at.Called, text);
                var all = Folded(held);
                return $"Typed it into '{at.Called}'" + (
                    atEnd ? all.EndsWith(Folded(text), StringComparison.Ordinal) ? ", at the end." : "."
                    : below is null ? "."
                    : $", {(all.Contains($"{below} {Folded(text)}", StringComparison.Ordinal) ? "below" : "but it does not stand below")} '{OnScreen.Shown(below)}'.");
            }

            return OnScreen.Shown(held) switch
            {
                "" => $"Typed it into '{at.Called}', which is empty now.",
                [.., '…'] => $"Typed it into '{at.Called}', where it does not stand exactly as it was typed.",
                var whole => $"Typed it into '{at.Called}', which now holds \"{whole}\".",
            };
        }, types: true, window: window);
    }

    private static bool IsTheLast(string below) => below.ToLowerInvariant() is "the last line" or "last line" or "the end" or "end";

    // Whether a field's words are those of a text, however either breaks its lines.
    private static bool Holds(string held, string text) => Folded(text) is { Length: > 0 } wanted && Folded(held).Contains(wanted, StringComparison.Ordinal);

    private static string Folded(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    // Whether what was typed last is still where it went, and is asked for there again.
    private async Task<bool> ThereAsync(Typed last, string? field, CancellationToken cancellationToken)
    {
        var names = await NamesAsync(cancellationToken);
        return names.WithKeyboard is { Control.Value: { } held } at && at.Called == last.Into && Holds(held, last.Text)
            && (string.IsNullOrWhiteSpace(field) || names.Find(field, fields: true).One is { } meant && (meant.Called == at.Called || names.FieldIn(meant) == at));
    }

    // A key the person holds turns what the agent does into something else: a letter into a shortcut, the wheel into a zoom.
    private async Task HandsOffAsync(string so, CancellationToken cancellationToken)
    {
        if (desktop.Hands.Held().Count > 0 && !await UntilAsync(() => desktop.Hands.Held().Count == 0, LetsGoWithin, cancellationToken))
            throw new NotDone($"The person is holding {string.Join(" and ", desktop.Hands.Held().DefaultIfEmpty("a key"))}, so {so}.");
    }

    // Files go to the recycle bin and never past it, whoever asks: the owner's rule, which no file of settings changes.
    private async Task NotForGoodAsync(string so, string? what, CancellationToken cancellationToken)
    {
        if (desktop.Windows.Focused() is not { } front)
            return;
        if (await Task.Run(() => desktop.Bin?.AsksToDeleteForGood(front) == true, cancellationToken))
            throw new NotDone($"This would delete for good, so {so}.{ForGood}");
        if (what is not null && await Task.Run(() => desktop.Bin?.DeletesUnasked(front, what) == true, cancellationToken))
            throw new NotDone($"The recycle bin is switched off on this computer, so this would delete for good, and {so}. Tell the person that you did not delete it, and why.");
    }

    private const string WholePage = " Ctrl+A puts the text of the whole page into your clipboard, to paste it.";

    private const string ForGood = " Press Escape, which leaves everything as it is, and tell the person that you did not delete it, as it cannot go to the recycle bin. You cannot delete for good, so do not offer it: they can do that themselves.";

    /// <summary>
    /// The text the model means. It writes a line break as a backslash and an n, as its own format of a call has no such mark; in
    /// a text with a path of Windows' they are the start of a name.
    /// </summary>
    internal static string Meant(string text) =>
        text.Contains(@":\", StringComparison.Ordinal) || text.StartsWith(@"\\", StringComparison.Ordinal)
            ? text
            : text.Replace(@"\r\n", "\n", StringComparison.Ordinal).Replace(@"\n", "\n", StringComparison.Ordinal).Replace(@"\t", "\t", StringComparison.Ordinal);

    // A text is scrolled to its end and the cursor stays where it was, which is not where one looks: what is written then stands out of sight.
    private async Task NotScrolledAsync(string so, CancellationToken token)
    {
        if (_scrolledBefore is null || _scrolledBefore != desktop.Windows.Focused()?.Id
            || (await NamesAsync(token)).WithKeyboard is not { Control: { Kind: ControlKind.Field, Value: { } held } } || !held.AsSpan().Trim().ContainsAny('\r', '\n'))
            return;
        _scrolled = _scrolledBefore;
        throw new NotDone($"Scrolling did not move the cursor, so {so}. To add a line, use type_text with below: \"the last line\", or the words of the line it goes under.");
    }

    // Takes the cursor behind all that is there, and gives the text with the line break that puts it on a line of its own. Enter in a
    // field of one line sends it off, so where a field does not say that it is longer there is none.
    private async Task<string> ToTheEndAsync(EmergencyStop.Pass pass, string text, CancellationToken token)
    {
        await ChordAsync(pass, ["ctrl", "end"], token);
        return (await NamesAsync(token)).WithKeyboard is { Control: { Kind: ControlKind.Field, Value: var held } control } && !OfOneLine(control)
            && held is not "" && held?[^1] is not ('\r' or '\n') && text[0] is not ('\r' or '\n')
            ? "\n" + text
            : text;
    }

    // Takes the cursor to the end of the line that reads so, and gives that line whole and the text with a line break before it. It goes there a character
    // at a time, as a long line may be shown as several.
    private async Task<(string Line, string Text)> ToBelowAsync(EmergencyStop.Pass pass, string line, string text, CancellationToken token)
    {
        var byHand = $"Click the line '{line}', press End, then type a line break and the text.";
        if ((await NamesAsync(token)).WithKeyboard is not { Control: { Kind: ControlKind.Field, Value: { } held } control } || OfOneLine(control))
            throw new NotDone($"This window does not say what lines stand in it, so nothing was typed. {byHand}");
        var lines = held.ReplaceLineEndings("\n").Split('\n');
        var found = Reading(l => l.Equals(line, StringComparison.OrdinalIgnoreCase));
        if (found.Count == 0)
            found = Reading(l => l.Contains(line, StringComparison.OrdinalIgnoreCase));
        if (found.Count != 1)
            throw new NotDone(found.Count == 0 ? $"No line there reads '{line}', so nothing was typed." : $"{found.Count} lines there read '{line}', so nothing was typed. {byHand}");
        var steps = new StringInfo(string.Join('\n', lines[..(found[0] + 1)])).LengthInTextElements;
        if (steps > MostText)
            throw new NotDone($"That line is too far down, so nothing was typed. {byHand}");

        await ChordAsync(pass, ["ctrl", "home"], token);
        for (var i = 0; i < steps; i++)
        {
            pass.Do(() =>
            {
                Allowed(desktop.Windows.Focused());
                desktop.Hands.Key("right", true);
                desktop.Hands.Key("right", false);
            });
            if (i % 20 == 19)
                await Task.Delay(BetweenCharacters, clock, token);
        }

        return (Folded(lines[found[0]]), "\n" + text.Trim('\r', '\n'));

        List<int> Reading(Func<string, bool> so) => [.. Enumerable.Range(0, lines.Length).Where(i => so(Folded(lines[i])))];
    }

    private bool OfOneLine(ControlInfo control) => control.Area.Height <= 48 * MonitorAt(control.Area).Scale;

    // Puts the cursor in a field, on all it holds when that is one line and is to be replaced.
    private async Task EnterAsync(EmergencyStop.Pass pass, string field, Clicked? clicked, CancellationToken token, bool replaces = true)
    {
        if ((await NamesAsync(token)).IsEmpty)
        {
            if (clicked is not null && clicked.Window == desktop.Windows.Focused()?.Id && OnScreen.MayBeOne(clicked.Target, field))
                return;
            throw new NotDone($"This window does not say what stands in it, so nothing was typed. Click '{field}' first, then type.");
        }

        OnScreen.Thing? found = null;
        var (x, y) = await PlaceAsync(field, null, it => found = it, token, fields: true);
        if (found is not { Control: var control } || !OnScreen.TakesText(control))
            throw new NotDone($"'{field}' is no field, so nothing was typed."
                + ((await NamesAsync(token)).WithKeyboard is { } at && OnScreen.TakesText(at.Control) ? $" The cursor is in '{at.Called}': leave field out to type there." : ""));
        if (!control.Focused)
        {
            pass.Do(() => desktop.Hands.MoveTo(x, y));
            await Task.Delay(Hover, clock, token);
            pass.Do(() =>
            {
                desktop.Hands.MoveTo(x, y);
                Allowed(desktop.Windows.At(x, y));
                desktop.Hands.Click(MouseButton.Left, 1);
            });
            await Task.Delay(Poll, clock, token);
        }

        if (!replaces || string.IsNullOrEmpty(control.Value) || !OfOneLine(control))
            return;
        pass.Do(() =>
        {
            Allowed(desktop.Windows.Focused());
            desktop.Hands.Key("ctrl", true);
            desktop.Hands.Key("a", true);
            desktop.Hands.Key("a", false);
            desktop.Hands.Key("ctrl", false);
        });
    }

    public Task<ToolOutcome> PressAsync(CallMeta call, string keys, string? window, CancellationToken cancellationToken)
    {
        var (selects, copies) = (false, false);
        if (keys.Trim().Trim('{', '}').Equals("ctrl+v", StringComparison.OrdinalIgnoreCase))
            window = ButTheChosen(window);
        return ActAsync(call, $"Pressed {keys}.", cancellationToken, async (pass, token) =>
        {
            var chord = Chord(keys);
            // It is what a small model reaches for whatever is to be done with a window.
            if (chord.Contains("alt") && chord.Contains("f4"))
                throw new NotDone("Alt+F4 closes a window, so it was not pressed." + (desktop.Arranger is not null ? " To minimize or move a window call arrange_window." : desktop.Tiles is not null ? " To move or hide a window call move_window." : "") + " To close one, if the person asked for that, call close_window.");
            if (chord.FirstOrDefault(k => !desktop.Hands.HasKey(k)) is { } unknown)
                throw new NotDone($"There is no key '{unknown}'. Keys are named as Enter, Escape, Tab, Ctrl+S, Alt+Left, Win, Down, PageDown.");
            if (chord.Count == 2 && chord.Contains("shift") && (chord.Contains("delete") || chord.Contains("del")))
                throw new NotDone("Shift+Delete deletes a file for good, so it was not pressed. Delete moves it to the recycle bin; in a text, Ctrl+X cuts.");
            await HandsOffAsync("nothing was pressed", token);
            if (chord is not ["escape" or "esc"])
                await NotForGoodAsync("nothing was pressed", string.Join('+', chord), token);
            if (chord is ["enter"])
                await NotScrolledAsync("nothing was pressed", token);
            if (chord is not ["ctrl", "end" or "home"])
                _scrolled = _scrolledBefore;
            Front();
            if (Board is not { } board)
            {
                await ChordAsync(pass, chord, token);
                return;
            }

            selects = chord is ["ctrl", "a"] || (chord.Contains("shift") && chord.Any(Extends.Contains));
            copies = chord is ["ctrl", "c" or "x" or "insert"];
            if (chord is ["ctrl", "v"] or ["ctrl", "shift", "v"] && _newest is { } newest)
            {
                var opened = await PasteAsync(pass, newest, chord, token);
                _went = $"{opened}That pasted {newest.Number} of your clipboard.";
                return;
            }

            if (copies)
                await KeepPersonsAsync(token);
            await ChordAsync(pass, chord, token);
            if (chord is ["ctrl", "v"])
                _went = "That pastes what the person copied last. What is in your clipboard is pasted with paste.";
            else if (copies && !await UntilAsync(() => board.Changes != _changes, AnswersWithin, token))
                _went = "Nothing was copied.";
        }, new Vain($"press {keys} {window}", " Copying and saving often show nothing."), window: window, selects: () => selects, copies: () => copies);
    }

    private async Task ChordAsync(EmergencyStop.Pass pass, IReadOnlyList<string> chord, CancellationToken token)
    {
        var held = new Stack<string>();
        try
        {
            foreach (var key in chord)
            {
                pass.Do(() =>
                {
                    Allowed(desktop.Windows.Focused());
                    desktop.Hands.Key(key, true);
                });
                held.Push(key);
                await Task.Delay(TimeSpan.FromMilliseconds(20), clock, token);
            }
        }
        finally
        {
            // The stop has let go of them itself, and letting go of a key that is not held does nothing.
            while (held.TryPop(out var key))
                desktop.Hands.Key(key, false);
        }
    }

    /// <summary>The keys of a chord: <c>Ctrl+Shift+S</c>, and <c>Ctrl++</c> for the plus key.</summary>
    internal static IReadOnlyList<string> Chord(string keys)
    {
        var text = keys.Trim().ToLowerInvariant();
        // {Ctrl+V}, as a whole.
        if (text.Length > 3 && text[0] == '{' && text[^1] == '}' && text.IndexOf('}') == text.Length - 1)
            text = text[1..^1];
        var plus = text == "+" || text.EndsWith("++", StringComparison.Ordinal);
        var parts = (plus ? text[..^1] : text).Split('+', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries).Select(KeyName).ToList();
        if (plus)
            parts.Add("+");
        return parts.Count is > 0 and <= 5
            ? parts
            : throw new NotDone("Name one key, or a chord of up to five joined by +, such as Ctrl+S.");
    }

    // A key as the keyboards here name it, from the ways others do: {Enter}, Left Arrow, Page Down.
    private static string KeyName(string key)
    {
        var name = key.Length > 2 && key[0] == '{' && key[^1] == '}' ? key[1..^1] : key;
        if (name.Length > 1)
            name = string.Concat(name.Where(c => c is not (' ' or '_' or '-')));
        return name switch
        {
            "leftarrow" => "left",
            "rightarrow" => "right",
            "uparrow" => "up",
            "downarrow" => "down",
            "spacebar" => "space",
            "bs" => "backspace",
            _ => name,
        };
    }

    // ---- windows and programs ------------------------------------------------------------------

    /// <summary>Brings a window to the front and shows it.</summary>
    public Task<ToolOutcome> SwitchAsync(CallMeta call, string title, CancellationToken cancellationToken) =>
        ActAsync(call, "It is in front now.", cancellationToken, async (pass, token) =>
            await BringAsync(pass, Find(title), token));

    // The open window of a title, a part of one, or a program. Of several it is the one in front when that is enough to know it by.
    private WindowInfo Find(string title, bool orFront = false)
    {
        var windows = desktop.Windows.All();
        // A long title is told cut short, with this mark at its end.
        var wanted = ComputerState.Plain(title.Trim().TrimEnd('…'));
        Func<WindowInfo, bool>[] ways =
        [
            w => ComputerState.Plain(ComputerState.TitleAmong(w, windows)).Equals(wanted, StringComparison.OrdinalIgnoreCase),
            w => ComputerState.Plain(w.Title).Equals(wanted, StringComparison.OrdinalIgnoreCase),
            w => w.Program.Equals(wanted, StringComparison.OrdinalIgnoreCase),
            // As it is told, with the program behind it, and with its quotes or without.
            w => Named(w, windows).Replace("'", "", StringComparison.Ordinal).Equals(wanted.Replace("'", "", StringComparison.Ordinal), StringComparison.OrdinalIgnoreCase),
            w => wanted.Length > 0 && ComputerState.Plain(w.Title).Contains(wanted, StringComparison.OrdinalIgnoreCase),
        ];
        foreach (var way in ways)
        {
            var found = windows.Where(way).ToList();
            if (found.Count == 1)
                return found[0];
            if (orFront && found.FirstOrDefault(w => w.Id == desktop.Windows.Focused()?.Id) is { } front)
                return front;
            if (found.Count > 1)
                throw new NotDone($"More than one window matches '{title}'. Name one as it stands here:\n" + string.Join("\n", found.Select(w => "- " + Named(w, windows))));
        }

        throw new NotDone(windows.Count == 0
            ? "No window is open."
            : $"No open window matches '{title}'. The open windows:\n" + string.Join("\n", windows.Select(w => "- " + Named(w, windows))));
    }

    private static string Named(WindowInfo window, IReadOnlyList<WindowInfo>? all = null) => $"'{ComputerState.Plain(ComputerState.TitleAmong(window, all ?? []))}' ({window.Program})";

    // ---- the windows themselves ----------------------------------------------------------------

    /// <summary>Asks a window to close, as its button does. Its program may ask something first, which the picture then shows.</summary>
    public Task<ToolOutcome> CloseAsync(CallMeta call, string? window, CancellationToken cancellationToken)
    {
        WindowInfo? closing = null;
        bool Open() => closing is { } it && desktop.Windows.All().Any(w => w.Id == it.Id);
        return ActAsync(call, "Asked it to close.", cancellationToken, async (pass, token) =>
        {
            if (desktop.Windows.Focused() is not { Shell: false } front)
                throw new NotDone("No window is in front, so there is none to close. The other open windows are left as they are unless the person asked to close them.");
            Allowed(front);
            // Asked to close one, a small model goes on to the next as it comes to the front. Whether the person meant more is for it to
            // say, by asking again.
            if (_closed && !_spared)
            {
                _spared = true;
                throw new NotDone($"{Named(front)} was left open: you have closed a window for this request already. If the person asked to close this one too, call close_window again. If they asked to close one window, you are done.");
            }

            pass.Do(() =>
            {
                Allowed(desktop.Windows.Focused());
                desktop.Windows.Close(front);
            });
            closing = front;
            if (await UntilAsync(() => !Open(), AnswersWithin, token))
            {
                _closed = true;
                await NextAsync(pass, token);
            }
        }, new Vain($"close {window}", ""), _ => Open() ? $"{Named(closing!)} was asked to close and is still open." : null, window: window);
    }

    /// <summary>
    /// Puts a window at a place (<see cref="Places.Names"/>), on another monitor, or both. Nothing here depends on a monitor's size or scale:
    /// where the window came to stand is looked at, and put right.
    /// </summary>
    public Task<ToolOutcome> ArrangeAsync(CallMeta call, string? place, string? monitor, string? window, CancellationToken cancellationToken)
    {
        var to = string.IsNullOrWhiteSpace(place) ? null : Places.Read(place);
        var away = to is Place.Minimized;
        string? came = null;
        return ActAsync(call, "Done.", cancellationToken, async (pass, token) =>
        {
            if (to is null && !string.IsNullOrWhiteSpace(place))
                throw new NotDone($"There is no place '{place}', so nothing was moved. A place is {Places.Names}.");
            if (to is null && string.IsNullOrWhiteSpace(monitor))
                throw new NotDone($"Nothing was moved: say in place where it goes, which is {Places.Names}, or in monitor on which one.");
            // One that goes out of sight is not brought to the front for it.
            var target = away && !string.IsNullOrWhiteSpace(window) ? Find(window, orFront: true) : desktop.Windows.Focused();
            if (target is null or { Shell: true })
                throw new NotDone("No window is in front, so nothing was moved. Name the one that is meant in window.");
            Allowed(target);
            came = away ? await MinimizeAsync(pass, target, token) : await PutAsync(pass, target, to, monitor, token);
        }, new Vain($"arrange {place} {monitor} {window}", ""), _ => came, window: away ? null : window, unseen: () => away && came is not null);
    }

    private async Task<string> MinimizeAsync(EmergencyStop.Pass pass, WindowInfo target, CancellationToken token)
    {
        if (target.Minimized)
            return $"{Named(target)} is minimized already.";
        pass.Do(() => desktop.Arranger!.Stand(target, Standing.Minimized));
        if (!await UntilAsync(() => Now(target) is null or { Minimized: true }, ComesForwardWithin, token))
            throw new NotDone($"{Named(target)} did not let itself be minimized.");
        // A dialog goes with its window and is listed no more, which is not to be told as closed.
        if (Now(target) is null && _known is { } known)
            _known = known with { Windows = [.. known.Windows.Where(w => w.Id != target.Id)] };
        await NextAsync(pass, token);
        return $"{Named(target)} is minimized now, and still open.";
    }

    private async Task<string> PutAsync(EmergencyStop.Pass pass, WindowInfo target, Place? place, string? monitor, CancellationToken token)
    {
        var all = desktop.Screen.Monitors();
        var from = MonitorOf(target);
        var on = string.IsNullOrWhiteSpace(monitor) ? from : Places.Screen(monitor, from, all)
            ?? throw new NotDone(all.Count < 2
                ? "This computer has one monitor, so nothing was moved."
                : $"There is no monitor '{monitor}' from where {Named(target)} is, which is monitor {from.Number}, so nothing was moved. {Places.Told(all)}");
        // One that fills its monitor fills the next one too, unless something else was asked for.
        var fills = place is Place.Maximized || (place is null && target.Maximized);
        if (fills && target.KeepsSize)
            throw new NotDone($"{Named(target)} cannot be maximized: its size cannot be changed.");
        var where = all.Count > 1 ? $" on monitor {on.Number}" : "";
        if (fills && target.Maximized && on.Number == from.Number)
            return $"{Named(target)} is maximized{where} already.";

        if (place is Place.Restored && !target.Maximized && on.Number == from.Number)
            return $"{Named(target)} is at its own size already.";
        // Back to its own size first: what fills a monitor cannot be moved. Up from the taskbar it may fill it still.
        for (var step = 0; step < 2 && Now(target) is { } still && (still.Maximized || still.Minimized) && !(fills && on.Number == from.Number); step++)
        {
            pass.Do(() => desktop.Arranger!.Stand(target, Standing.Restored));
            await UntilAsync(() => Now(target) is { } now && (now.Maximized, now.Minimized) != (still.Maximized, still.Minimized), ComesForwardWithin, token);
        }

        var part = place is { } named ? Places.Part(named, on.Room) : null;
        if (part is not null || place is Place.Center || on.Number != from.Number)
            await StandAsync(pass, target, on, part, token);
        if (fills)
        {
            pass.Do(() => desktop.Arranger!.Stand(target, Standing.Maximized));
            if (!await UntilAsync(() => Now(target) is { Maximized: true }, ComesForwardWithin, token))
                throw new NotDone($"{Named(target)} did not let itself be maximized.", look: true);
            return $"{Named(target)} is maximized{where} now.";
        }

        if (Now(target) is not { } stands)
            throw new NotDone($"{Named(target)} was closed meanwhile.", look: true);
        if (part is null)
            return place is Place.Restored && on.Number == from.Number ? $"{Named(target)} is at its own size again." : $"{Named(target)} is in the middle{(all.Count > 1 ? $" of monitor {on.Number}" : " of the screen")} now.";
        return $"{Named(target)} is in {Places.Called(place!.Value)}{(all.Count > 1 ? $" of monitor {on.Number}" : " of the screen")} now."
            + (stands.Bounds.Width > part.Value.Width + Near || stands.Bounds.Height > part.Value.Height + Near ? " It does not go that small, so it covers more." : "");
    }

    // Puts a window in a part of a monitor, or in its middle at the size it has. A program answers in its own time, may take another size as
    // it comes to a monitor of another scale, and may have a least size: so it is looked at and put again, by the size it then has.
    private async Task StandAsync(EmergencyStop.Pass pass, WindowInfo target, MonitorInfo on, Area? part, CancellationToken token)
    {
        const int exact = 2, most = 4;
        for (var taken = 0; taken < most && Now(target) is { } now; taken++)
        {
            var goal = part is not { } room ? Places.Middle(now.Bounds, on.Room, now.KeepsSize)
                : now.KeepsSize ? Places.Middle(now.Bounds, room, keepsSize: true)
                : taken < exact ? room
                : Places.Inside(now.Bounds with { X = room.X, Y = room.Y }, on.Room);
            if (Stands(now.Bounds, goal))
                return;
            pass.Do(() => desktop.Arranger!.Put(now, goal));
            await UntilAsync(() => Now(target) is not { } moved || Stands(moved.Bounds, goal), AnswersWithin, token);
            await Task.Delay(Poll, clock, token);
        }

        // A program that draws whole letters alone stops a little short.
        static bool Stands(Area window, Area goal) =>
            Math.Abs(window.X - goal.X) <= Near && Math.Abs(window.Y - goal.Y) <= Near && Math.Abs(window.Width - goal.Width) <= Near && Math.Abs(window.Height - goal.Height) <= Near;
    }

    // The next window comes to the front when the one there goes, but now and then Windows leaves the front empty. A model that is shown an
    // empty desktop takes it that nothing else is open.
    private async Task NextAsync(EmergencyStop.Pass pass, CancellationToken token)
    {
        bool Empty() => desktop.Windows.Focused() is null or { Shell: true } or { Minimized: true };
        if (await UntilAsync(() => !Empty(), AnswersWithin, token) || desktop.Windows.All().FirstOrDefault(w => !w.Minimized) is not { } next)
            return;
        pass.Check();
        desktop.Windows.Bring(next);
        await UntilAsync(() => !Empty(), ComesForwardWithin, token);
    }

    private WindowInfo? Now(WindowInfo window) => desktop.Windows.All().FirstOrDefault(w => w.Id == window.Id);

    public Task<ToolOutcome> OpenAsync(CallMeta call, string program, CancellationToken cancellationToken) =>
        ActAsync(call, $"Started {program}.", cancellationToken, async (pass, token) =>
        {
            if (offLimits.ReasonToOpen(program) is { } reason)
                throw new NotDone(reason);
            var before = desktop.Windows.Focused()?.Id;
            var there = desktop.Windows.All();
            var open = there.Select(w => w.Id).ToHashSet();
            pass.Check();
            if (!await Task.Run(() => desktop.Programs.Open(program), token))
                throw new NotDone($"There is no program called '{program}' on this computer. {Installed()}");
            // Its window may open behind a notification, which has the keyboard then.
            WindowInfo? New() => desktop.Windows.All().FirstOrDefault(w => !open.Contains(w.Id) && !w.Minimized);
            // One that runs already may show what is new in the window it has, which can be on another workspace.
            bool IsIts(WindowInfo w) => w is { Minimized: true, Workspace: not null } && (program.Contains(w.Program, StringComparison.OrdinalIgnoreCase) || w.Program.Contains(program.Trim(), StringComparison.OrdinalIgnoreCase));
            WindowInfo? Elsewhere() => desktop.Windows.All().FirstOrDefault(w => IsIts(w) && there.All(t => t.Id != w.Id || t.Title != w.Title));
            await UntilAsync(() => (desktop.Windows.Focused() is { Shell: false } now ? now.Id != before : New() is not null) || Elsewhere() is not null, OpensWithin, token);
            var front = desktop.Windows.Focused() is { Shell: false } shown ? shown : null;
            var came = front is not null && front.Id != before;
            if ((came ? null : (front is null ? New() : null) ?? Elsewhere() ?? desktop.Windows.All().FirstOrDefault(IsIts)) is { } hidden)
            {
                pass.Check();
                desktop.Windows.Bring(hidden);
                await UntilAsync(() => desktop.Windows.Focused()?.Id == hidden.Id, ComesForwardWithin, token);
            }
        }, new Vain($"open {program}", " It has shown no window yet: wait for it before opening it again."));

    /// <summary>Has the app show the person its own settings, which nothing but the person works.</summary>
    internal Task<ToolOutcome> ShowSettingsAsync(CallMeta call, Notices.Messages messages, CancellationToken cancellationToken) =>
        RunAsync(call, cancellationToken, async (pass, token) =>
        {
            pass.Check();
            return await messages.OpenSettingsAsync(token);
        });

    // The menu's programs the agent may open, as many as a small model reads without losing its place.
    private string Installed()
    {
        const int most = 80;
        var names = desktop.Programs.Names().Where(p => offLimits.ReasonToOpen(p) is null).Distinct(StringComparer.Ordinal).Order(StringComparer.OrdinalIgnoreCase).ToList();
        return names.Count == 0 ? "Its menu lists none."
            : $"Its programs are: {string.Join(", ", names.Take(most))}{(names.Count > most ? $" and {names.Count - most} more" : "")}.";
    }

    /// <summary>Opens a folder or a document by its whole path.</summary>
    public Task<ToolOutcome> OpenPathAsync(CallMeta call, string text, CancellationToken cancellationToken) =>
        ActAsync(call, $"Opened {text.Trim()}.", cancellationToken, async (pass, token) =>
        {
            var (path, why) = Paths.Find(text);
            if (path is null)
                throw new NotDone(why);
            var (before, open) = (desktop.Windows.Focused(), desktop.Windows.All());
            pass.Check();
            if (!await Task.Run(() => desktop.Programs.OpenPath(path), token))
                throw new NotDone($"This computer has no program set to open '{path}' with.");
            if (Board is not null && File.Exists(path))
                _went = WentIn(Add(new ClipboardEntry { Kind = ClipboardEntry.KindOf(path), Files = [path] }));
            bool Came() => desktop.Windows.Focused() is { Shell: false } now && (now.Id != before?.Id || now.Title != before.Title);
            // A program that is open already may show it in the window it has, on another workspace, and leave that out of sight.
            var name = Path.GetFileNameWithoutExtension(Path.TrimEndingDirectorySeparator(path));
            WindowInfo? Showing() => name.Length == 0 ? null : desktop.Windows.All().FirstOrDefault(w => w.Title.Contains(name, StringComparison.OrdinalIgnoreCase) && offLimits.Reason(w) is null);
            await UntilAsync(() => Came() || (Showing() is { } there && !open.Any(w => w.Id == there.Id && w.Title == there.Title)), OpensWithin, token);
            if (!await UntilAsync(Came, ComesForwardWithin, token) && Showing() is { } hidden && hidden.Id != desktop.Windows.Focused()?.Id)
            {
                pass.Check();
                desktop.Windows.Bring(hidden);
                await UntilAsync(() => desktop.Windows.Focused()?.Id == hidden.Id, ComesForwardWithin, token);
            }
        }, new Vain($"open {text}", " It has shown no window yet: wait for it before opening it again."));

    /// <summary>Shows a web address: in the tab that has it open, or in a new one.</summary>
    public Task<ToolOutcome> OpenAddressAsync(CallMeta call, string address, CancellationToken cancellationToken)
    {
        var there = false;
        return ActAsync(call, "Opened it in the browser.", cancellationToken, async (pass, token) =>
        {
            var full = address.Contains("://", StringComparison.Ordinal) ? address : "https://" + address;
            if (!Uri.TryCreate(full, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") || uri.Host.Length == 0)
                throw new NotDone($"'{address}' is not a web address.");
            there = await ToItsTabAsync(pass, uri, token);
            if (there)
                return;
            var before = desktop.Windows.Focused();
            pass.Check();
            if (!await Task.Run(() => desktop.Programs.OpenAddress(uri), token))
                throw new NotDone("This computer has nothing set to open web addresses with. Open a browser with open_app and type the address there.");
            await UntilAsync(() => desktop.Windows.Focused() is { Shell: false } now && (now.Id != before?.Id || now.Title != before.Title), OpensWithin, token);
        }, new Vain($"open {address}", " The browser has not shown it yet: wait for it before opening it again."),
            came: _ => there ? "It was open in a tab already, which is in front now." : null, page: true, unseen: () => there);
    }

    // Brings the tab to the front that has an address open; false when no browser has one.
    private async Task<bool> ToItsTabAsync(EmergencyStop.Pass pass, Uri address, CancellationToken token)
    {
        var browsers = desktop.Windows.All().Where(w => TabSearch.Of(w.Program) is not null && offLimits.Reason(w) is null)
            .DistinctBy(w => w.Program, StringComparer.OrdinalIgnoreCase).ToList();
        foreach (var browser in browsers)
        {
            // One that is minimized says nothing of itself.
            if (!browser.Minimized && !HasBar(await SaysAsync(browser)))
                continue;
            if (browser.Id != desktop.Windows.Focused()?.Id)
            {
                pass.Check();
                desktop.Windows.Bring(browser);
                // The address opens all the same where the system keeps another window in front.
                if (!await UntilAsync(() => desktop.Windows.Focused()?.Id == browser.Id, ComesForwardWithin, token))
                    continue;
            }

            var before = await SaysAsync(browser);
            if (before.Any(c => IsBar(c) && TabSearch.Shows(c.Value, address)))
                return true;
            if (HasBar(before) && await SearchTabsAsync(pass, browser, TabSearch.Of(browser.Program)!, address, before, token))
                return true;
        }

        return false;

        async Task<IReadOnlyList<ControlInfo>> SaysAsync(WindowInfo window) =>
            await Task.Run(() => desktop.Names?.Controls(window) ?? [], CancellationToken.None).WaitAsync(token);
    }

    private static bool IsBar(ControlInfo control) => control is { Kind: ControlKind.Field or ControlKind.Choice, Value: not null, Dialog: null };

    private static bool HasBar(IReadOnlyList<ControlInfo> controls) => controls.Any(IsBar);

    private async Task<bool> SearchTabsAsync(EmergencyStop.Pass pass, WindowInfo browser, TabSearch search, Uri address, IReadOnlyList<ControlInfo> before, CancellationToken token)
    {
        await HandsOffAsync("nothing was opened", token);
        var wanted = TabSearch.Short(address.AbsoluteUri);
        await ChordAsync(pass, ["ctrl", "l"], token);
        await WriteAsync(search.Words);
        if (search.Tab)
            await ChordAsync(pass, ["tab"], token);
        await WriteAsync(wanted);

        // The list follows the typing: it is believed once it says the same twice.
        var known = before.Where(c => c.Kind == ControlKind.Item).Select(c => c.Name).ToHashSet(StringComparer.Ordinal);
        List<string>? last = null;
        var found = false;
        for (var until = clock.GetUtcNow() + TabsFoundWithin; !found && clock.GetUtcNow() < until;)
        {
            await Task.Delay(Poll, clock, token);
            List<string> now = [.. (await Controls()).Where(c => c.Kind == ControlKind.Item && !known.Contains(c.Name)
                && (!search.NamesAddress || c.Name.Contains(wanted, StringComparison.OrdinalIgnoreCase))).Select(c => c.Name)];
            found = now.Count > 0 && last is not null && now.SequenceEqual(last);
            last = now;
        }

        if (found)
        {
            await ChordAsync(pass, ["down"], token);
            await ChordAsync(pass, ["enter"], token);
            for (var until = clock.GetUtcNow() + ComesForwardWithin; clock.GetUtcNow() < until;)
            {
                // The list is gone once a tab was chosen. The keyboard says nothing: a tab that was left from its address bar has it there again.
                var now = await Controls();
                if (!now.Any(c => c.Kind == ControlKind.Item && last!.Contains(c.Name)) && now.Any(c => IsBar(c) && TabSearch.Shows(c.Value, address)))
                    return true;
                await Task.Delay(Poll, clock, token);
            }

            return false;
        }

        // Once for the list and once for what was typed.
        await ChordAsync(pass, ["escape"], token);
        await ChordAsync(pass, ["escape"], token);
        return false;

        async Task<IReadOnlyList<ControlInfo>> Controls() => await Task.Run(() => desktop.Names?.Controls(browser) ?? [], CancellationToken.None).WaitAsync(token);

        async Task WriteAsync(string text)
        {
            foreach (var rune in text.EnumerateRunes())
            {
                pass.Do(() =>
                {
                    if (desktop.Windows.Focused()?.Id != browser.Id)
                        throw new NotDone("The focus left the browser, so the address was not opened.", look: true);
                    desktop.Hands.Type(rune);
                });
                await Task.Delay(BetweenCharacters, clock, token);
            }
        }
    }

    // ---- what plays ----------------------------------------------------------------------------

    /// <summary>
    /// Has the program that plays something pause it, go on with it or skip to the next or the one before, without its window. It is answered once the
    /// program says that it did, and in words: there is nothing to see.
    /// </summary>
    public Task<ToolOutcome> MediaAsync(CallMeta call, string action, string? program, CancellationToken cancellationToken) =>
        RunAsync(call, cancellationToken, async (pass, token) =>
        {
            var act = action.Trim().ToLowerInvariant() switch
            {
                "play" or "resume" or "continue" => MediaActs.Play,
                "pause" or "stop" => MediaActs.Pause,
                "next" or "skip" => MediaActs.Next,
                "previous" or "back" => MediaActs.Previous,
                _ => throw new NotDone($"The action is play, pause, next or previous, not '{action}'."),
            };
            var all = await Task.Run(desktop.Media!.Now, token);
            if (Playing.For(act, program, all) is not { } it)
                throw new NotDone(all.Count == 0
                    ? "Nothing on this computer plays or is paused, so there is nothing to control. Open what the person wants to hear or see and start it there."
                    : $"'{program}' plays nothing. {Playing.Told(all)}");
            if (offLimits.ReasonToOpen(it.Program) is { } reason)
                throw new NotDone(reason);
            if (act == MediaActs.Pause && !it.Plays)
                return ToolOutcome.Text($"Nothing plays{(string.IsNullOrWhiteSpace(program) ? "" : $" in {it.Program}")}: {it.Called} is paused already.");
            if (act == MediaActs.Play && it.Plays)
                return ToolOutcome.Text($"{it.Called} plays already, in {it.Program}.");
            pass.Check();
            if (!await Task.Run(() => desktop.Media!.Ask(it, act), token))
                throw new NotDone($"{it.Program} does not take that now. {it.Called} is {(it.Plays ? "playing" : "paused")} there: use its own buttons.");
            var now = it;
            var until = clock.GetUtcNow() + PlaysWithin;
            while (!Done() && clock.GetUtcNow() < until)
            {
                await Task.Delay(TimeSpan.FromMilliseconds(50), clock, token);
                now = (await Task.Run(desktop.Media!.Now, token)).FirstOrDefault(p => p.Source == it.Source && p.Number == it.Number) ?? now;
            }

            return ToolOutcome.Text(Done()
                ? act == MediaActs.Pause ? $"Paused {now.Called}, in {now.Program}." : $"{(now.Plays ? "Now playing" : "Now paused at")} {now.Called}, in {now.Program}."
                : act == MediaActs.Previous && now.Plays ? $"Went back, and {now.Called} plays, in {now.Program}: from its beginning, when it had begun already. Once more goes to the one before."
                : $"Asked {it.Program} for it, and it still says that {now.Called} is {(now.Plays ? "playing" : "paused")}. Look at its window to see why.");

            // A song that is skipped to its own beginning is the same one still.
            bool Done() => act switch
            {
                MediaActs.Play => now.Plays,
                MediaActs.Pause => !now.Plays,
                _ => (now.Title, now.Artist) != (it.Title, it.Artist) && now.Title.Length > 0,
            };
        });

    public Task<ToolOutcome> WaitAsync(CallMeta call, int seconds, CancellationToken cancellationToken) =>
        ActAsync(call, seconds > MostWait ? $"Waited {MostWait} seconds, the most one call waits." : "Waited.", cancellationToken,
            (_, token) => Task.Delay(TimeSpan.FromSeconds(Math.Clamp(seconds, 1, MostWait)), clock, token));

    // ---- how a call runs -----------------------------------------------------------------------

    /// <summary>How long the person's hands have to be still before something is done that they did not ask for just now.</summary>
    internal static readonly TimeSpan StillFor = TimeSpan.FromSeconds(4);

    // Within the time a call has.
    private static readonly TimeSpan MostPatience = TimeSpan.FromSeconds(40);

    private async Task<bool> LeftAloneAsync(CancellationToken cancellationToken)
    {
        for (var until = clock.GetUtcNow() + MostPatience; ; await Task.Delay(TimeSpan.FromMilliseconds(250), clock, cancellationToken))
        {
            if (desktop.Hands.Still() >= StillFor)
                return true;
            if (clock.GetUtcNow() >= until)
                return false;
        }
    }

    // One call at a time, past the emergency stop. The stop's own words end the turn; anything else not done is the model's to read.
    private async Task<ToolOutcome> RunAsync(
        CallMeta call, CancellationToken cancellationToken, Func<EmergencyStop.Pass, CancellationToken, Task<ToolOutcome>> tool)
    {
        await _one.WaitAsync(cancellationToken);
        try
        {
            var pass = stop.Enter(call.TurnStartedAt, call.Attended, call.AskedAt);
            using var either = CancellationTokenSource.CreateLinkedTokenSource(pass.Stopped, cancellationToken);
            // Nobody told it to begin just now, and two would type at once.
            if (!call.Attended && _turn != call.TurnId && !await LeftAloneAsync(either.Token))
                return ToolOutcome.Error("The person is using the mouse or the keyboard, so nothing was done yet. Call the same tool again: it waits until they stop.");
            if (clock.GetUtcNow() - _answered >= OneStep)
                _unread = false;
            if (_turn != call.TurnId)
            {
                Choices();
                _told.Clear();
                _unsent = null;
            }

            if (_turn != call.TurnId)
                (_stirs, _turn, _view, _didNothing, _selected, _moving, _clicked, _typed, _known, _closed, _spared, _captured, _cut, _newest, _persons, _where, _beside, _pasted)
                    = (null, call.TurnId, null, null, null, null, null, null, null, false, false, null, false, null, null, false, false, false);
            if (!_unread)
                _read = _view?.Window?.Id;
            work.On(call.TurnId, MonitorOf(desktop.Windows.Focused()));
            try
            {
                var outcome = await DoneOrToldAsync(pass, either.Token);
                pass.Check();
                return outcome;
            }
            catch (OperationCanceledException) when (pass.Stopped.IsCancellationRequested)
            {
                pass.Check();
                throw;
            }
        }
        catch (StoppedException stopped)
        {
            return ToolOutcome.Refusal(stopped.Message).Terminating();
        }
        finally
        {
            _answered = clock.GetUtcNow();
            _one.Release();
        }

        // The look that comes with a refusal is cut by the stop as the action is.
        async Task<ToolOutcome> DoneOrToldAsync(EmergencyStop.Pass pass, CancellationToken token)
        {
            try
            {
                return await tool(pass, token);
            }
            catch (NotDone not)
            {
                return not.Look ? await LookAsync(token, before: not.Message) : ToolOutcome.Error(not.Message);
            }
        }
    }

    // An action, then what the screen shows once it is still. A screen the action left as it was is said in words alone.
    private Task<ToolOutcome> ActAsync(CallMeta call, string done, CancellationToken cancellationToken, Func<EmergencyStop.Pass, CancellationToken, Task> act, Vain? vain = null,
        Func<OnScreen, string?>? came = null, bool page = false, bool types = false, string? window = null, Func<bool>? unseen = null,
        Func<bool>? selects = null, Func<bool>? copies = null) =>
        RunAsync(call, cancellationToken, async (pass, token) =>
        {
            // A small model makes a call that did nothing again and again until something stops it.
            if (vain is not null && vain.What == _didNothing)
                throw new NotDone($"You did exactly this a moment ago and it changed nothing, so it was not done again.{vain.Hint}");
            _didNothing = null;
            (_left, _touched, _little) = (_touched, default, false);
            (_scrolled, _scrolledBefore) = (null, _scrolled);
            (_selected, _selectedBefore) = (null, _selected);
            if (!types)
                (_clicked, _typed) = (null, null);
            _before = _view is { } seen ? PassedOver(seen.Window?.Id, seen.Area) : null;
            if (_known is null)
            {
                _known = _computer.Now();
                _computer.Passed();
            }

            _stirs = Stirring();
            _brought = false;
            (_went, _changes) = (null, Board?.Changes ?? 0);
            var brought = string.IsNullOrWhiteSpace(window) ? null : await ToFrontAsync(pass, window, token);
            try
            {
                await act(pass, token);
            }
            catch (NotDone not) when (brought is not null && !not.Look)
            {
                throw new NotDone($"{Named(brought)} is in front now. {not.Message}", look: true);
            }

            var still = await SettleAsync(token);
            // A button lights up under the pointer long before its program answers, so that alone is waited past as nothing is.
            if (Changed(butTheTouch: true) == 0 && !SaysElse(await NamesAsync(token)) && !Loads() && await UntilAsync(() => Changed(butTheTouch: true) != 0 || Loads(), AnswersWithin, token))
                still = await SettleAsync(token);
            var held = _newest?.Text;
            if (await WentInAsync(selects?.Invoke() == true, copies?.Invoke() == true, token) is { } went)
            {
                var (was, so) = (came, done);
                came = n => $"{was?.Invoke(n) ?? so} {went}";
                // A letter more that is selected is too small to see, and is what was asked for.
                if (_newest?.Text is { } holds && holds != held)
                    vain = null;
            }

            if (brought is not null)
            {
                // The model has not seen this window, so it is shown whatever came of the action.
                var nothing = Changed() == 0 && !SaysElse(await NamesAsync(token)) && !Loads();
                if (nothing)
                    _didNothing = vain?.What;
                return await LookAsync(token, came: n => $"{Named(brought)} was brought to the front. {came?.Invoke(n) ?? done}{(nothing ? " Nothing in it changed." : "")}", page: page, still: still, unsaved: brought.Unsaved);
            }

            if (Changed() == 0 && await NamesAsync(token) is var names && !SaysElse(names) && !Loads())
            {
                var same = came?.Invoke(names);
                if (unseen?.Invoke() == true)
                    return ToolOutcome.Text($"{same ?? done} The window in front did not change.");
                // Something did come of it, where the picture does not show it.
                if (Since() is { Length: > 0 } elsewhere)
                    return ToolOutcome.Text($"{same ?? done} {elsewhere} The window in front did not change.");
                _didNothing = vain?.What;
                var what = Already is null ? "The screen did not change." : "Nothing changed but the part that was moving already.";
                return ToolOutcome.Text($"{same ?? done} {what}{vain?.Hint}");
            }

            _little = _view is { } old && Changed() < old.Seen.Cells / 50;
            return await LookAsync(token, before: done, came: came, page: page, still: still);
        });

    // Brings the window that an action is for to the front, and takes it for the one the model is on: it named it, so nothing it says is
    // about another. Null when it is in front already.
    private async Task<WindowInfo?> ToFrontAsync(EmergencyStop.Pass pass, string title, CancellationToken token)
    {
        var target = Find(title, orFront: true);
        if (target.Id == desktop.Windows.Focused()?.Id)
            return null;
        Allowed(target);
        await BringAsync(pass, target, token);
        (_moving, _before, _selectedBefore) = (null, null, null);
        await SettleAsync(token);
        var (names, _) = await SaidAsync(page: false, token);
        var (area, window) = Showing(null);
        _view = new View(area, window, desktop.Screen.Glance(area), names, window is null ? [] : pages.Dialogs(window.Id));
        (_unread, _read, _brought) = (false, window?.Id, true);
        return target;
    }

    private async Task BringAsync(EmergencyStop.Pass pass, WindowInfo target, CancellationToken token)
    {
        pass.Check();
        desktop.Windows.Bring(target);
        if (!await UntilAsync(() => desktop.Windows.Focused()?.Id == target.Id, ComesForwardWithin, token))
            throw new NotDone($"The system did not bring {Named(target)} to the front. Click it instead, if look_at_monitor shows it.");
    }

    // What opened and closed since the model was told what is open, and is told now.
    private string Since()
    {
        var now = _computer.Now();
        var since = _known is null ? "" : now.Since(_known, _computer.Passed());
        _known = now;
        return since;
    }

    // How many cells changed since the picture the model has, zero for a caret's few. It is told against that picture and not against
    // the moment before the action: a program that was slow to answer the last one is seen now.
    private int Changed(bool butTheTouch = false)
    {
        if (_view is not { } view || AreaOf(desktop.Windows.Focused(), view) != view.Area)
            return int.MaxValue;
        var now = desktop.Screen.Glance(view.Area);
        var touched = Cells(now, _touched, view.Area);
        // What is done to a video itself is never taken for nothing.
        var over = Already is { } moving && !touched.Overlaps(moving) ? moving : [];
        if (butTheTouch)
            over = [.. over, .. touched, .. Cells(now, _left, view.Area), .. Stirred(view.Window?.Id, view.Area) ?? []];
        var changed = now.CellsFrom(view.Seen).Count(c => !over.Contains(c));
        return changed < Frame.CellsThatCount ? 0 : changed;
    }

    // Whether the window names something else than it did to the model: a count that went up by one is too small to see.
    private bool SaysElse(OnScreen names) => _view is { Names: { } before } && names.List() != before.List();

    // Whether the page in front is on its way, and worth waiting for.
    private bool Loads()
    {
        if (desktop.Windows.Focused() is not { } front)
            return false;
        var loads = pages.IsLoading(front.Id);
        if (!loads && _endless == front.Id)
            _endless = null;
        return loads && _endless != front.Id;
    }

    // What the screen shows otherwise than the model's picture before anything was done: a video, a progress bar. A screen that is another one
    // altogether says nothing of the kind.
    private Moving? Stirring()
    {
        if (_view is not { } view || AreaOf(desktop.Windows.Focused(), view) != view.Area)
            return null;
        var now = desktop.Screen.Glance(view.Area);
        // Fewer are a caret that blinks.
        if (!now.DiffersFrom(view.Seen))
            return null;
        var cells = now.CellsAround(now.CellsFrom(view.Seen), 2);
        return cells.Count <= now.Cells / 2 ? new Moving(view.Window?.Id, view.Area, cells) : null;
    }

    // What a look for changes passes over: what goes on by itself, and the rim of a menu, where a hair of what is behind it shows, and its shadow.
    private HashSet<int> Aside(Frame frame, nint? window, Area area)
    {
        const int thin = 12 * 16;
        HashSet<int> aside = [.. PassedOver(window, area) ?? [], .. Stirred(window, area) ?? []];
        if (_menu?.Area == area)
        {
            var rim = Math.Min(area.Width, area.Height) < thin ? 16 : 32;
            var within = frame.CellsIn(new Area(rim, rim, area.Width - 2 * rim, area.Height - 2 * rim)).ToHashSet();
            aside.UnionWith(Enumerable.Range(0, frame.Cells).Where(c => !within.Contains(c)));
        }

        return aside;
    }

    private HashSet<int>? Stirred(nint? window, Area area) => _stirs is { } stirs && stirs.Window == window && stirs.Area == area ? stirs.Cells : null;

    // What moved before the action and has not come to rest since.
    private HashSet<int>? Already => _moving is null ? null : _before;

    // The cells of a part of the desktop on a picture of an area, with the edge a button's light may have.
    private static HashSet<int> Cells(Frame frame, Area part, Area area) =>
        part.IsEmpty ? [] : [.. frame.CellsIn(part with { X = part.X - area.X, Y = part.Y - area.Y }, around: 1)];

    private HashSet<int>? PassedOver(nint? window, Area area) => _moving is { } moving && moving.Window == window && moving.Area == area ? moving.Cells : null;

    // Waits until the screen is still, but for what never is. False when it was not within the time: what moved throughout is passed
    // over from then on.
    private async Task<bool> SettleAsync(CancellationToken cancellationToken)
    {
        await Task.Delay(Poll, clock, cancellationToken);
        var until = clock.GetUtcNow() + SettleAtMost;
        var (area, window) = Showing(null);
        var last = desktop.Screen.Glance(area);
        var moved = new Dictionary<int, int>();
        var looks = 0;
        _menuSaid = null;
        var at = clock.GetUtcNow();
        while (clock.GetUtcNow() < until)
        {
            // From look to look, and a look takes a while itself.
            var rest = Poll - (clock.GetUtcNow() - at);
            await Task.Delay(rest > Breath ? rest : Breath, clock, cancellationToken);
            // Which menu is open decides what is looked at, and what is behind one is not waited for.
            if (desktop.Windows.Signals is { } signals && signals.Menus != _menusRead)
                _menuSaid = await NamesAsync(cancellationToken) is { Behind: not null } said ? said : null;
            var (now, front) = Showing(null);
            at = clock.GetUtcNow();
            var next = desktop.Screen.Glance(now);
            if (now == area && front?.Id == window?.Id)
            {
                var over = PassedOver(window?.Id, area);
                var stirred = Stirred(window?.Id, area);
                var aside = Aside(next, window?.Id, area);
                var (others, strays) = (0, new List<int>());
                foreach (var cell in next.CellsFrom(last))
                {
                    moved[cell] = moved.GetValueOrDefault(cell) + 1;
                    if (aside.Contains(cell))
                        continue;
                    others++;
                    strays.Add(cell);
                }

                if (others < Frame.CellsThatCount)
                {
                    // A video that ended moves no more, and what shows in its place counts.
                    if (over is not null && !moved.Keys.Any(over.Contains))
                        _moving = null;
                    // What moved before the action and moves still is what goes on by itself.
                    if (stirred is not null && moved.Keys.Any(stirred.Contains))
                        _moving = new Moving(window?.Id, area, [.. stirred, .. PassedOver(window?.Id, area) ?? []]);
                    return true;
                }

                // What has not rested by now is no window on its way to its place. Where nothing but that moves, the rest is still.
                if (++looks >= TellsApart && Restless() is { } restless && strays.Count(c => !restless.Cells.Contains(c)) < Frame.CellsThatCount)
                {
                    _moving = restless;
                    return true;
                }
            }
            else
            {
                moved.Clear();
                looks = 0;
            }

            (area, window, last) = (now, front, next);
        }

        _moving = Restless();
        return false;

        // What moves in one place now moves beside it next, so its neighbours belong to it. A stream may take most of its window; a film that fills
        // it is no part of it.
        Moving? Restless()
        {
            const int often = 3, around = 2, tenths = 9;
            var cells = last.CellsAround(moved.Where(m => m.Value >= often).Select(m => m.Key), around);
            cells.UnionWith(PassedOver(window?.Id, area) ?? []);
            return cells.Count > 0 && cells.Count * 10 <= last.Cells * tenths ? new Moving(window?.Id, area, cells) : null;
        }
    }

    private async Task<bool> UntilAsync(Func<bool> holds, TimeSpan atMost, CancellationToken cancellationToken)
    {
        var until = clock.GetUtcNow() + atMost;
        while (true)
        {
            // The system says when a window comes or goes, and it is looked at then. What it says nothing of is looked for all the same.
            var told = desktop.Windows.Signals?.Next;
            if (holds())
                return true;
            if (clock.GetUtcNow() >= until)
                return false;
            var poll = Task.Delay(Poll, clock, cancellationToken);
            await (told is null ? poll : Task.WhenAny(told, poll));
            cancellationToken.ThrowIfCancellationRequested();
        }
    }

    // ---- what is shown -------------------------------------------------------------------------

    private async Task<ToolOutcome> LookAsync(CancellationToken cancellationToken, MonitorInfo? monitor = null, string? before = null, Func<OnScreen, string?>? came = null,
        bool page = false, bool still = true, bool unsaved = false)
    {
        const int most = 3;
        Area area;
        WindowInfo? window;
        Frame shown, seen;
        OnScreen names;
        for (var taken = 1; ; taken++)
        {
            (area, window) = Showing(monitor);
            (shown, seen) = desktop.Screen.Look(area);
            // A monitor asked for shows more windows than the one that is named.
            (names, var waited) = monitor is null ? await SaidAsync(page, cancellationToken) : (OnScreen.Nothing, false);
            // What was drawn while the page was loading is not what it came to, whatever still moves on it.
            if (waited && taken < most)
            {
                still = await SettleAsync(cancellationToken);
                continue;
            }

            // A program answers with its names once it has the time, and may have drawn something else until then: the picture and the
            // names are taken anew until they are of one screen.
            if (monitor is not null || !still || taken == most || !Moved())
                break;
            still = await SettleAsync(cancellationToken);

            bool Moved()
            {
                var (now, front) = Showing(null);
                return now != area || front?.Id != window?.Id || desktop.Screen.Glance(area) is var again && again.DiffersFrom(seen, Aside(again, window?.Id, area));
            }
        }

        // Told as the window comes, and not after every key typed in it: a person who asked for a line did not ask to save.
        unsaved |= window is { Unsaved: true } && _view?.Window?.Id != window.Id;
        _view = new View(area, window, seen, monitor is null ? names : null, window is null ? [] : pages.Dialogs(window.Id));
        _unread = true;
        var focused = window ?? desktop.Windows.Focused();
        // One request to close a window is taken for the next one too, as another comes to the front.
        var uncovered = window is not null && _known is { Front: { } last } known && last.Id != window.Id
            && known.Windows.Any(w => w.Id == window.Id) && desktop.Windows.All().All(w => w.Id != last.Id || w.Minimized);
        var what = window is not null && names.Behind is not null
            ? $"The picture shows the menu that is open in {Named(window)}, and nothing else of the window."
            : window is not null
            ? $"The picture shows the window {(uncovered ? "that was behind it" : "in front")}, {Named(window)}.{(unsaved ? " The * before its title says that what was written there is not saved yet." : "")}"
            : $"The picture shows the whole of monitor {MonitorAt(area).Number}." + (focused is { Shell: false } ? $" In front is {Named(focused)}." : " No window is in front.");
        var picture = shown.FitIn(settings.Picture.Width, settings.Picture.Height).PngWithin(Frame.MostBytes);
        before = came?.Invoke(names) ?? before;
        if (Since() is { Length: > 0 } changes)
            before = before is null ? changes : $"{before} {changes}";
        if (window is not null)
            before = Waits(window) is { } waits ? $"{before}{(before is null ? "" : " ")}{waits}" : before;
        var forGood = monitor is null && window is not null && await Task.Run(() => desktop.Bin?.AsksToDeleteForGood(window) == true, cancellationToken);
        // Once a turn for each kind of window, as it is first shown. The notes speak of the assistant's clipboard, so they are for where it has one.
        var howTo = Board is not null && window is not null && names.Behind is null && HowTo.For(window, names) is { } note && _told.Add(note) ? HowTo.Told(note) : "";
        return ToolOutcome.Text((before is null ? "" : before + " ") + what + names.List(Board is null ? "" : WholePage) + (names is { HasPage: true, Dialogs.Count: > 0 } ? CookiesRefused : "") + (forGood ? "\nWindows asks here whether to delete for good." + ForGood : "") + howTo).WithPicture(picture, "image/png");
    }

    // The instructions say it too, and a small model that reads them pages earlier accepts all the same.
    private const string CookiesRefused =
        "\nIf that dialog asks about cookies, do not accept them: click what refuses them or keeps to the necessary ones, and where nothing says so, open its settings and refuse there.";

    // What is on the screen, once it says so. A browser answers the first question it is ever asked with its own buttons alone, and the
    // next with its page; a window whose next page is on its way names next to nothing. Says too whether a page was waited for that was
    // loading.
    private async Task<(OnScreen Names, bool Waited)> SaidAsync(bool page, CancellationToken cancellationToken)
    {
        const int many = 12, share = 3;
        var (start, waited) = (clock.GetUtcNow(), false);
        // A program shows its window before it can say what stands in it. A game never says so, and is waited for this once.
        var met = desktop.Windows.Focused() is { } it && _asked.Contains(it.Id);
        while (true)
        {
            var names = _menuSaid is { } menu && desktop.Windows.Signals?.Menus == _menusRead ? menu : await NamesAsync(cancellationToken);
            _menuSaid = null;
            var first = !names.IsEmpty && desktop.Windows.Focused() is { } front && _asked.Add(front.Id);
            // A menu names less than the window it is open in, and nothing is missing then.
            var emptied = names.Behind is null && _view is { Names: { Behind: null } before } view && view.Window?.Id == desktop.Windows.Focused()?.Id
                && ((before.Count >= many && names.Count * share < before.Count) || (before.HasPage && !names.HasPage));
            // A system that names nothing names no page either.
            _named |= !names.IsEmpty;
            var coming = first || emptied || (names.IsEmpty && _named && !met && desktop.Windows.Focused() is { Shell: false }) || names.HasEmptyPage || (page && !names.IsEmpty && !names.HasPage && names.Behind is null);
            var loads = Loads();
            if (clock.GetUtcNow() - start is var past && (loads ? past >= LoadsWithin : !coming || past >= NamedWithin))
            {
                if (loads)
                    _endless = desktop.Windows.Focused()?.Id;
                if (desktop.Windows.Focused() is { } asked)
                    _asked.Add(asked.Id);
                return (names, waited);
            }

            waited |= loads;
            await Task.Delay(Poll, clock, cancellationToken);
        }
    }

    // What the window in front, or the empty desktop, says stands in it. A window that is off limits is asked nothing.
    private async Task<OnScreen> NamesAsync(CancellationToken cancellationToken)
    {
        // Counted before they are read: one that opens meanwhile is read next.
        var menus = desktop.Windows.Signals?.Menus ?? 0;
        if (desktop.Windows.Focused() is not { Minimized: false } front || offLimits.Reason(front) is not null)
        {
            (_menu, _menusRead) = (null, menus);
            return OnScreen.Nothing;
        }

        var controls = WithoutClosed(front, await Task.Run(() => desktop.Names?.Controls(front) ?? [], CancellationToken.None).WaitAsync(cancellationToken));
        var open = OpenMenus(front, controls, menus);
        (_menu, _menusRead) = (null, menus);
        var names = OnScreen.Of(controls, Showing(null).Area);
        pages.Read(front.Id, names.Loading, names.Dialogs);
        if (open.Count == 0)
            return names;
        List<ControlInfo> these = [.. controls.Where(c => c.Menu is { } menu && open.Contains(menu.Area))];
        var area = these.Aggregate(default(Area), (all, c) => all.Around(c.Menu!.Area).Around(c.Area)).Within(MonitorOf(front).Bounds);
        if (area.Width < Least.Width || area.Height < Least.Height)
            return names;
        _menu = new OpenMenu(front.Id, area);
        return OnScreen.Of(these, area, behind: names);
    }

    // Firefox names what stood in a menu of its own long after the menu is closed. The menu's window is gone then, which tells.
    private IReadOnlyList<ControlInfo> WithoutClosed(WindowInfo front, IReadOnlyList<ControlInfo> controls)
    {
        const int many = 500;
        if (_dropped.Window != front.Id || _dropped.Things.Count > many)
            _dropped = (front.Id, []);
        _dropped.Things.UnionWith(controls.Where(c => c.Menu is { Apart: true }).Select(c => (c.Name, c.Area)));
        return _dropped.Things.Count == 0 ? controls : [.. controls.Where(c => c.Menu is { Apart: true } || !_dropped.Things.Contains((c.Name, c.Area)))];
    }

    // What stood in the menus of a window that had a window of their own.
    private (nint Window, HashSet<(string Name, Area Area)> Things) _dropped = (0, []);

    // The menus that are open in front of a window. One with a window of its own is there only while it is open. A page may have one that always
    // stands there, so of a page's own it is one that was not there before, and that its browser told of as it opened.
    private HashSet<Area> OpenMenus(WindowInfo front, IReadOnlyList<ControlInfo> controls, int told)
    {
        const int share = 3;
        var all = controls.Select(c => c.Menu).OfType<MenuInfo>().Distinct().ToList();
        var open = all.Where(m => m.Apart).Select(m => m.Area).ToHashSet();
        var within = all.Where(m => !m.Apart).Select(m => m.Area).ToHashSet();
        var met = _standing.Window == front.Id;
        if (!met || told == _menusRead)
        {
            // Nothing opened since: what is new has moved with its page, and what was open and is there still is open.
            var still = met ? within.Where(m => _within.Contains(m)).ToHashSet() : [];
            open.UnionWith(still);
            (_standing, _within) = ((front.Id, [.. within.Except(still)]), still);
            return open;
        }

        _within = [.. within.Where(m => !_standing.Menus.Contains(m) && (long)m.Width * m.Height * share <= (long)front.Bounds.Width * front.Bounds.Height)];
        _standing = (front.Id, [.. within.Except(_within)]);
        open.UnionWith(_within);
        return open;
    }

    // Those of a page's own that were open when it was last read.
    private HashSet<Area> _within = [];

    // The least a picture shows: anything smaller is a stump of a window.
    private static readonly (int Width, int Height) Least = (64, 48);

    // The menu that is open in the window in front; else that window with what drops down from it, on the monitor it stands on; that whole monitor
    // when no window is in front, or the one asked for.
    private (Area Area, WindowInfo? Window) Showing(MonitorInfo? monitor)
    {
        if (monitor is not null)
            return (monitor.Bounds, null);
        var focused = desktop.Windows.Focused();
        var on = MonitorOf(focused).Bounds;
        if (focused is null or { Shell: true } or { Minimized: true })
            return (on, null);
        if (_menu is { } menu && menu.Window == focused.Id)
            return (menu.Area, focused);
        var area = desktop.Windows.Popups(focused).Aggregate(focused.Bounds, (all, popup) => all.Around(popup)).Within(on);
        return area.Width < Least.Width || area.Height < Least.Height ? (on, null) : (area, focused);
    }

    // The part the model would be shown now, seen as it saw view: a whole monitor stays that monitor.
    private Area AreaOf(WindowInfo? focused, View view) =>
        view.Window is null ? view.Area : focused?.Id == view.Window.Id ? Showing(null).Area : default;

    private MonitorInfo MonitorOf(WindowInfo? window) => MonitorAt(window?.Bounds ?? default);

    private MonitorInfo MonitorAt(Area area)
    {
        var monitors = desktop.Screen.Monitors();
        var (x, y) = (area.X + area.Width / 2, area.Y + area.Height / 2);
        return (area.IsEmpty ? null : monitors.FirstOrDefault(m => m.Bounds.Contains(x, y))) ?? monitors.FirstOrDefault(m => m.Primary) ?? monitors[0];
    }

    // ---- what is allowed -----------------------------------------------------------------------

    // The part of the desktop a box on the newest picture covers.
    private Area Boxed(int[]? box)
    {
        if (box is not [var top, var left, var bottom, var right] || _view is not { Area: var area })
            return default;
        var (x, y) = (area.X + left * area.Width / Scale, area.Y + top * area.Height / Scale);
        return new Area(x, y, (right - left) * area.Width / Scale + 1, (bottom - top) * area.Height / Scale + 1);
    }

    private (int X, int Y) Point(int[] box) => box is [var top, var left, var bottom, var right]
        ? Point((left + right) / 2, (top + bottom) / 2)
        : throw new NotDone("The box was not four numbers, so nothing was done. Give it as [y1, x1, y2, x2]: its top, left, bottom and right on the newest picture, each from 0 to 1000.");

    private (int X, int Y) Point(int x, int y)
    {
        if (_view is not { } view)
            throw new NotDone("You have not seen the screen in this turn, so there is nothing to point at yet. Look at the picture, then point.", look: true);
        if (_unread)
            throw new NotDone("That point was read before the last action, and the screen has changed since. Read the point on the newest picture, one action at a time.");
        if (x is < 0 or > Scale || y is < 0 or > Scale)
            throw new NotDone($"A point runs from 0 to {Scale} across and down the newest picture; {x}, {y} is outside it.");
        if (AreaOf(desktop.Windows.Focused(), view) != view.Area)
            throw new NotDone("The window in front is not where or what it was in your picture, so nothing was done.", look: true);
        return (view.Area.X + Math.Min(view.Area.Width - 1, x * view.Area.Width / Scale), view.Area.Y + Math.Min(view.Area.Height - 1, y * view.Area.Height / Scale));
    }

    // The window in front, when it may be used.
    private WindowInfo? Front()
    {
        var focused = desktop.Windows.Focused();
        Allowed(focused);
        return focused;
    }

    // What the person chose since the last turn holds from this one on.
    private void Choices()
    {
        try
        {
            offLimits.Refresh();
        }
        catch (FormatException ex)
        {
            Console.Error.WriteLine(ex.Message);
        }
    }

    private void Allowed(WindowInfo? window)
    {
        if (offLimits.Reason(window) is { } reason)
            throw new NotDone(reason);
        // The keyboard is heard by the window in front, whatever is clicked: with an administrator's window there, the stop is not.
        if (desktop.Windows.Focused() is { Elevated: true } front && front.Id != window?.Id && offLimits.Reason(front) is { } deaf)
            throw new NotDone(deaf);
    }

    public void Dispose()
    {
        _computer.Dispose();
        _one.Dispose();
    }
}
