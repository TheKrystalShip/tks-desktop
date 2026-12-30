using TheKrystalShip.Agent.Mcp;
using TheKrystalShip.Desktop.Notices;
using TheKrystalShip.Desktop.Screen;
using TheKrystalShip.Desktop.Stop;

namespace TheKrystalShip.Desktop.Tools;

/// <summary>
/// Answering somebody who wrote. The model says whom and what, and all the rest is done here: something is sent only in the chat that is known to be the one the
/// message came from, and is called sent only once it stands there.
/// </summary>
public sealed partial class Operator
{
    private static readonly TimeSpan NoticesOpenWithin = TimeSpan.FromMilliseconds(2500);
    private static readonly TimeSpan ChatOpensWithin = TimeSpan.FromSeconds(6);
    private static readonly TimeSpan SentWithin = TimeSpan.FromSeconds(5);
    // The list of notifications takes no click before the pointer has rested on an entry.
    private static readonly TimeSpan RestsOn = TimeSpan.FromMilliseconds(120);

    // How often the model is sent to look for a chat in one request.
    private const int MostSearches = 3;

    // The answer of this turn that is not sent yet.
    private Unsent? _unsent;

    private sealed class Unsent(string text, WindowInfo? before)
    {
        public string Text { get; set; } = text;

        /// <summary>What was in front before the first of it.</summary>
        public WindowInfo? Before { get; } = before;

        /// <summary>Whether its notification was looked for.</summary>
        public bool Tried { get; set; }

        /// <summary>Whether its program was brought to the front or started.</summary>
        public bool Shown { get; set; }

        public int Searches { get; set; }

        /// <summary>The conversation it is for, and the request that is to send it.</summary>
        public (Chat Chat, EmergencyStop.Pass Pass)? For { get; set; }
    }

    // A chat that is known to be the right one: its window and the field that writes to it.
    private sealed record Open(WindowInfo Window, ControlInfo Field, IReadOnlyList<ControlInfo> Said);

    // What the window in front says of a chat: whether it is called so, and whether what was written stands in it.
    private sealed record Seen(Open? It, bool Named, bool Shown);

    public Task<ToolOutcome> ReplyAsync(CallMeta call, Messages messages, string person, string text, CancellationToken cancellationToken) =>
        RunAsync(call, cancellationToken, async (pass, token) =>
        {
            // In a chat a line break sends what stands before it.
            text = Chat.Fold(Meant(text));
            if (text.Length == 0)
                throw new NotDone("There are no words to send, so nothing was sent. Ask the person what to say.");
            if (text.Length > MostText)
                throw new NotDone($"That is {text.Length} characters, and one message has at most {MostText}. Nothing was sent.");
            if (messages.ToAnswer(person, out var why) is not { } chat)
                throw new NotDone(why);
            if (offLimits.ReasonToOpen(chat.Who) is { } reason)
                throw new NotDone(reason);
            await HandsOffAsync("nothing was sent", token);
            var unsent = _unsent ??= new Unsent(text, desktop.Windows.Focused());
            (unsent.Text, unsent.For) = (text, (chat, pass));
            (_clicked, _typed, _didNothing) = (null, null, null);

            // By the notification it is the right chat once its name or the message is there. One that the model looked for has to show both: another may be called the same.
            var by = false;
            var at = await SeeAsync(chat, by, token);
            if (at.It is null && await ByNoticeAsync(pass, chat, unsent, token))
            {
                by = true;
                at = await SeenAsync(chat, by, ChatOpensWithin, token);
            }

            if (at.It is null && !unsent.Shown && !IsOf(desktop.Windows.Focused(), chat))
            {
                unsent.Shown = true;
                pass.Check();
                if (desktop.Windows.All().FirstOrDefault(w => IsOf(w, chat)) is { } there)
                    desktop.Windows.Bring(there);
                else
                    await Task.Run(() => desktop.Programs.Open(chat.Who), token);
                await UntilAsync(() => IsOf(desktop.Windows.Focused(), chat), OpensWithin, token);
                at = await SeenAsync(chat, by, NamedWithin, token);
            }

            if (at.It is not { } open)
                throw new NotDone(NotKnown(chat, at, ++unsent.Searches), look: true);
            var stands = await SendAsync(pass, chat, open, by, text, token);
            _unsent = null;
            var back = await BackAsync(pass, open.Window, unsent.Before, token);
            // What the model saw last is not what is in front now.
            (_view, _known) = (null, _computer.Now());
            _computer.Passed();
            return ToolOutcome.Text($"Sent to {ComputerState.Plain(chat.Called)}: \"{ComputerState.Plain(text)}\". {(stands ? "It stands in the chat." : "The field is empty again, and the message was not seen in the chat: say that it was probably sent.")}{back} Tell the person whom you answered and what you sent.");
        });

