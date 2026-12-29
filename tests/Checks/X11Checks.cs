using TheKrystalShip.Desktop.Linux.X11;
using TheKrystalShip.Desktop.Screen;

namespace Desktop.Checks;

/// <summary>What X11 with i3 has beside the others: the workspaces a person spreads their programs over.</summary>
internal static class X11Checks
{
    public static Machine Machine { get; } = new()
    {
        Editor = "Mousepad", EditorIs = "mousepad", Files = "File Manager", FilesIs = "pcmanfm", Terminal = "Alacritty", TerminalIs = "alacritty",
        StartTerminal = () => Bench.RunAsync("sh", "-c", "setsid alacritty >/dev/null 2>&1 &"),
        Copied = () => Bench.RunAsync("xclip", "-selection", "clipboard", "-o"),
        CloseAll = async () =>
        {
            await Bench.RunAsync("pkill", "-x", "mousepad|pcmanfm|alacritty|gnome-calculato");
            // Killed, the editor offers its unsaved text again the next time.
            await Bench.RunAsync("rm", "-rf", "/home/tester/.local/share/Mousepad");
        },
        More = RunAsync,
    };

    private static async Task RunAsync(Bench b)
    {
        await b.Check("workspaces and switching", async () =>
        {
            var call = b.Ask();
            if (b.Desktop.Windows.All().All(w => w.Program != "mousepad"))
            {
                await b.See("editor-workspace", b.Hands.PressAsync(call, "Win+1", null, default));
                await b.See("an-editor", b.Hands.OpenAsync(call, "Mousepad", default));
            }

            await b.See("workspace", b.Hands.PressAsync(call, "Win+2", null, default));
            b.Say(b.Desktop.Windows.Focused() is null, "an empty workspace has no window in front");
            await b.See("files", b.Hands.OpenAsync(call, "File Manager", default));
            b.Say(b.Desktop.Windows.Focused()?.Program == "pcmanfm", $"the file manager is in front (it is {b.Desktop.Windows.Focused()})");
            b.Computer("(pcmanfm).", "(mousepad), out of sight");
            await b.See("switch", b.Hands.SwitchAsync(call, "mousepad", default));
            b.Say(b.Desktop.Windows.Focused()?.Program == "mousepad", "switching goes to its workspace");
            await b.See("switch-back", b.Hands.SwitchAsync(call, "pcmanfm", default));
        });

        await b.Check("own windows", async () =>
        {
            var call = b.Ask();
            await b.See("editor-below", b.Hands.OpenAsync(call, "Mousepad", default));
            await b.See("text-below", b.Hands.TypeAsync(call, "What stands below the words beside the bubble is what the model has to see.", null, null, null, default));
            await Task.Delay(800);
            var bounds = b.Desktop.Windows.Focused()!.Bounds;
            // Below the title bar, where no shadow of the desktop's own falls: those are the compositor's and are left out.
            var half = new Area(bounds.X, bounds.Y + 40, bounds.Width / 2, Math.Min(bounds.Height, 340) - 40);
            var before = b.Desktop.Screen.Capture(half);
            using (AppWindow(new Area(half.X + 20, half.Y + 10, half.Width - 40, half.Height - 20)))
            {
                await Task.Delay(300);
                var after = b.Desktop.Screen.Capture(half);
                var other = Enumerable.Range(0, before.Pixels.Length / 4).Count(i => Math.Abs(before.Pixels[i * 4] - after.Pixels[i * 4]) + Math.Abs(before.Pixels[i * 4 + 1] - after.Pixels[i * 4 + 1]) > 24);
                await File.WriteAllBytesAsync(Path.Combine(b.Folder, "own-before.png"), before.Png());
                await File.WriteAllBytesAsync(Path.Combine(b.Folder, "own-after.png"), after.Png());
                // A caret that blinks is a few pixels.
                b.Say(other < 200, $"a window of the app's over the editor is not in the picture ({other} of {before.Pixels.Length / 4} pixels are others)");
            }
        });

        await b.Check("the pointer", async () =>
        {
            var folder = Path.Combine(b.Folder, "files");
            Directory.CreateDirectory(Path.Combine(folder, "open me"));
            var call = b.Ask();
            if (b.Desktop.Windows.Focused()?.Program != "pcmanfm")
                await b.See("a-file-manager", b.Hands.OpenAsync(call, "File Manager", default));
            await b.See("address", b.Hands.PressAsync(call, "Ctrl+L", null, default));
            await b.See("go", b.Hands.TypeAsync(call, folder + "\n", null, null, null, default));
            await b.See("look", b.Hands.LookAsync(call, default));
            // The only thing in the folder is the first in the list, below the bars and right of the side pane.
            var window = b.Desktop.Windows.Focused()!.Bounds;
            var (x, y) = ((int)(1000.0 * 204 / window.Width), (int)(1000.0 * 130 / window.Height));
            await b.See("open-item", b.Hands.ClickAsync(call, "open me", [y, x, y, x], MouseButton.Left, 2, "Double-clicked.", null, default));
            b.Say(b.Desktop.Windows.Focused()?.Title.Contains("open me") == true, $"a double click opens a folder (in front: {b.Desktop.Windows.Focused()?.Title})");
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
            b.Say(b.Desktop.Windows.Focused()?.Title.Contains("by path") == true, $"a folder opens by its path (in front: {b.Desktop.Windows.Focused()?.Title})");
            await b.See("open-letter", b.Hands.OpenPathAsync(call, letter, default));
            b.Say(b.Desktop.Windows.Focused()?.Title.Contains("a letter") == true, $"and a document (in front: {b.Desktop.Windows.Focused()?.Title})");
        });
    }

    // A window over all others that says of itself that it is the app's, as those of the bubble and the words do.
    private static Shown AppWindow(Area at) => new(at);

    private sealed unsafe class Shown : IDisposable
    {
        private readonly nint _display = X.Connect();

        public Shown(Area at)
        {
            const nuint overrideRedirect = 0x200, background = 0x2;
            var window = X.XCreateWindow(_display, X.XDefaultRootWindow(_display), at.X, at.Y, (uint)at.Width, (uint)at.Height, 0, 0, 1, 0, overrideRedirect | background, new X.WindowSettings { OverrideRedirect = 1, Background = 0xFF00FF });
            var says = new XProperties(_display);
            says.IsTheAssistants(window);
            says.DrawsItsOwnShadow(window);
            X.XMapRaised(_display, window);
            X.XSync(_display, 0);
        }

        public void Dispose() => X.XCloseDisplay(_display);
    }
}
