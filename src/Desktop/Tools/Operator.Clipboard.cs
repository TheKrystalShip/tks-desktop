using TheKrystalShip.Agent.Mcp;
using TheKrystalShip.Desktop.Clipboards;
using TheKrystalShip.Desktop.Screen;
using TheKrystalShip.Desktop.Stop;

namespace TheKrystalShip.Desktop.Tools;

/// <summary>
/// The assistant's clipboard. What the model selects, copies or captures goes in by itself, and <c>paste</c> takes it from there. The system has one clipboard,
/// the person's: a paste borrows it, and gives it back once the program has read what was pasted.
/// </summary>
public sealed partial class Operator
{
    /// <summary>The most characters the harness puts beside a message.</summary>
    private const int MostBeside = 2000;

    // How much of a copy is kept in every form its program gave it.
    private const int MostWhole = 8 << 20;

    // How long a program is given to read what is pasted, how long one that may read it or not, and how long nothing more is read before it has all of it.
    private static readonly TimeSpan TakesWithin = TimeSpan.FromMilliseconds(2500);
    private static readonly TimeSpan MayTakeWithin = TimeSpan.FromMilliseconds(400);
    private static readonly TimeSpan ReadsOnWithin = TimeSpan.FromMilliseconds(300);

    private static readonly HashSet<string> Extends = ["left", "right", "up", "down", "home", "end", "pageup", "pgup", "pagedown", "pgdn"];

    // The newest thing that went in during this turn; what the person had on the clipboard before the model copied over it, until it is given back; and the
    // system's count as the action that runs began.
    private ClipboardEntry? _newest;
    private ClipboardContent? _persons;
    private uint _changes;

    // Whether the model was asked in this turn where in a document a thing goes.
    private bool _where;

    // Whether it was told in this turn that a file is in the folder already where it was to be pasted.
    private bool _beside;

    // Whether the newest thing that went in was pasted since.
    private bool _pasted;

    // What the action that runs has to say of the clipboard.
    private string? _went;

    private IClipboard? Board => clipboard is null ? null : desktop.Clipboard;

    // ---- what goes in --------------------------------------------------------------------------

    // What the action put on the system's clipboard or selected, in the assistant's own by now; null when it did neither.
    private async Task<string?> WentInAsync(bool selects, bool copies, CancellationToken token)
    {
        if (Board is not { } board || _went is not null)
            return _went;
        if (desktop.Windows.Focused() is not { Shell: false } front)
            return null;
        if (board.Changes is var now && now != _changes)
        {
            _changes = now;
            var copied = await Task.Run(board.Read, CancellationToken.None).WaitAsync(token);
            // The person may copy something in another program meanwhile, which is not the model's.
            if (copied is null || (!copies && copied.Program.Length > 0 && copied.Program != front.Program))
                return null;
            if (copied.Private)
                return "Its program lets nobody keep what was copied, so it is not in your clipboard.";
            return Copied(copied, front) is { } entry ? WentIn(entry) : null;
        }

        if (!selects || await Task.Run(() => desktop.Names?.Selected(front), CancellationToken.None).WaitAsync(token) is not { } text || string.IsNullOrWhiteSpace(text))
            return null;
        // The model takes its own clipboard for the person's, and theirs is what they asked for when it was to be copied for them.
        return WentIn(Add(new ClipboardEntry { Kind = EntryKind.Text, Text = text, Program = front.Program, Title = front.Title }, grows: true)) + " It is not in the person's clipboard: Ctrl+C puts it there.";
    }

    private ClipboardEntry? Copied(ClipboardContent copied, WindowInfo front)
    {
        var whole = copied.Parts.Sum(p => (long)p.Data.Length) <= MostWhole ? copied : null;
        if (copied.Files.Count > 0)
            return Add(new ClipboardEntry
            {
                Kind = copied.Files is [var one] ? ClipboardEntry.KindOf(one) : EntryKind.File, Files = copied.Files, Cut = copied.Cut, Whole = whole, Program = front.Program, Title = front.Title,
            });
        if (copied.Text is { Length: <= ClipboardHistory.MostText } text && !string.IsNullOrWhiteSpace(text))
            return Add(new ClipboardEntry { Kind = EntryKind.Text, Text = text, Whole = whole, Program = front.Program, Title = front.Title });
        return copied.Picture is { } picture
            ? Add(new ClipboardEntry { Kind = EntryKind.Picture, Files = [clipboard!.Keep(picture)], Program = front.Program, Title = front.Title })
            : null;
    }

