using System.Diagnostics;

using TheKrystalShip.Agent.Mcp;
using TheKrystalShip.Desktop.Screen;
using TheKrystalShip.Desktop.Tools;

namespace Desktop.Checks;

/// <summary>Notepad, File Explorer, Settings and the desktop itself, on Windows.</summary>
internal static class WindowsChecks
{
    public static async Task RunAsync(Bench b)
    {
        await PowerShell("Stop-Process -Name notepad,SystemSettings,cmd -Force -ErrorAction SilentlyContinue");
        await b.Check("the screen", async () =>
        {
            foreach (var m in b.Desktop.Monitors())
                b.Note($"monitor {m.Number}: {m.Bounds} primary {m.Primary} scale {m.Scale}");
            b.Say(b.Stop.Heard, "the emergency stop is listened for");
            var outcome = await b.See("monitor", b.Hands.LookAtMonitorAsync(b.Ask(), 1, default));
            b.Say(outcome.Pictures.Count == 1, "a monitor is shown");
        });

        await b.Check("notepad", async () =>
        {
            var call = b.Ask();
            var opened = await b.See("open", b.Hands.OpenAsync(call, "Notepad", default));
            b.Say(b.Desktop.Focused()?.Program == "notepad", $"Notepad is in front (it is {b.Desktop.Focused()?.Program})");
            const string text = "The assistant was here.\nñ, ü, € and 日本 too; 50% {ok} [x] C:\\a+b";
            var typed = await b.See("type", b.Hands.TypeAsync(call, text, null, default));
            b.Say(typed.Pictures.Count == 1, "typing changed the screen");
            await b.See("select", b.Hands.PressAsync(call, "Ctrl+A", default));
            await b.See("copy", b.Hands.PressAsync(call, "Ctrl+C", default));
            var clipboard = await PowerShell("[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false); Get-Clipboard -Raw");
            b.Say(clipboard.TrimEnd().ReplaceLineEndings("\n") == text, $"the text arrived as it was typed: {clipboard.Trim()}");
            var again = await b.See("nothing", b.Hands.PressAsync(call, "Shift", default));
            b.Say(again.Pictures.Count == 0 && again.Content.Contains("did not change."), "a key without effect says so, past the blinking caret");
            var menu = await b.See("menu", b.Hands.PressAsync(call, "Alt+F", default));
            b.Say(menu.Pictures.Count == 1, "an open menu is seen");
            await b.See("escape", b.Hands.PressAsync(call, "Escape", default));
            var twice = await b.See("escape-again", b.Hands.PressAsync(call, "Escape", default));
            b.Say(!twice.Terminate, "the agent's own Escapes do not pull the stop");
        });

        await b.Check("file explorer", async () =>
        {
            var file = Path.Combine(b.Folder, "double-click-me.txt");
            File.WriteAllText(file, "opened");
            using (Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{file}\"")))
            {
            }

            await Task.Delay(3000);
            var call = b.Ask();
            await b.See("explorer", b.Hands.SwitchAsync(call, "explorer", default));
            await b.See("open-selected", b.Hands.PressAsync(call, "Enter", default));
            b.Say(b.Desktop.Focused()?.Title.Contains("double-click-me") == true, $"Enter opens the selected file (in front: {b.Desktop.Focused()?.Title})");
            await b.See("close", b.Hands.PressAsync(call, "Alt+F4", default));
        });

        await b.Check("pointer", async () =>
        {
            // The recycle bin stands at the top left of an empty b.Desktop.
            var call = b.Ask();
            await b.See("show-desktop", b.Hands.PressAsync(call, "Win+D", default));
            await b.See("desktop", b.Hands.LookAtMonitorAsync(call, 1, default));
            await b.See("click", b.Hands.ClickAsync(call, "Recycle Bin", [45, 38, 45, 38], MouseButton.Left, 1, "Clicked.", default));
            var at = b.Desktop.At((int)(38 * b.Desktop.Monitors()[0].Bounds.Width / 1000.0), 40);
            b.Note($"under the pointer: {at}");
            await b.See("desktop-2", b.Hands.LookAtMonitorAsync(call, 1, default));
            await b.See("open-item", b.Hands.ClickAsync(call, "Recycle Bin", [45, 38, 45, 38], MouseButton.Left, 2, "Double-clicked.", default));
            b.Say(b.Desktop.Focused()?.Title == "Recycle Bin", $"a double click opens the recycle bin (in front: {b.Desktop.Focused()?.Title})");
            await b.See("close-bin", b.Hands.PressAsync(call, "Alt+F4", default));
        });

        await b.Check("settings and switching", async () =>
        {
            var call = b.Ask();
            await b.See("settings", b.Hands.OpenAsync(call, "Settings", default));
            b.Say(b.Desktop.Focused()?.Title == "Settings", $"Settings is in front (it is {b.Desktop.Focused()?.Title})");
            var listed = await b.See("windows", b.Hands.WindowsAsync(call, default));
            b.Say(listed.Content.Contains("notepad"), "the open windows are listed");
            await b.See("switch", b.Hands.SwitchAsync(call, "notepad", default));
            b.Say(b.Desktop.Focused()?.Program == "notepad", "a window is brought to the front");
            await b.See("switch-back", b.Hands.SwitchAsync(call, "Settings", default));
            b.Say(b.Desktop.Focused()?.Title == "Settings", "and the other again, without a click between");
        });

        await b.Check("names", async () =>
        {
            var call = b.Ask();
            var calculator = await b.See("calculator", b.Hands.OpenAsync(call, "Calculator", default));
            b.Say(calculator.Content.Contains("Three") && calculator.Content.Contains("Display is 0"), "the calculator's keys and display come with its picture");
            // 37 times 48, by the names of the keys alone.
            foreach (var key in (string[])["Clear", "Three", "Seven", "Multiply by", "Four", "Eight", "Equals"])
                calculator = await b.See(key, b.Hands.ClickAsync(call, key, null, MouseButton.Left, 1, "Clicked.", default));
            b.Say(calculator.Content.Contains("Display is 1,776"), "keys clicked by name work out 37 times 48");
            await b.See("close-calculator", b.Hands.PressAsync(call, "Alt+F4", default));

            await b.See("files", b.Hands.OpenAsync(call, "File Explorer", default));
            var once = await b.See("select-documents", b.Hands.ClickAsync(call, "Documents", null, MouseButton.Left, 1, "Clicked.", default));
            b.Say(once.Content.Contains("selected, and not opened"), "one click on a folder says it was not opened");
            await b.See("open-documents", b.Hands.ClickAsync(call, "Documents", null, MouseButton.Left, 2, "Double-clicked.", default));
            b.Say(b.Desktop.Focused()?.Title == "Documents", $"a double click by name opens it (in front: {b.Desktop.Focused()?.Title})");
            await b.See("close-files", b.Hands.PressAsync(call, "Alt+F4", default));
        });

        await b.Check("off limits", async () =>
        {
            var call = b.Ask();
            using (Process.Start(new ProcessStartInfo("cmd.exe") { UseShellExecute = true }))
            {
            }

            await Task.Delay(2000);
            await b.See("switch-cmd", b.Hands.SwitchAsync(call, "cmd", default));
            var typed = await b.See("type-cmd", b.Hands.TypeAsync(call, "echo no", null, default));
            b.Say(typed.Content.Contains("is a terminal"), $"a terminal takes no text (in front: {b.Desktop.Focused()})");
            await PowerShell("Stop-Process -Name cmd -Force");
        });

        await b.BubbleAsync();
        await b.StopAsync(call => b.See("switch-notepad", b.Hands.SwitchAsync(call, "notepad", default)));
        await PowerShell("Stop-Process -Name notepad,SystemSettings -Force -ErrorAction SilentlyContinue");
    }

    private static Task<string> PowerShell(string command) => Bench.RunAsync("powershell.exe", "-NoProfile", "-NonInteractive", "-Command", command);
}
