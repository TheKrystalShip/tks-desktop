using TheKrystalShip.Desktop.Screen;

namespace Desktop.Checks;

/// <summary>A text editor, a file manager and a terminal on X11 with i3, on the two workspaces a person would spread them over.</summary>
internal static class LinuxChecks
{
    public static async Task RunAsync(Bench b)
    {
        await Bench.RunAsync("pkill", "-x", "mousepad|pcmanfm|alacritty|gnome-calculato");
        // Killed, the editor offers its unsaved text again the next time.
        await Bench.RunAsync("rm", "-rf", "/home/tester/.local/share/Mousepad");
        await Task.Delay(500);

        await b.Check("the screen", async () =>
        {
            foreach (var m in b.Desktop.Monitors())
                b.Note($"monitor {m.Number}: {m.Bounds} primary {m.Primary} scale {m.Scale}");
            b.Say(b.Stop.Heard, "the emergency stop is listened for");
            b.Say((await b.See("monitor", b.Hands.LookAtMonitorAsync(b.Ask(), 1, default))).Pictures.Count == 1, "a monitor is shown");
        });

        await b.Check("the editor", async () =>
        {
            var call = b.Ask();
            await b.See("first-workspace", b.Hands.PressAsync(call, "Win+1", null, default));
            await b.See("open", b.Hands.OpenAsync(call, "Mousepad", default));
            b.Say(b.Desktop.Focused()?.Program == "mousepad", $"Mousepad is in front (it is {b.Desktop.Focused()})");
            const string text = "The assistant was here.\nñ, ü, € and 日本 too; 50% {ok} [x] C:\\a+b ~^`'\"";
            var typed = await b.See("type", b.Hands.TypeAsync(call, text, null, null, null, default));
            b.Say(typed.Pictures.Count == 1, "typing changed the screen");
            await b.See("select", b.Hands.PressAsync(call, "Ctrl+A", null, default));
            await b.See("copy", b.Hands.PressAsync(call, "Ctrl+C", null, default));
            var clipboard = await Bench.RunAsync("xclip", "-selection", "clipboard", "-o");
            b.Say(clipboard.TrimEnd('\n') == text, $"the text arrived as it was typed: {clipboard}");
            var nothing = await b.See("nothing", b.Hands.PressAsync(call, "Shift", null, default));
            b.Say(nothing.Pictures.Count == 0, "a key without effect says so, past the blinking caret");
            var menu = await b.See("menu", b.Hands.PressAsync(call, "Alt+F", null, default));
            b.Say(menu.Pictures.Count == 1 && b.Desktop.Popups(b.Desktop.Focused()!).Count > 0, "an open menu is seen");
            await b.See("escape", b.Hands.PressAsync(call, "Escape", null, default));
            b.Say(!(await b.See("escape-again", b.Hands.PressAsync(call, "Escape", null, default))).Terminate, "the agent's own Escapes do not pull the stop");
        });

        await b.Check("workspaces and switching", async () =>
        {
            var call = b.Ask();
            if (b.Desktop.Windows().All(w => w.Program != "mousepad"))
            {
                await b.See("editor-workspace", b.Hands.PressAsync(call, "Win+1", null, default));
                await b.See("an-editor", b.Hands.OpenAsync(call, "Mousepad", default));
            }

            await b.See("workspace", b.Hands.PressAsync(call, "Win+2", null, default));
            b.Say(b.Desktop.Focused() is null, "an empty workspace has no window in front");
            await b.See("files", b.Hands.OpenAsync(call, "File Manager", default));
            b.Say(b.Desktop.Focused()?.Program == "pcmanfm", $"the file manager is in front (it is {b.Desktop.Focused()})");
            b.Computer("(pcmanfm).", "(mousepad), out of sight");
            await b.See("switch", b.Hands.SwitchAsync(call, "mousepad", default));
            b.Say(b.Desktop.Focused()?.Program == "mousepad", "switching goes to its workspace");
            await b.See("switch-back", b.Hands.SwitchAsync(call, "pcmanfm", default));
        });

        await b.Check("closing", async () =>
        {
            var call = b.Ask();
            await b.See("closing-workspace", b.Hands.PressAsync(call, "Win+4", null, default));
            await b.See("closing-files", b.Hands.OpenAsync(call, "File Manager", default));
            var id = b.Desktop.Focused()!.Id;
            var chord = await b.See("closing-chord", b.Hands.PressAsync(call, "Alt+F4", null, default));
            b.Say(chord.IsError && !chord.Content.Contains("arrange_window"), $"Alt+F4 is not pressed, and nothing is said of a tool that is not there ({chord.Content})");
            var closed = await b.See("closing-closed", b.Hands.CloseAsync(call, null, default));
            b.Say(b.Desktop.Windows().All(w => w.Id != id), $"a window is closed through its manager ({closed.Content.Split('\n')[0]})");
        });

        await b.Check("the pointer", async () =>
        {
            var folder = Path.Combine(b.Folder, "files");
            Directory.CreateDirectory(Path.Combine(folder, "open me"));
            var call = b.Ask();
            if (b.Desktop.Focused()?.Program != "pcmanfm")
                await b.See("a-file-manager", b.Hands.OpenAsync(call, "File Manager", default));
            await b.See("address", b.Hands.PressAsync(call, "Ctrl+L", null, default));
            await b.See("go", b.Hands.TypeAsync(call, folder + "\n", null, null, null, default));
            await b.See("look", b.Hands.LookAsync(call, default));
            // The only thing in the folder is the first in the list, below the bars and right of the side pane.
            var window = b.Desktop.Focused()!.Bounds;
            var (x, y) = ((int)(1000.0 * 204 / window.Width), (int)(1000.0 * 130 / window.Height));
            await b.See("open-item", b.Hands.ClickAsync(call, "open me", [y, x, y, x], MouseButton.Left, 2, "Double-clicked.", null, default));
            b.Say(b.Desktop.Focused()?.Title.Contains("open me") == true, $"a double click opens a folder (in front: {b.Desktop.Focused()?.Title})");
            b.Say((await b.See("right-click", b.Hands.ClickAsync(call, "the empty part", [600, 600, 600, 600], MouseButton.Right, 1, "Right-clicked.", null, default))).Pictures.Count == 1, "a right click opens a menu");
            await b.See("close-menu", b.Hands.PressAsync(call, "Escape", null, default));
        });

        await b.Check("paths", async () =>
        {
            var folder = Path.Combine(b.Folder, "by path");
            Directory.CreateDirectory(folder);
            var letter = Path.Combine(folder, "a letter.txt");
            File.WriteAllText(letter, "Dear Ana,");
            var call = b.Ask();
            // Both programs are open on other workspaces, and show it in the windows they have.
            foreach (var (keys, program) in ((string, string)[])[("Win+1", "Mousepad"), ("Win+2", "File Manager")])
            {
                await b.See("workspace-" + program, b.Hands.PressAsync(call, keys, null, default));
                await b.See("open-" + program, b.Hands.OpenAsync(call, program, default));
            }

            await b.See("empty-workspace", b.Hands.PressAsync(call, "Win+3", null, default));
            await b.See("open-folder", b.Hands.OpenPathAsync(call, folder, default));
            b.Say(b.Desktop.Focused()?.Title.Contains("by path") == true, $"a folder opens by its path (in front: {b.Desktop.Focused()?.Title})");
            await b.See("open-letter", b.Hands.OpenPathAsync(call, letter, default));
            b.Say(b.Desktop.Focused()?.Title.Contains("a letter") == true, $"and a document (in front: {b.Desktop.Focused()?.Title})");
        });

        await b.Check("scrolling", async () =>
        {
            var text = Path.Combine(b.Folder, "long.txt");
            File.WriteAllText(text, string.Join('\n', Enumerable.Range(1, 200).Select(i => $"Line {i} {i * 7919 % 1000}")));
            var call = b.Ask();
            await Bench.RunAsync("sh", "-c", $"setsid mousepad '{text}' >/dev/null 2>&1 &");
            await Task.Delay(2000);
            // An editor that is open already shows it on the workspace it stands on.
            await b.See("long-text", b.Hands.SwitchAsync(call, "long.txt", default));
            var (said, pages) = ("", 0);
            for (; pages < 20 && !said.Contains("Nothing scrolls"); pages++)
                said = (await b.See($"text-{pages}", b.Hands.ScrollAsync(call, "down", null, default))).Content;
            b.Say(said.Contains("Nothing scrolls") && pages > 3, $"a text is read to its end in {pages} pages, which is said: {said}");
            await b.See("text-up", b.Hands.ScrollAsync(call, "up", null, default));
            await Bench.RunAsync("pkill", "-x", "mousepad");
        });

        await b.Check("off limits", async () =>
        {
            var call = b.Ask();
            await Bench.RunAsync("sh", "-c", "setsid alacritty >/dev/null 2>&1 &");
            await Task.Delay(2500);
            var typed = await b.See("type-terminal", b.Hands.TypeAsync(call, "echo no", null, null, null, default));
            b.Say(typed.Content.Contains("is a terminal"), $"a terminal takes no text (in front: {b.Desktop.Focused()})");
            b.Say((await b.Hands.OpenAsync(call, "Alacritty", default)).Content.Contains("is a terminal"), "and is not opened");
            await Bench.RunAsync("pkill", "-x", "alacritty");
        });

        await b.HeldAsync();
        await b.BubbleAsync();
        await b.StopAsync(call => b.See("open-editor", b.Hands.OpenAsync(call, "Mousepad", default)));
        await Bench.RunAsync("pkill", "-x", "mousepad|pcmanfm");
    }
}