    private static string NotKnown(Chat chat, Seen at, int searches)
    {
        var (called, name) = (ComputerState.Plain(chat.Called), ComputerState.Plain(chat.Names[0]));
        var said = chat.Texts.Count > 0 ? $"\"{OnScreen.Shown(chat.Texts[0])}\"" : "the message";
        var found = at.Named ? $"A chat called '{name}' is open, and {said} is not to be seen in it, so it may be another one of that name." : $"The chat with '{name}' is not open, or the window does not say so.";
        return $"Nothing was sent to {called}. {found} " + (searches >= MostSearches
            ? "Stop here. Tell the person that you sent nothing, because you could not be sure that it would reach the right one."
            : at.Named
            ? $"Look for the chat in which {said} stands. When it is open, call reply again with the same person and text."
            : $"Open that chat in this window: click '{name}' in the list of chats. When the list does not have it, use the program's own search for people: in Discord and Slack press Ctrl+K, type the name, then press Enter. When the chat is open, call reply again with the same person and text. Do not type the answer yourself.");
    }

    // ---- the way to the chat -------------------------------------------------------------------

    // Clicks the notification in the system's list of them, as a person does. True once another window came to the front for it.
    private async Task<bool> ByNoticeAsync(EmergencyStop.Pass pass, Chat chat, Unsent unsent, CancellationToken token)
    {
        const int clicks = 3, tries = 2;
        if (unsent.Tried || desktop.NoticeKeys is not { } keys || desktop.Names is null || chat.Texts.Count == 0)
            return false;
        unsent.Tried = true;
        var before = desktop.Windows.Focused();
        ControlInfo? entry = null;
        DateTimeOffset? listed = null;
        // One that stood open already is closed by the first.
        for (var i = 0; i < tries && listed is null; i++)
        {
            await ShellKeysAsync(keys);
            for (var until = clock.GetUtcNow() + NoticesOpenWithin; entry is null && clock.GetUtcNow() < until && !(clock.GetUtcNow() - listed > AnswersWithin);)
            {
                await Task.Delay(Poll, clock, token);
                entry = await EntryAsync();
            }
        }

        // It slides into its place.
        for (var last = default(Area); entry is not null && entry.Area != last;)
        {
            last = entry.Area;
            await Task.Delay(Poll, clock, token);
            entry = await EntryAsync() ?? entry;
        }

        for (var i = 0; i < clicks && entry is not null; i++)
        {
            var (x, y) = (entry.Area.X + entry.Area.Width / 3, entry.Area.Y + entry.Area.Height / 2);
            pass.Do(() => desktop.Hands.MoveTo(x, y));
            await Task.Delay(RestsOn, clock, token);
            pass.Do(() => desktop.Hands.MoveTo(x + 2, y));
            await Task.Delay(RestsOn, clock, token);
            pass.Do(() =>
            {
                if (desktop.Windows.At(x + 2, y) is not { Shell: true })
                    throw new NotDone("The list of notifications was closed, so nothing was sent.", look: true);
                desktop.Hands.Click(MouseButton.Left, 1);
            });
            // For a moment no window is in front.
            if (await UntilAsync(() => desktop.Windows.Focused() is { Shell: false }, ClickOpensWithin, token))
                return desktop.Windows.Focused() is { } now && (now.Id != before?.Id || now.Title != before.Title);
            entry = await EntryAsync() ?? entry;
        }

        await ShellKeysAsync(["escape"]);
        await UntilAsync(() => desktop.Windows.Focused() is null or { Shell: false }, ComesForwardWithin, token);
        return false;

        // These go to the system, whatever program is in front.
        async Task ShellKeysAsync(IReadOnlyList<string> chord)
        {
            pass.Do(() =>
            {
                if (desktop.Windows.Focused() is { Elevated: true } front)
                    Allowed(front);
                foreach (var key in chord)
                    desktop.Hands.Key(key, true);
                foreach (var key in chord.Reverse())
                    desktop.Hands.Key(key, false);
            });
            await Task.Delay(Poll, clock, token);
        }

        async Task<ControlInfo?> EntryAsync()
        {
            if (desktop.Windows.Focused() is not { Shell: true } list)
                return null;
            var all = await ControlsAsync(list, token);
            // It is there once anything of it is.
            if (all.Any(c => c.Kind is ControlKind.Item or ControlKind.Button))
                listed ??= clock.GetUtcNow();
            var (title, text) = (Chat.Fold(chat.Title), Chat.Fold(chat.Texts[0]).TrimEnd('…'));
            return all.FirstOrDefault(c => c.Kind == ControlKind.Item && Chat.Fold(c.Name) is var name && name.StartsWith(title, StringComparison.Ordinal) && name.Contains(text, StringComparison.Ordinal));
        }
    }

