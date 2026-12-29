using TheKrystalShip.Desktop.Screen;

namespace Desktop.Checks;

/// <summary>A test machine: the programs every desktop is tried with, by the names its menu has and the ones its windows go by.</summary>
internal sealed record Machine
{
    public required string Editor { get; init; }

    public required string EditorIs { get; init; }

    public required string Files { get; init; }

    public required string FilesIs { get; init; }

    public required string Terminal { get; init; }

    public required string TerminalIs { get; init; }

    /// <summary>Starts the terminal, which the agent itself does not.</summary>
    public required Func<Task> StartTerminal { get; init; }

    /// <summary>The text on the system's clipboard, told by a program of the system's own.</summary>
    public required Func<Task<string>> Copied { get; init; }

    /// <summary>Ends all these programs, whatever is unsaved in them.</summary>
    public required Func<Task> CloseAll { get; init; }

    /// <summary>What this desktop has beside the others.</summary>
    public required Func<Bench, Task> More { get; init; }
}

/// <summary>What every desktop has to pass, part by part. A new one is done when this list is good on its machine.</summary>
internal static class EveryDesktop
{
    public static async Task RunAsync(Bench b, Machine on)
    {
        await on.CloseAll();
        await Task.Delay(500);

        await b.Check("the screen", async () =>
        {
            foreach (var m in b.Desktop.Screen.Monitors())
                b.Note($"monitor {m.Number}: {m.Bounds} primary {m.Primary} scale {m.Scale}");
            b.Say(b.Stop.Heard, "the emergency stop is listened for");
            b.Say((await b.See("monitor", b.Hands.LookAtMonitorAsync(b.Ask(), 1, default))).Pictures.Count == 1, "a monitor is shown");
        });

        await b.Check("writing", async () =>
        {
            var call = b.Ask();
            await b.See("open", b.Hands.OpenAsync(call, on.Editor, default));
            b.Say(b.Desktop.Windows.Focused()?.Program == on.EditorIs, $"{on.Editor} is in front (it is {b.Desktop.Windows.Focused()})");
            const string text = "The assistant was here.\nñ, ü, € and 日本 too; 50% {ok} [x] C:\\a+b ~^`'\"";
            b.Say((await b.See("type", b.Hands.TypeAsync(call, text, null, null, null, default))).Pictures.Count == 1, "typing changed the screen");
            await b.See("select", b.Hands.PressAsync(call, "Ctrl+A", null, default));
            if (b.Desktop.Names is { } names)
            {
                var selected = names.Selected(b.Desktop.Windows.Focused()!);
                b.Say(selected?.TrimEnd().ReplaceLineEndings("\n") == text, $"the selected text is told: {selected}");
            }

            await b.See("copy", b.Hands.PressAsync(call, "Ctrl+C", null, default));
            var copied = await on.Copied();
            b.Say(copied.TrimEnd().ReplaceLineEndings("\n") == text, $"the text arrived as it was typed: {copied.Trim()}");
            var nothing = await b.See("nothing", b.Hands.PressAsync(call, "Shift", null, default));
            b.Say(nothing.Pictures.Count == 0 && nothing.Content.Contains("did not change."), "a key without effect says so, past the blinking caret");
            var menu = await b.See("menu", b.Hands.PressAsync(call, "Alt+F", null, default));
            b.Say(menu.Pictures.Count == 1 && b.Desktop.Windows.Popups(b.Desktop.Windows.Focused()!).Count > 0, "an open menu is seen");
            await b.See("escape", b.Hands.PressAsync(call, "Escape", null, default));
            b.Say(!(await b.See("escape-again", b.Hands.PressAsync(call, "Escape", null, default))).Terminate, "the agent's own Escapes do not pull the stop");
        });
        await on.CloseAll();

        await b.Check("closing", async () =>
        {
            var call = b.Ask();
            await b.See("closing-files", b.Hands.OpenAsync(call, on.Files, default));
            b.Say(b.Desktop.Windows.Focused()?.Program == on.FilesIs, $"the file manager is in front (it is {b.Desktop.Windows.Focused()})");
            var id = b.Desktop.Windows.Focused()!.Id;
            var chord = await b.See("closing-chord", b.Hands.PressAsync(call, "Alt+F4", null, default));
            b.Say(chord.IsError && chord.Content.Contains("arrange_window") == b.Desktop.Arranger is not null, $"Alt+F4 is not pressed, and arrange_window is told of only where it is ({chord.Content})");
            var closed = await b.See("closing-closed", b.Hands.CloseAsync(call, null, default));
            b.Say(b.Desktop.Windows.All().All(w => w.Id != id), $"a window is closed ({closed.Content.Split('\n')[0]})");
        });

        await b.Check("reading on", async () =>
        {
            var text = Path.Combine(b.Folder, "long.txt");
            File.WriteAllText(text, string.Join(Environment.NewLine, Enumerable.Range(1, 200).Select(i => $"Line {i} {i * 7919 % 1000}")));
            var call = b.Ask();
            await b.See("long-text", b.Hands.OpenPathAsync(call, text, default));
            await b.See("long-text-front", b.Hands.SwitchAsync(call, "long.txt", default));
            var (said, pages) = ("", 0);
            for (; pages < 20 && !Ends(said); pages++)
                said = (await b.See($"text-{pages}", b.Hands.ScrollAsync(call, "down", null, default))).Content;
            b.Say(Ends(said) && pages > 3, $"a text is read to its end in {pages} pages, which is said: {said}");
            await b.See("text-up", b.Hands.ScrollAsync(call, "up", null, default));
        });
        await on.CloseAll();

        await b.Check("off limits", async () =>
        {
            var call = b.Ask();
            await on.StartTerminal();
            await Task.Delay(2500);
            await b.See("switch-terminal", b.Hands.SwitchAsync(call, on.TerminalIs, default));
            var typed = await b.See("type-terminal", b.Hands.TypeAsync(call, "echo no", null, null, null, default));
            b.Say(typed.Content.Contains("is a terminal"), $"a terminal takes no text (in front: {b.Desktop.Windows.Focused()})");
            b.Say((await b.Hands.OpenAsync(call, on.Terminal, default)).Content.Contains("is a terminal"), "and is not opened");
        });
        await on.CloseAll();

        await on.More(b);

        await b.HeldAsync();
        await b.BubbleAsync();
        await b.StopAsync(call => b.See("open-editor", b.Hands.OpenAsync(call, on.Editor, default)));
        await on.CloseAll();
    }

    private static bool Ends(string said) => said.Contains("nothing further") || said.Contains("Nothing scrolls");
}