    private ClipboardEntry Add(ClipboardEntry entry, bool grows = false)
    {
        _pasted = false;
        return _newest = clipboard!.Add(entry, grows && _newest is { Text: not null } last && last.Title == entry.Title);
    }

    private static string WentIn(ClipboardEntry entry) =>
        entry.Text is { } text
            ? $"In your clipboard as {entry.Number}, {text.Length} character{(text.Length == 1 ? "" : "s")}: \"{OnScreen.Shown(text)}\"."
            : $"In your clipboard as {entry.Number}, {(entry.Files.Count == 1 ? $"the {entry.Called} " : "")}{string.Join(", ", entry.Files.Take(5).Select(NameOf))}{(entry.Files.Count > 5 ? $" and {entry.Files.Count - 5} more" : "")}.";

    private static string NameOf(string path) => $"'{ComputerState.Plain(Path.GetFileName(Path.TrimEndingDirectorySeparator(path)))}'";

    // What was captured; empty where the assistant has no clipboard.
    private string Captures(EntryKind kind, string path, Captured it, double? seconds) =>
        Board is null ? "" : $" It is in your clipboard as {Add(new ClipboardEntry { Kind = kind, Files = [path], Captured = true, Seconds = seconds, Program = it.Window?.Program ?? "", Title = it.Window is null ? it.What : it.Name }).Number}.";

    // ---- the person's --------------------------------------------------------------------------

    // The model is about to copy over what the person has there.
    private async Task KeepPersonsAsync(CancellationToken token)
    {
        if (Board is { } board)
            _persons ??= await Task.Run(board.Read, CancellationToken.None).WaitAsync(token);
    }

    /// <summary>
    /// Puts a thing on the person's clipboard while something is done that reads it there, and gives theirs back. False when nobody read it.
    /// What the model copied for the person is theirs from the moment nothing is pasted of it.
    /// </summary>
    private async Task<bool> LentAsync(ClipboardEntry entry, WindowInfo to, TimeSpan within, Func<Task> act, CancellationToken token)
    {
        var board = Board!;
        await KeepPersonsAsync(token);
        var offer = await Task.Run(() => board.Offer(Content(entry), to), CancellationToken.None).WaitAsync(token)
            ?? throw new NotDone("Another program holds the computer's clipboard, so nothing was pasted. Wait a moment, then try once more.");
        try
        {
            await act();
            await Task.WhenAny(offer.Taken, Task.Delay(within, clock, token));
            // A program reads one form after another, and may begin before its answer shows.
            for (var (reads, rounds) = (0, 0); offer.Reads != reads && rounds < 5; rounds++)
            {
                reads = offer.Reads;
                await Task.Delay(ReadsOnWithin, clock, token);
            }

            if (offer.Reads > 0 || within == TakesWithin)
                await Console.Error.WriteLineAsync($"Pastes {entry.Number}, a {entry.Called}, in {to.Program}: read {offer.Reads} times.");
            return offer.Reads > 0;
        }
        finally
        {
            // Something else that was put there since stays: the person's, or what the model copied by a menu.
            if (_persons is { } persons && await Task.Run(() => board.Restore(persons, offer.Changes), CancellationToken.None))
                (_persons, _changes) = (null, board.Changes);
            else
                _changes = offer.Changes;
        }
    }

    private static ClipboardContent Content(ClipboardEntry entry) => entry.Whole ?? new ClipboardContent
    {
        Text = entry.Text, Files = entry.Files, Cut = entry.Cut, PictureFile = entry.Files is [var one] && ClipboardEntry.KindOf(one) == EntryKind.Picture ? one : null,
    };

    // ---- pasting -------------------------------------------------------------------------------