    private static readonly TimeSpan ClickOpensWithin = TimeSpan.FromMilliseconds(1500);

    // Whether a window is of the program that sent the notification, as far as their names say.
    private static bool IsOf(WindowInfo? window, Chat chat)
    {
        if (window is not { Shell: false, Program.Length: > 2 })
            return false;
        // Edge's program is "msedge", as the system's id of it is.
        var (program, who) = (Bare(window.Program), Bare(chat.Who));
        return who.Contains(program, StringComparison.OrdinalIgnoreCase) || Bare(chat.Program).Contains(program, StringComparison.OrdinalIgnoreCase)
            || (who.Length > 1 && program.Contains(who, StringComparison.OrdinalIgnoreCase));

        static string Bare(string name) => string.Concat(name.Where(char.IsLetterOrDigit));
    }

    // ---- whose chat it is ----------------------------------------------------------------------

    private async Task<Seen> SeenAsync(Chat chat, bool by, TimeSpan within, CancellationToken token)
    {
        for (var until = clock.GetUtcNow() + within; ; await Task.Delay(Poll, clock, token))
            if (await SeeAsync(chat, by, token) is var seen && (seen.It is not null || clock.GetUtcNow() >= until))
                return seen;
    }

    // What the window in front says. The field is the one that is named for this chat, else the lowest one of its lower half, and a message counts only
    // above it: what a list of chats shows of each stands beside.
    private async Task<Seen> SeeAsync(Chat chat, bool by, CancellationToken token)
    {
        if (desktop.Windows.Focused() is not { Shell: false, Minimized: false } front)
            return new Seen(null, false, false);
        Allowed(front);
        var all = await ControlsAsync(front, token);
        var fields = all.Where(c => c is { Kind: ControlKind.Field, Enabled: true, Dialog: null }).ToList();
        var own = fields.LastOrDefault(f => chat.IsWrittenIn(f.Name));
        var field = own ?? fields.Where(f => f.Area.Y > front.Bounds.Y + front.Bounds.Height / 2 && f.Area.Width * 4 > front.Bounds.Width).MaxBy(f => f.Area.Y);
        var named = own is not null || chat.IsTitled(front.Title);
        if (field is null)
            return new Seen(null, named, false);
        var written = await Task.Run(() => desktop.Names?.Written(front) ?? [], CancellationToken.None).WaitAsync(token);
        List<ControlInfo> said = [.. all.Concat(written).Where(c => c.Kind != ControlKind.Field && c.Area.X + c.Area.Width / 2 is var middle && middle >= field.Area.X && middle < field.Area.Right && c.Area.Bottom <= field.Area.Bottom)];
        var shown = said.Exists(c => chat.IsOneOf(c.Name));
        return new Seen((by ? named || shown : named && shown) ? new Open(front, field, said) : null, named, shown);
    }

    private async Task<IReadOnlyList<ControlInfo>> ControlsAsync(WindowInfo window, CancellationToken token) =>
        await Task.Run(() => desktop.Names?.Controls(window) ?? [], CancellationToken.None).WaitAsync(token);

    // What a chat's field holds; null when it does not say. An empty one may say its own name.
    private static string? HeldBy(ControlInfo field) => field.Value is null ? null : Chat.Fold(field.Value) is var held && held == Chat.Fold(field.Name) ? "" : held;

    // ---- writing and sending -------------------------------------------------------------------

