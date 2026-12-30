using TheKrystalShip.Agent.Contracts;
using System.Diagnostics;

using TheKrystalShip.Agent.Mcp;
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
            await Bench.RunAsync("pkill", "-x", "mousepad|pcmanfm|alacritty|gnome-calculato|firefox");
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
            b.Computer("(pcmanfm), on workspace 2", "(mousepad), on workspace 1");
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

        var (home, settings) = (Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));
        Browser[] browsers =
        [
            new("Firefox", "/usr/bin/firefox", "firefox", new[] { Path.Combine(settings, "mozilla/firefox"), Path.Combine(home, ".mozilla/firefox") }.FirstOrDefault(Directory.Exists) ?? ""),
            new("Chromium", "/usr/bin/chromium", "chromium", Path.Combine(settings, "chromium")),
        ];
        await DownloadChecks.RunAsync(b, browsers, Path.Combine(home, "Downloads"));
        await NoticeChecks.RunAsync(b, browsers);
        await NoticeChecks.ReplyAsync(b, browsers, "Mousepad");
        await HappeningChecks.RunAsync(b, browsers, new Doings(Command, "work-build", Letter, Match));
        await HappeningChecks.PersonAsync(b);

        await DeviceChecks.RunAsync(b, browsers, Path.Combine(home, "Downloads"), new Hands(
            // A program of the person's that writes for eight seconds, with a rest that is longer than a file has to stand still.
            file => HappeningChecks.Apart("bash", "-c", $"exec >'{file}'; echo a; sleep 5; echo b; sleep 3; echo c"),
            () => Bench.RunAsync("bash", "-c", "sudo systemctl start cups; cancel -a; lpstat -v Office >/dev/null 2>&1 || sudo lpadmin -p Office -E -v file:/dev/null -m raw; sudo cupsenable Office; seq 200 > '/tmp/Letter to Ana.txt'"),
            stop => Bench.RunAsync("bash", "-c", stop ? "sudo cupsdisable Office" : "sudo cupsenable Office"),
            () => Bench.RunAsync("lp", "-s", "-d", "Office", "/tmp/Letter to Ana.txt"),
            () => Bench.RunAsync("bash", "-c", "cancel -a -u $USER")));
        await b.Check("battery", async () =>
        {
            const string set = "/sys/module/test_power/parameters/";
            static Task Now(int percent, bool fed) => Bench.RunAsync("sudo", "bash", "-c", $"echo {percent} > {set}battery_capacity; echo {(fed ? "on" : "off")} > {set}ac_online; echo {(fed ? "off" : "off")} > {set}usb_online; echo {(fed ? "charging" : "discharging")} > {set}battery_status");
            b.Say(b.Desktop.Signs.Power!() is null, "a computer without a battery has none");
            await Bench.RunAsync("sudo", "modprobe", "test_power");
            await Now(78, true);
            await DeviceChecks.OneAsync(b, "the battery is charged so far", "battery_reaches", "80%", () => Now(80, true), p => p.Name == "The battery is at 80%" && p.Detail == "Charging");
            await DeviceChecks.OneAsync(b, "the charger is pulled out", "battery_reaches", "charger unplugged", () => Now(80, false), p => p.State == ProgressStates.Over);
            await DeviceChecks.OneAsync(b, "the battery is low", "battery_reaches", "20%", () => Now(19, false), p => p.Name == "The battery is at 19%");
            await Bench.RunAsync("sudo", "rmmod", "test_power");
        });

        // Bash gives each command the terminal, as it does for a person, when it is told that one is there.
        void Command()
        {
            File.WriteAllText("/tmp/work-build.py", "import time\nfor i in range(9): print('building', i, flush=True); time.sleep(1)\nraise SystemExit(3)\n");
            HappeningChecks.Apart("alacritty", "-e", "bash", "-ic", "python3 /tmp/work-build.py; sleep 2");
        }

        void Letter()
        {
            File.WriteAllText("/tmp/Letter.txt", "Dear Ana,\n");
            var editor = Process.Start(new ProcessStartInfo("mousepad", ["--disable-server", "/tmp/Letter.txt"]))!;
            _ = Task.Delay(8000).ContinueWith(_ => editor.Kill(), TaskScheduler.Default);
        }

        void Match()
        {
            File.WriteAllText("/tmp/match.py", """
                import time
                from Xlib import display, Xutil
                d = display.Display(); w = d.screen().root.create_window(0, 0, 200, 100, 0, d.screen().root_depth)
                w.set_wm_name('Match found'); w.set_wm_class('game', 'Game'); w.map(); d.sync(); time.sleep(1)
                import subprocess; subprocess.run(['i3-msg', '-q', 'workspace 2']); time.sleep(5)
                w.set_wm_hints(flags=Xutil.UrgencyHint); d.sync(); time.sleep(6)
                subprocess.run(['i3-msg', '-q', 'workspace 1'])
                """);
            Process.Start(new ProcessStartInfo("python3", ["/tmp/match.py"]))!.Dispose();
        }

        await b.Check("every window", async () =>
        {
            // i3 says nothing of some of these in its own lists.
            for (var i = 1; i <= 4; i++)
            {
                await Machine.CloseAll();
                for (var t = 0; t < 40 && b.Desktop.Windows.Focused() is not null; t++)
                    await Task.Delay(100);
                await Bench.RunAsync("i3-msg", "-q", $"workspace number {i}");
                await Bench.RunAsync("i3-msg", "-q", "exec --no-startup-id mousepad");
                for (var t = 0; t < 40 && b.Desktop.Windows.Focused()?.Program != "mousepad"; t++)
                    await Task.Delay(100);
                b.Say(b.Desktop.Windows.All().FirstOrDefault()?.Program == "mousepad", $"a window that just came on workspace {i} is the first of all ({string.Join(", ", b.Desktop.Windows.All().Select(w => w.Program))}; in front {b.Desktop.Windows.Focused()?.Program})");
            }

            b.Computer("(mousepad), on workspace 4");
            var call = b.Ask();
            await Bench.RunAsync("i3-msg", "-q", "workspace number 6");
            await b.See("open-again", b.Hands.OpenAsync(call, "Mousepad", default));
            b.Say(b.Desktop.Windows.Focused()?.Program == "mousepad", $"a program that is open elsewhere is shown when it is opened ({b.Desktop.Windows.Focused()?.Program} on {b.Desktop.Windows.Focused()?.Workspace})");
            await Machine.CloseAll();
            await Task.Delay(500);
        });

        await b.Check("tiles", async () =>
        {
            var call = b.Ask();
            var room = b.Desktop.Screen.Monitors()[0].Bounds;
            Area Of(string program) => b.Desktop.Windows.All().First(w => w.Program == program).Bounds;
            Task<ToolOutcome> Move(string name, string? place = null, int? size = null, string? to = null, string? window = null, string? show = null) => b.See(name, b.Hands.MoveAsync(call, place, size, to, window, show, default));

            b.Say((await Move("to-seven", show: "workspace 7")).Content.Contains("Workspace 7 is on the screen now, and it is empty"), "another workspace is shown, and said to be empty");
            await b.See("editor", b.Hands.OpenAsync(call, "Mousepad", default));
            b.Say((await Move("alone", "left")).Content.Contains("is the only window on workspace 7"), "a window that is alone has all of it");
            await b.See("files", b.Hands.OpenAsync(call, "File Manager", default));
            foreach (var program in (string[])["mousepad", "pcmanfm"])
                await Move("tile-" + program, "tiled", window: program);
            await Move("left", "left", 70, window: "mousepad");
            b.Say(Of("mousepad") is var left && left.X < Of("pcmanfm").X && Math.Abs(left.Width - room.Width * 7 / 10) < 40, $"the editor is on the left with 70% ({left} of {room})");
            await Move("right", "right", window: "mousepad");
            b.Say(Of("mousepad") is var right && right.X > Of("pcmanfm").X && Math.Abs(right.Width - room.Width / 2) < 40, $"and on the right with half ({right})");
            await Move("top", "top", window: "mousepad");
            b.Say(Of("mousepad") is var top && top.Y < Of("pcmanfm").Y && Math.Abs(top.Width - room.Width) < 40, $"and at the top, over all of it across ({top})");
            await Move("full", "full screen", window: "mousepad");
            b.Say(b.Desktop.Windows.Focused() is { Maximized: true, Program: "mousepad" }, $"it fills the screen ({b.Desktop.Windows.Focused()})");
            await Move("quarter", "top right", window: "mousepad");
            b.Say(Of("mousepad") is var quarter && Math.Abs(quarter.Width - room.Width / 2) < 12 && Math.Abs(quarter.X - room.Width / 2) < 12, $"and floats in a quarter ({quarter})");
            await Move("hidden", "hidden", window: "mousepad");
            b.Computer("(pcmanfm), on workspace 7", "(mousepad), out of sight");
            await b.See("back", b.Hands.SwitchAsync(call, "mousepad", default));
            b.Say(b.Desktop.Windows.Focused()?.Program == "mousepad", "what was out of sight comes back when it is switched to");
            b.Say((await Move("tiled", "tiled", window: "mousepad")).Content.Contains("has a tile among the others"), "and has a tile again");
            b.Say((await Move("send", to: "workspace 8", window: "mousepad")).Content.Contains("is on workspace 8 now, which is not the one on the screen"), "a window goes to another workspace, which is not shown for it");
            b.Computer("(pcmanfm), on workspace 7", "(mousepad), on workspace 8");
            await Move("left-there", "left", window: "mousepad");
            b.Say(b.Desktop.Windows.Focused() is { Program: "mousepad", Workspace: "8" }, "one that is elsewhere is shown before it is moved about");
            await Move("empty", to: "an empty workspace");
            b.Say(b.Desktop.Windows.All().First(w => w.Program == "mousepad").Workspace is "1", "an empty workspace is one with nothing on it");
            await Move("with-it", show: "empty workspace", window: "mousepad");
            b.Say(b.Desktop.Windows.Focused() is { Program: "mousepad", Workspace: "2" }, $"a window that is named beside a workspace to show is seen there ({b.Desktop.Windows.Focused()})");
            await Move("next", show: "7");
        });

        await b.Check("x clipboard", async () =>
        {
            static string Number(ToolOutcome came) => System.Text.RegularExpressions.Regex.Match(came.Content, @"clipboard as (\d+)").Groups[1].Value;
            async Task Persons(string text) { await Bench.RunAsync("sh", "-c", $"printf '{text}' | xclip -selection clipboard >/dev/null 2>&1"); await Task.Delay(300); }
            async Task<string> Person() => (await Machine.Copied()).Trim();
            const string harbour = "The harbour was first built in 1702, by hand.";
            await Machine.CloseAll();
            await Persons("of the person");
            var call = b.Ask();
            await b.See("editor", b.Hands.OpenAsync(call, "Mousepad", default));
            await b.See("type", b.Hands.TypeAsync(call, harbour, null, null, null, default));
            var copied = await b.See("copy", b.Hands.PressAsync(call, "Ctrl+A", null, default));
            if (Number(copied).Length == 0)
                copied = await b.See("copy-too", b.Hands.PressAsync(call, "Ctrl+C", null, default));
            b.Say(copied.Content.Contains($"{harbour.Length} characters: \"{harbour}"), "what is selected goes in");
            await b.See("end", b.Hands.PressAsync(call, "Ctrl+End", null, default));
            b.Say((await b.See("paste", b.Hands.PasteAsync(call, Number(copied), null, "the last line", null, default))).Content.Contains($"Pasted {Number(copied)}"), "the editor takes it");
            b.Say((await b.See("read", b.Hands.PressAsync(call, "Ctrl+A", null, default))).Content.Contains($"{2 * harbour.Length + 1} characters"), "and holds it twice");
            b.Say(await Person() == "of the person", $"the person's clipboard is theirs again ('{await Person()}')");
            await b.See("end-again", b.Hands.PressAsync(call, "Ctrl+End", null, default));
            await b.See("paste-persons", b.Hands.PasteAsync(call, "person", null, "the last line", null, default));
            b.Say((await b.See("read-too", b.Hands.PressAsync(call, "Ctrl+A", null, default))).Content.Contains($"{2 * harbour.Length + 1 + 1 + "of the person".Length} characters"), "what the person copied is pasted");
            b.Say(await Person() == "of the person", "and stays theirs");

            // A picture larger than one piece of what goes over, from this program to another and back.
            var picture = await b.See("capture", b.Hands.CaptureAsync(call, "monitor", "picture", null, null, null, default));
            b.Say(picture.Content.Contains("It is in your clipboard as "), "a capture goes in by itself");
            var folder = Directory.CreateDirectory(Path.Combine(b.Folder, "kept")).FullName;
            await b.See("folder", b.Hands.OpenPathAsync(call, folder, default));
            await b.See("paste-picture", b.Hands.PasteAsync(call, Number(picture), null, null, null, default));
            await Task.Delay(500);
            b.Say(Directory.GetFiles(folder, "*.png").Length == 1, "a folder takes its file");
            b.Say((await b.See("paste-nowhere", b.Hands.PasteAsync(call, Number(picture), null, null, "mousepad", default))).Content.Contains("did not take the picture"), "the editor takes none, which is said");

            var file = Path.Combine(b.Folder, "chat.html");
            File.WriteAllText(file, WindowsChecks.Chat);
            File.WriteAllText(Path.Combine(b.Folder, "tickets.txt"), "two");
            await Bench.RunAsync("sh", "-c", $"setsid firefox --new-window '{file}' >/dev/null 2>&1 &");
            for (var i = 0; i < 40 && b.Desktop.Windows.Focused()?.Title.Contains("Chat") != true; i++)
                await Task.Delay(250);
            await b.See("chat", b.Hands.LookAsync(call, default));
            await b.See("chat-text", b.Hands.PasteAsync(call, Number(copied), "Message", null, null, default));
            await b.See("chat-picture", b.Hands.PasteAsync(call, Number(picture), "Message", null, null, default));
            await b.See("chat-file", b.Hands.PasteAsync(call, Path.Combine(b.Folder, "tickets.txt"), "Message", null, null, default));
            b.Say(b.Desktop.Windows.Focused()?.Title.Contains("Chat text | file image/png | file text/plain") == true, $"a page is given the text, the picture and the file ({b.Desktop.Windows.Focused()?.Title})");
            b.Say(await Person() == "of the person", "and the person's clipboard is still theirs");
            await b.See("close-chat", b.Hands.CloseAsync(call, null, default));
        });

        await b.Check("x capture", async () =>
        {
            static string Saved(ToolOutcome came) => System.Text.RegularExpressions.Regex.Match(came.Content, @": (/.*?\.(mp4|gif|png)), ").Groups[1].Value;
            var call = b.Ask();
            await b.See("editor", b.Hands.OpenAsync(call, "Mousepad", default));
            var window = b.Desktop.Windows.Focused()!;
            using (var film = b.Desktop.Screen.Film(window.Bounds, 1920, 1080))
            {
                const int many = 30;
                var watch = System.Diagnostics.Stopwatch.StartNew();
                for (var i = 0; i < many; i++)
                    film.Take(window.Bounds);
                b.Note($"a picture of {window.Bounds.Width}x{window.Bounds.Height} takes {watch.Elapsed.TotalMilliseconds / many:0.0} ms");
            }

            var recording = b.Hands.CaptureAsync(call, "window", "video", null, 5, null, default);
            await Task.Delay(2200);
            b.Signal("screen-outline");
            var video = await b.See("video", recording);
            b.Say(video.Content.Contains("Recorded 5 seconds") && new FileInfo(Saved(video)).Length > 5_000, "a window is recorded");
            File.Copy(Saved(video), Path.Combine(b.Folder, "window.mp4"));
            var gif = await b.See("gif", b.Hands.CaptureAsync(call, "monitor", "gif", null, 2, null, default));
            b.Say(gif.Content.Contains(".gif"), "and the monitor as a GIF");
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