    /// <summary>Puts a thing of the assistant's clipboard, or a file by its path, where the cursor is or into a field.</summary>
    public Task<ToolOutcome> PasteAsync(CallMeta call, string item, string? field, string? below, string? window, CancellationToken cancellationToken)
    {
        ClipboardEntry? pasted = null;
        window = ButTheChosen(window);
        below = string.IsNullOrWhiteSpace(below) ? null : Folded(Meant(below));
        string? file = null, opened = null;
        return ActAsync(call, "Pasted it.", cancellationToken, async (pass, token) =>
        {
            var clicked = _clicked;
            (_clicked, _typed) = (null, null);
            var entry = item.Trim().Equals(ClipboardHistory.Persons, StringComparison.OrdinalIgnoreCase) ? await PersonsAsync(token) : Meant(item, out file);
            await HandsOffAsync("nothing was pasted", token);
            await NotForGoodAsync("nothing was pasted", null, token);
            if (below is null && string.IsNullOrWhiteSpace(field))
                await NotScrolledAsync("nothing was pasted", token);
            if (!string.IsNullOrWhiteSpace(field))
                // What is written in a chat already stays beside the picture that is put there.
                await EnterAsync(pass, field, clicked, token, replaces: entry?.Text is not null);
            if (below is null)
                await SomewhereAsync(token);
            entry ??= Add(new ClipboardEntry { Kind = Directory.Exists(file) ? EntryKind.File : ClipboardEntry.KindOf(file!), Files = [file!] });
            if (below is not null)
                await ToLineAsync(pass, below, token);
            opened = await PasteAsync(pass, entry, ["ctrl", "v"], token);
            pasted = entry;
        }, new Vain($"paste {item} {field} {below} {window}", ""), now =>
        {
            if (pasted is null)
                return null;
            var what = opened + (pasted.Number == 0 ? "Pasted what the person copied" : $"Pasted {pasted.Number}, the {pasted.Called}");
            return now.WithKeyboard is not { } at || !OnScreen.TakesText(at.Control) ? $"{what}."
                : pasted.Text is { } text && at.Control.Value is { } held && !Holds(held, text) ? $"{what}, and '{at.Called}' does not hold it as it is there."
                : $"{what}, into '{at.Called}'.";
        }, types: true, window: window);
    }

    // What the person has copied themselves, which is in no list of the assistant's.
    private async Task<ClipboardEntry> PersonsAsync(CancellationToken token)
    {
        await KeepPersonsAsync(token);
        if (_persons is not { Parts.Count: > 0 } theirs)
            throw new NotDone("The person has copied nothing, so nothing was pasted.");
        return new ClipboardEntry { Kind = theirs.Text is not null ? EntryKind.Text : theirs.Picture is not null ? EntryKind.Picture : EntryKind.File, Text = theirs.Text, Files = theirs.Files, Whole = theirs };
    }

    // A document just opened has its cursor before its first word, which is hardly ever where a thing is meant to go. It is asked for once.
    private async Task SomewhereAsync(CancellationToken token)
    {
        if (_where || desktop.Windows.Focused() is not { Shell: false } front || (await NamesAsync(token)).WithKeyboard is not { Control: { Kind: ControlKind.Field } control } at || OfOneLine(control)
            || !await Task.Run(() => desktop.Names?.CursorAtStart(front) == true, CancellationToken.None).WaitAsync(token))
            return;
        _where = true;
        throw new NotDone($"The cursor in '{at.Called}' stands before its first word, so nothing was pasted yet. Call paste again with below, which says where it goes: \"the last line\" for the end, or the words of the line it goes under. If it goes before all that is there, call paste as you did.");
    }

    // Takes the cursor to a new line below one, or at the end. Where a field has one line alone, that is its end.
    private async Task ToLineAsync(EmergencyStop.Pass pass, string below, CancellationToken token)
    {
        const string anything = "x";
        var line = IsTheLast(below) ? await ToTheEndAsync(pass, anything, token) : (await ToBelowAsync(pass, below, anything, token)).Text;
        if (line != anything)
            await ChordAsync(pass, ["enter"], token);
    }

    private ClipboardEntry? Meant(string item, out string? file)
    {
        file = null;
        if (Board is null)
            throw new NotDone("The assistant has no clipboard on this computer. Press Ctrl+V to paste what the person copied.");
        var wanted = item.Trim().TrimStart('#');
        if (int.TryParse(wanted, out var number))
            return clipboard!.Find(number) ?? throw new NotDone($"There is no {number} in your clipboard, so nothing was pasted. {Holding()}");
        if (!Paths.Is(wanted))
            throw new NotDone($"'{item}' is neither the number of something in your clipboard nor the whole path of a file, so nothing was pasted. {Holding()}");
        var (path, why) = Paths.Find(wanted);
        file = path ?? throw new NotDone($"{why} Nothing was pasted.");
        return null;

        string Holding() => clipboard!.Told() is { Length: > 0 } all ? $"What is in it:\n{all}" : "It is empty.";
    }