    // True when the message was seen in the chat afterwards.
    private async Task<bool> SendAsync(EmergencyStop.Pass pass, Chat chat, Open open, bool by, string text, CancellationToken token)
    {
        var called = ComputerState.Plain(chat.Called);
        var (front, field) = (open.Window, open.Field);
        var before = Times(open);
        if (HeldBy(field) is { Length: > 0 } draft && !Alike(draft, text))
            throw new NotDone($"Nothing was sent to {called}: the person has something written there that is not sent yet, \"{OnScreen.Shown(draft)}\". Tell the person this.");
        if (!field.Focused)
        {
            var (x, y) = Middle(field);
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

        if (HeldBy(field) is not { Length: > 0 })
        {
            // A name or a face at the end has a list open, in which Enter chooses.
            var ends = text[(text.LastIndexOf(' ') + 1)..] is [('@' or '#' or ':' or '/'), var next, ..] && char.IsLetter(next) ? text + " " : text;
            foreach (var rune in ends.EnumerateRunes())
            {
                await HandsOffAsync("nothing was sent, and a part of it stands in the chat", token);
                pass.Do(() =>
                {
                    StillThere(front, chat);
                    desktop.Hands.Type(rune);
                });
                await Task.Delay(BetweenCharacters, clock, token);
            }
        }

        // What is sent is what stands there, in the chat it was known by.
        Seen now;
        for (var until = clock.GetUtcNow() + AnswersWithin; ; await Task.Delay(Poll, clock, token))
        {
            now = await SeeAsync(chat, by, token);
            if (clock.GetUtcNow() >= until || (now.It is { } it && HeldBy(it.Field) is { } held && Alike(held, text)))
                break;
        }

        if (now.It is not { } ready || ready.Window.Id != front.Id || (HeldBy(ready.Field) is { } holds && !Alike(holds, text)))
            throw new NotDone($"Nothing was sent to {called}: the words were typed, and the field does not hold them as they were meant to be sent. Tell the person that they stand there unsent.", look: true);
        await HandsOffAsync("nothing was sent, and it stands in the chat", token);
        pass.Do(() =>
        {
            StillThere(front, chat);
            desktop.Hands.Key("enter", true);
            desktop.Hands.Key("enter", false);
        });

        var says = HeldBy(ready.Field) is not null;
        var empty = false;
        for (var until = clock.GetUtcNow() + SentWithin; clock.GetUtcNow() < until;)
        {
            await Task.Delay(Poll, clock, token);
            if ((await SeeAsync(chat, by: true, token)).It is not { } after)
                continue;
            empty = !says || HeldBy(after.Field) is "";
            if (empty && Times(after) > before)
                return true;
        }

        return says && empty ? false : throw new NotDone($"Nothing was sent to {called}: Enter did not send it, and the words stand in the chat unsent. Tell the person this.", look: true);

        int Times(Open chat) => chat.Said.Count(c => Alike(c.Name, text) || Chat.Shows(c.Name, text));
    }

    // How many are unread may come into the title meanwhile, and one that never named the chat says nothing by changing.
    private void StillThere(WindowInfo front, Chat chat)
    {
        if (desktop.Windows.Focused() is not { } now || now.Id != front.Id || (now.Title != front.Title && chat.IsTitled(front.Title) && !chat.IsTitled(now.Title)))
            throw new NotDone("Another window or another chat came to the front while the answer was typed, so it was not sent. A part of it may stand in the chat.", look: true);
        Allowed(now);
    }

    // By letters and digits alone: a chat makes a picture of a face and other marks of some.
    private static bool Alike(string a, string b) => Letters(a) is { Length: > 0 } one ? one.Equals(Letters(b), StringComparison.OrdinalIgnoreCase) : Chat.Fold(a) == Chat.Fold(b);

    private static string Letters(string text) => string.Concat(text.Where(char.IsLetterOrDigit));

    // A program tells nothing of a chat that is open in front, so what is written next would come without a word: another window goes in front of it, or it goes.
    private async Task<string> BackAsync(EmergencyStop.Pass pass, WindowInfo chat, WindowInfo? before, CancellationToken token)
    {
        var to = before is { Shell: false } && before.Id != chat.Id && Now(before) is { Minimized: false } was ? was : desktop.Windows.All().FirstOrDefault(w => w.Id != chat.Id && !w.Minimized);
        pass.Check();
        if (to is not null)
        {
            desktop.Windows.Bring(to);
            if (await UntilAsync(() => desktop.Windows.Focused()?.Id == to.Id, ComesForwardWithin, token))
                return $" {Named(to)} is in front again.";
        }

        pass.Check();
        desktop.Arranger?.Stand(chat, Standing.Minimized);
        return "";
    }

    /// <summary>
    /// A request is over. Where its answer was not sent, the program of the chat may stand in front still, and is left there only when the person is at it.
    /// </summary>
    public async Task EndedAsync(string turnId)
    {
        await _one.WaitAsync();
        try
        {
            if (_turn != turnId || _unsent is not { For: var (chat, pass) } unsent)
                return;
            _unsent = null;
            if (desktop.Windows.Focused() is { } front && IsOf(front, chat) && desktop.Hands.Still() >= LeftFor)
                await BackAsync(pass, front, unsent.Before, pass.Stopped);
        }
        catch (OperationCanceledException)
        {
            // The person stopped it, and everything stays as it is.
        }
        finally
        {
            _one.Release();
        }
    }

    private static readonly TimeSpan LeftFor = TimeSpan.FromSeconds(2);

    // ---- no other way --------------------------------------------------------------------------

    // The model may take the chat it was sent to look for as reason enough to write there itself.
    private void NotByHand(string text)
    {
        if (_unsent is { } unsent && Alike(text, unsent.Text))
            throw new NotDone("That is the answer that is not sent yet, so it was not typed. Only reply sends it, because it checks whose chat is open. Call reply again with the same person and text.");
    }
}