    // Gives what was done on the way, for the answer; null when nothing was.
    private async Task<string?> PasteAsync(EmergencyStop.Pass pass, ClipboardEntry entry, IReadOnlyList<string> chord, CancellationToken token)
    {
        string? opened = null;
        if (Front() is not { Shell: false } into)
            throw new NotDone("No window has the focus, so nothing was pasted. Name its window in window.");
        // A folder that was clicked is selected and not open, and what is pasted would land beside it. Whoever clicks it and pastes means the folder.
        var stays = entry.Files.Count > 0 && into.Program == entry.Program && into.Title == entry.Title && into.Sort == WindowSort.Folder;
        if (stays && ChosenFolder(entry) is { } chosen)
        {
            await ChordAsync(pass, ["enter"], token);
            if (await UntilAsync(() => desktop.Windows.Focused() is { Sort: WindowSort.Folder } now && now.Title != into.Title, ComesForwardWithin, token))
            {
                (into, stays) = (desktop.Windows.Focused()!, false);
                opened = $"Opened the folder '{ComputerState.Plain(chosen)}'. ";
            }
        }

        // Nobody but the person knows whether a second copy in the same place is meant.
        if (stays && !_beside)
        {
            _beside = true;
            throw new NotDone($"This is the folder '{ComputerState.Plain(into.Title)}', where {(entry.Files.Count == 1 ? $"the {entry.Called} {NameOf(entry.Files[0])} is" : $"the {entry.Called} are")} already, so nothing was pasted. "
                + "To put it into another folder: open the other folder with open_item, then press Ctrl+V." + (entry.Cut ? "" : " If the person wants a second copy in this same folder, press Ctrl+V once more."));
        }

        if (!await LentAsync(entry, into, TakesWithin, () => ChordAsync(pass, chord, token), token))
            throw new NotDone($"{Named(into)} did not take the {entry.Called}, so nothing was pasted. "
                + (entry.Text is not null ? "The cursor is in no field there: name the field in field." : $"The cursor may be in no field there, or the program takes no {(entry.Kind == EntryKind.Picture ? "pictures" : "files")} by pasting."), look: true);
        // Nothing of it is to be taken for a copy.
        _changes = Board!.Changes;
        _pasted |= entry.Number == _newest?.Number;
        return opened;
    }

    // A paste into "the window Trip" just after Trip was clicked in a folder means that folder, which is opened for it: no window has its name yet.
    private string? ButTheChosen(string? window) =>
        window is not null && _selected is { } chosen && desktop.Windows.Focused() is { Sort: WindowSort.Folder } && Unnumbered(chosen).Equals(window.Trim(), StringComparison.OrdinalIgnoreCase)
        && !desktop.Windows.All().Any(w => w.Title.Contains(window.Trim(), StringComparison.OrdinalIgnoreCase)) ? null : window;

    // Of several things with one name each is told with a number behind it.
    private static string Unnumbered(string called) => called.LastIndexOf(" #", StringComparison.Ordinal) is > 0 and var number ? called[..number] : called;

    // The folder that the click before this action selected, beside the files that are pasted.
    private string? ChosenFolder(ClipboardEntry entry)
    {
        if (_selectedBefore is not { } called || Path.GetDirectoryName(entry.Files[0]) is not { } home)
            return null;
        var name = Unnumbered(called);
        return name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0 && Directory.Exists(Path.Combine(home, name)) ? name : null;
    }

    // What the model took to put somewhere, told as another folder is shown: it goes on as if it were done.
    private string? Waits(WindowInfo window) =>
        !_pasted && window.Sort == WindowSort.Folder && _newest is { Captured: false, Files.Count: > 0 } taken && taken.Program == window.Program && taken.Title != window.Title
            ? $"{(taken.Files.Count == 1 ? $"The {taken.Called} {NameOf(taken.Files[0])} is" : $"The {taken.Called} are")} {(taken.Cut ? "cut" : "copied")} and not pasted yet: press Ctrl+V to put {(taken.Files.Count == 1 ? "it" : "them")} into the folder '{ComputerState.Plain(window.Title)}'."
            : null;
}
