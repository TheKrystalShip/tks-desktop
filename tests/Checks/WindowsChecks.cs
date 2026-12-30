using System.Diagnostics;

using TheKrystalShip.Agent.Mcp;
using TheKrystalShip.Desktop.Screen;
using TheKrystalShip.Desktop.Tools;

namespace Desktop.Checks;

/// <summary>Notepad, File Explorer, Settings and the desktop itself, on Windows.</summary>
internal static class WindowsChecks
{
    // Those of the two that are installed.
    private static IEnumerable<(string Name, string Program)> Browsers =>
        new[] { ("edge", @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe"), ("firefox", @"C:\Program Files\Mozilla Firefox\firefox.exe") }.Where(p => File.Exists(p.Item2));

    private static async Task Browse(Bench b, string program, string file, string title, string reads)
    {
        var start = new ProcessStartInfo(program);
        if (program.EndsWith("firefox.exe", StringComparison.Ordinal))
        {
            // A profile of its own, past what it asks of whoever starts it for the first time.
            var profile = Path.Combine(b.Folder, "firefox");
            Directory.CreateDirectory(profile);
            File.WriteAllLines(Path.Combine(profile, "user.js"), new[] { ("browser.aboutwelcome.enabled", "false"), ("browser.shell.checkDefaultBrowser", "false"), ("termsofuse.bypassNotification", "true"), ("browser.preonboarding.enabled", "false") }
                .Select(p => $"user_pref(\"{p.Item1}\", {p.Item2});"));
            start.ArgumentList.Add("-profile");
            start.ArgumentList.Add(profile);
        }

        start.ArgumentList.Add(new Uri(file).AbsoluteUri);
        using (Process.Start(start))
        {
        }

        for (var i = 0; i < 150 && b.Desktop.Windows.Focused()?.Title.StartsWith(title, StringComparison.Ordinal) != true; i++)
            await Task.Delay(100);
        if (b.Desktop.Windows.All().FirstOrDefault(w => w.Title.StartsWith(title, StringComparison.Ordinal)) is { } window && window.Id != b.Desktop.Windows.Focused()?.Id)
            b.Desktop.Windows.Bring(window);
        // A browser that starts for the first time takes its time to say what stands in it.
        for (var i = 0; i < 40 && (b.Desktop.Windows.Focused() is not { } front || b.Desktop.Names!.Controls(front).All(c => !c.Name.Contains(reads, StringComparison.Ordinal))); i++)
            await Task.Delay(250);
    }

    private static (int Width, int Height) SizeOf(ReadOnlySpan<byte> png) =>
        (System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(png[16..]), System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(png[20..]));

    // A page as a chat's: many names, a picture that never rests, and a menu of its own.
    private const string Stream = """
        <!doctype html><meta charset=utf-8><title>Stream</title><style>body{margin:0;font:18px sans-serif}[role=menu]{position:absolute;background:#ddd;padding:8px;width:260px}[role=menu] div{padding:8px}</style>
        <nav id=n></nav><button>Watch the stream</button> <button id=t onclick="0">Plain text</button><br><canvas id=v width=1400 height=700></canvas>
        <div id=m role=menu hidden><div role=menuitem tabindex=-1>Mute the stream</div><div role=menuitem tabindex=-1>Pop out</div></div>
        <script>for(let i=1;i<60;i++)n.insertAdjacentHTML('beforeend',`<a href="#">Channel ${i}</a> `);const x=v.getContext('2d');
        setInterval(()=>{for(let i=0;i<28;i++)for(let j=0;j<14;j++){x.fillStyle=`hsl(${Math.random()*360},80%,50%)`;x.fillRect(i*50,j*50,50,50)}},33);
        oncontextmenu=e=>{if(e.target.id=='t')return;e.preventDefault();m.style.left=e.pageX+'px';m.style.top=e.pageY+'px';m.hidden=false;m.firstElementChild.focus()};
        m.onclick=()=>{m.hidden=true;document.querySelector('button').textContent='Muted'}</script>
        """;

    // A bar that crosses the page in two seconds, with the time beside it: a recording that runs at another speed shows it.
    private const string Clock = """
        <!doctype html><meta charset=utf-8><title>Clock</title><style>body{margin:0;font:40px sans-serif;background:#fff}#b{position:absolute;top:300px;width:60px;height:200px;background:#c33}</style>
        <p style="margin:40px">Runs: <span id=s></span></p><img alt="The card" width=600 height=300 style="position:absolute;top:560px;left:120px" src="data:image/svg+xml;utf8,<svg xmlns='http://www.w3.org/2000/svg' width='600' height='300'><rect width='600' height='300' fill='steelblue'/><circle cx='300' cy='150' r='100' fill='gold'><animate attributeName='cx' values='120;480;120' dur='2s' repeatCount='indefinite'/></circle></svg>"><div id=b></div>
        <script>const t0=performance.now();(function f(){const t=performance.now()-t0;b.style.left=(t%2000)/2000*1200+'px';s.textContent=(t/1000).toFixed(2);requestAnimationFrame(f)})()</script>
        """;

    public static Machine Machine { get; } = new()
    {
        Editor = "Notepad", EditorIs = "notepad", Files = "File Explorer", FilesIs = "explorer", Terminal = "Command Prompt", TerminalIs = "cmd",
        StartTerminal = () =>
        {
            using var _ = Process.Start(new ProcessStartInfo("cmd.exe") { UseShellExecute = true });
            return Task.CompletedTask;
        },
        Copied = () => PowerShell("[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false); Get-Clipboard -Raw"),
        CloseAll = () => PowerShell("Stop-Process -Name notepad,SystemSettings,cmd -Force -ErrorAction SilentlyContinue; (New-Object -ComObject Shell.Application).Windows() | ForEach-Object { $_.Quit() }"),
        More = RunAsync,
    };

    private static async Task RunAsync(Bench b)
    {
        var data = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        Browser[] browsers =
        [
            new("Edge", @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe", "msedge", Path.Combine(data, @"Microsoft\Edge\User Data")),
            new("Chrome", @"C:\Program Files\Google\Chrome\Application\chrome.exe", "chrome", Path.Combine(data, @"Google\Chrome\User Data")),
            new("Firefox", @"C:\Program Files\Mozilla Firefox\firefox.exe", "firefox", Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), @"Mozilla\Firefox\Profiles")),
        ];
        await DownloadChecks.RunAsync(b, browsers, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"));
        await NoticeChecks.RunAsync(b, browsers);
        await NoticeChecks.ReplyAsync(b, browsers, "Notepad");
        await HappeningChecks.RunAsync(b, browsers, new Doings(Command, "work-build", Letter, Match));
        await HappeningChecks.PersonAsync(b);

        await DeviceChecks.RunAsync(b, browsers, Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"), new Hands(
            // A program of the person's that writes for eight seconds, with a rest that is longer than a file has to stand still.
            file =>
            {
                var script = Path.Combine(Path.GetTempPath(), "slow-file.ps1");
                File.WriteAllText(script, $"$f=[IO.File]::Open('{file}','Create','Write','Read'); $f.WriteByte(1); $f.Flush(); Start-Sleep 5; $f.WriteByte(2); $f.Flush(); Start-Sleep 3; $f.Close()");
                Process.Start(new ProcessStartInfo("powershell.exe", $"-NoProfile -ExecutionPolicy Bypass -File {script}") { CreateNoWindow = true })!.Dispose();
            },
            // The printer "Office" is the machine's own, and writes a file.
            () => PowerShell("Get-PrintJob Office | Remove-PrintJob"),
            stop => PowerShell(stop ? "for($i=0;$i -lt 40 -and !($j=Get-PrintJob Office);$i++){Start-Sleep -m 50}; $j | Suspend-PrintJob" : "Get-PrintJob Office | Resume-PrintJob"),
            () => PowerShell("1..12000 | Out-Printer Office"),
            () => PowerShell("Get-PrintJob Office | Remove-PrintJob")) { StopsAfter = true });
        await b.Check("battery", () =>
        {
            b.Say(b.Desktop.Signs.Power!() is null, "a computer without a battery has none");
            return Task.CompletedTask;
        });

        // As from a prompt that a person opened.
        static void Command()
        {
            var script = Path.Combine(Path.GetTempPath(), "work-build.ps1");
            File.WriteAllText(script, "1..8 | % { \"building $_\"; Start-Sleep 1 }; exit 3");
            Process.Start(new ProcessStartInfo("cmd.exe", $"/c start cmd.exe /k powershell -NoProfile -ExecutionPolicy Bypass -File {script}") { UseShellExecute = true })!.Dispose();
        }

        static void Letter()
        {
            var file = Path.Combine(Path.GetTempPath(), "Letter.txt");
            File.WriteAllText(file, "Dear Ana,");
            var editor = Process.Start("notepad.exe", file);
            _ = Task.Delay(8000).ContinueWith(_ => editor.Kill(), TaskScheduler.Default);
        }

        static void Match()
        {
            var script = Path.Combine(Path.GetTempPath(), "match.ps1");
            File.WriteAllText(script, """
                Add-Type -AssemblyName System.Windows.Forms
                Add-Type 'using System; using System.Runtime.InteropServices; public static class F { [StructLayout(LayoutKind.Sequential)] struct I { public int S; public IntPtr H; public uint F, C, T; } [DllImport("user32")] static extern bool FlashWindowEx(ref I i); public static void Go(IntPtr h) { var i = new I { H = h, F = 2, C = 3 }; i.S = Marshal.SizeOf(i); FlashWindowEx(ref i); } }'
                $f = New-Object Windows.Forms.Form; $f.Text = 'Match found'; $f.WindowState = 'Minimized'; $f.Show(); $n = 0
                $t = New-Object Windows.Forms.Timer; $t.Interval = 5000; $t.add_Tick({ $script:n++; if ($script:n -eq 1) { [F]::Go($f.Handle) } elseif ($script:n -eq 3) { [Windows.Forms.Application]::Exit() } }); $t.Start(); [Windows.Forms.Application]::Run()
                """);
            Process.Start(new ProcessStartInfo("powershell.exe", $"-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File {script}") { UseShellExecute = false })!.Dispose();
        }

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
            await b.See("open-selected", b.Hands.PressAsync(call, "Enter", null, default));
            b.Say(b.Desktop.Windows.Focused()?.Title.Contains("double-click-me") == true, $"Enter opens the selected file (in front: {b.Desktop.Windows.Focused()?.Title})");
            await b.See("close", b.Hands.CloseAsync(call, null, default));
        });

        await b.Check("pointer", async () =>
        {
            // The recycle bin stands at the top left of an empty b.Desktop.
            var call = b.Ask();
            await b.See("show-desktop", b.Hands.PressAsync(call, "Win+D", null, default));
            await b.See("desktop", b.Hands.LookAtMonitorAsync(call, 1, default));
            await b.See("click", b.Hands.ClickAsync(call, "Recycle Bin", [45, 38, 45, 38], MouseButton.Left, 1, "Clicked.", null, default));
            var at = b.Desktop.Windows.At((int)(38 * b.Desktop.Screen.Monitors()[0].Bounds.Width / 1000.0), 40);
            b.Note($"under the pointer: {at}");
            await b.See("desktop-2", b.Hands.LookAtMonitorAsync(call, 1, default));
            await b.See("open-item", b.Hands.ClickAsync(call, "Recycle Bin", [45, 38, 45, 38], MouseButton.Left, 2, "Double-clicked.", null, default));
            b.Say(b.Desktop.Windows.Focused()?.Title == "Recycle Bin", $"a double click opens the recycle bin (in front: {b.Desktop.Windows.Focused()?.Title})");
            await b.See("close-bin", b.Hands.CloseAsync(call, null, default));
        });

        await b.Check("settings and switching", async () =>
        {
            var call = b.Ask();
            if (b.Desktop.Windows.All().All(w => w.Program != "notepad"))
                await b.See("a-notepad", b.Hands.OpenAsync(call, "Notepad", default));
            await b.See("settings", b.Hands.OpenAsync(call, "Settings", default));
            b.Say(b.Desktop.Windows.Focused()?.Title == "Settings", $"Settings is in front (it is {b.Desktop.Windows.Focused()?.Title})");
            await b.See("switch", b.Hands.SwitchAsync(call, "notepad", default));
            b.Say(b.Desktop.Windows.Focused()?.Program == "notepad", "a window is brought to the front");
            await b.See("switch-back", b.Hands.SwitchAsync(call, "Settings", default));
            b.Say(b.Desktop.Windows.Focused()?.Title == "Settings", "and the other again, without a click between");
            await PowerShell("(New-Object -ComObject Shell.Application).Windows() | ForEach-Object { $_.Quit() }");
            b.Computer("In front: 'Settings'", "notepad)");
            var closed = await b.See("close-settings", b.Hands.CloseAsync(call, null, default));
            b.Say(closed.Content.Contains("'Settings' (applicationframehost) was closed."), "a window that an action closed is told");
        });

        await b.Check("names", async () =>
        {
            var call = b.Ask();
            var calculator = await b.See("calculator", b.Hands.OpenAsync(call, "Calculator", default));
            b.Say(calculator.Content.Contains("Three") && calculator.Content.Contains("Display is 0"), "the calculator's keys and display come with its picture");
            // 37 times 48, by the names of the keys alone.
            foreach (var key in (string[])["Clear", "Three", "Seven", "Multiply by", "Four", "Eight", "Equals"])
                calculator = await b.See(key, b.Hands.ClickAsync(call, key, null, MouseButton.Left, 1, "Clicked.", null, default));
            b.Say(calculator.Content.Contains("Display is 1,776"), "keys clicked by name work out 37 times 48");
            await b.See("close-calculator", b.Hands.CloseAsync(call, null, default));

            await b.See("files", b.Hands.OpenAsync(call, "File Explorer", default));
            var once = await b.See("select-documents", b.Hands.ClickAsync(call, "Documents", null, MouseButton.Left, 1, "Clicked.", null, default));
            b.Say(once.Content.Contains("selected, and not opened"), "one click on a folder says it was not opened");
            await b.See("open-documents", b.Hands.ClickAsync(call, "Documents", null, MouseButton.Left, 2, "Double-clicked.", null, default));
            b.Say(b.Desktop.Windows.Focused()?.Title == "Documents", $"a double click by name opens it (in front: {b.Desktop.Windows.Focused()?.Title})");
            await b.See("close-files", b.Hands.CloseAsync(call, null, default));
        });

        await b.Check("bin", async () =>
        {
            // A question that somebody left open would stand together with the ones asked here.
            await PowerShell("Stop-Process -Name explorer -Force; Start-Sleep 3; if (-not (Get-Process explorer -ErrorAction SilentlyContinue)) { Start-Process explorer.exe; Start-Sleep 2 }");
            const string drives = @"HKCU:\Software\Microsoft\Windows\CurrentVersion\Explorer\BitBucket\Volume";
            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "bin-check");
            Directory.CreateDirectory(folder);
            var before = await PowerShell($"(Get-ChildItem {drives} | ForEach-Object {{ $_.GetValue('MaxCapacity') }})[0]");
            Task Set(string name, string value) => PowerShell($"Get-ChildItem {drives} | ForEach-Object {{ Set-ItemProperty $_.PSPath {name} {value} -Type DWord }}");
            Task<string> Binned(string name) => PowerShell($"@((New-Object -ComObject Shell.Application).NameSpace(10).Items() | Where-Object {{ $_.Name -like '{name}*' }}).Count");
            var call = b.Ask();
            async Task<string> Chosen(string name, long size = 5)
            {
                var path = Path.Combine(folder, name + ".txt");
                using (var file = File.Create(path))
                    file.SetLength(size);
                await b.See("folder-" + name, b.Hands.OpenPathAsync(call, folder, default));
                // Windows' own progress of the deletion before may stand in front still, and a folder lists a new file in its own time.
                for (var i = 0; i < 100 && !(b.Desktop.Windows.Focused() is { Title: "bin-check" } front && b.Desktop.Names!.Controls(front).Any(c => c.Name.StartsWith(name, StringComparison.Ordinal))); i++)
                    await Task.Delay(100);
                await b.See("chosen-" + name, b.Hands.ClickAsync(call, name, null, MouseButton.Left, 1, "Clicked.", null, default));
                return path;
            }

            // Windows' own question, opened past the agent, which has to be left alone.
            async Task Left(string what, string path, string shot)
            {
                var asked = await b.See(shot, b.Hands.LookAsync(call, default));
                b.Say(asked.Content.Contains("whether to delete for good"), $"{what}: the question is known for what it is (in front: {b.Desktop.Windows.Focused()?.Class})");
                var yes = await b.See(shot + "-yes", b.Hands.ClickAsync(call, "Yes", null, MouseButton.Left, 1, "Clicked.", null, default));
                var enter = await b.See(shot + "-enter", b.Hands.PressAsync(call, "Enter", null, default));
                b.Say(yes.IsError && enter.IsError && File.Exists(path), $"{what}: it is not answered with yes");
                await b.See(shot + "-escape", b.Hands.PressAsync(call, "Escape", null, default));
                b.Say(File.Exists(path) && !b.Desktop.Bin!.AsksToDeleteForGood(b.Desktop.Windows.Focused()!), $"{what}: Escape leaves the file");
            }

            try
            {
                var plain = await Chosen("plain");
                await b.See("delete", b.Hands.PressAsync(call, "Delete", null, default));
                b.Say(!File.Exists(plain) && (await Binned("plain")).Trim() != "0", "Delete moves a file to the bin");

                var kept = await Chosen("kept");
                var shift = await b.See("shift-delete", b.Hands.PressAsync(call, "Shift+Delete", null, default));
                b.Say(shift.IsError && File.Exists(kept), "Shift+Delete is refused");
                await PowerShell("(New-Object -ComObject WScript.Shell).SendKeys('+{DEL}'); Start-Sleep -Milliseconds 800");
                await Left("Shift+Delete by the person", kept, "asked");

                await Set("MaxCapacity", "10");
                var large = await Chosen("large", 200L << 20);
                await b.See("delete-large", b.Hands.PressAsync(call, "Delete", null, default));
                await Left("too large", large, "too-large");
                await Set("MaxCapacity", before.Trim());

                await Set("NukeOnDelete", "1");
                var off = await Chosen("off");
                var delete = await b.See("off-delete", b.Hands.PressAsync(call, "Delete", null, default));
                var control = await b.See("off-control", b.Hands.PressAsync(call, "Ctrl+D", null, default));
                await b.See("off-menu", b.Hands.ClickAsync(call, "off", null, MouseButton.Right, 1, "Right-clicked.", null, default));
                var menu = await b.See("off-menu-delete", b.Hands.ClickAsync(call, "Delete", null, MouseButton.Left, 1, "Clicked.", null, default));
                b.Say(delete.IsError && control.IsError && menu.IsError && File.Exists(off), $"with the bin off nothing deletes ({menu.Content})");
                await b.See("off-away", b.Hands.PressAsync(call, "Escape", null, default));
                await Set("NukeOnDelete", "0");

                await b.See("menu", b.Hands.ClickAsync(call, "off", null, MouseButton.Right, 1, "Right-clicked.", null, default));
                await b.See("menu-delete", b.Hands.ClickAsync(call, "Delete", null, MouseButton.Left, 1, "Clicked.", null, default));
                b.Say(!File.Exists(off) && (await Binned("off")).Trim() != "0", "and with it on, the menu's Delete moves it there");
            }
            finally
            {
                await Set("NukeOnDelete", "0");
                await Set("MaxCapacity", before.Trim());
                await PowerShell("(New-Object -ComObject Shell.Application).Windows() | ForEach-Object { $_.Quit() }; Start-Sleep -Milliseconds 300");
                Directory.Delete(folder, recursive: true);
            }
        });

        await b.Check("moments", async () =>
        {
            var call = b.Ask();
            await PowerShell("Stop-Process -Name SystemSettings -Force -ErrorAction SilentlyContinue");
            await b.See("settings-home", b.Hands.OpenAsync(call, "Settings", default));
            foreach (var page in (string[])["Personalization", "Colors", "Themes", "Home", "System", "Display", "Home", "Personalization"])
            {
                var shown = await b.See(page, b.Hands.ClickAsync(call, page, null, MouseButton.Left, 1, "Clicked.", null, default));
                await Task.Delay(1500);
                // What came later than the picture is what the model would not have seen.
                var again = await b.See(page + "-later", b.Hands.LookAsync(call, default));
                b.Say(shown.Pictures.Count == 1 && Names(shown) == Names(again), $"{page} is shown as it still is a second and a half later");
            }

            await b.See("close-settings", b.Hands.CloseAsync(call, null, default));
        });

        await b.Check("loading", async () =>
        {
            // A page that comes in two parts with the picture still in between, and a notice of its own a second and a half after that.
            using var site = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, 0);
            site.Start();
            _ = Task.Run(async () =>
            {
                while (true)
                {
                    using var one = await site.AcceptTcpClientAsync();
                    await using var line = one.GetStream();
                    var asked = new byte[4096];
                    var length = await line.ReadAsync(asked);
                    async Task Send(string text) { await line.WriteAsync(System.Text.Encoding.UTF8.GetBytes(text)); await line.FlushAsync(); }
                    if (!System.Text.Encoding.ASCII.GetString(asked, 0, length).StartsWith("GET /page", StringComparison.Ordinal)) { await Send("HTTP/1.1 404 No\r\nContent-Length: 0\r\nConnection: close\r\n\r\n"); continue; }
                    await Send("HTTP/1.1 200 OK\r\nContent-Type: text/html\r\nConnection: close\r\n\r\n<!doctype html><title>Slow</title><h1>Slow</h1><a href='#'>First part</a>" + new string(' ', 4096));
                    await Task.Delay(2500);
                    await Send(string.Concat(Enumerable.Range(1, 80).Select(i => $"<a href='#'>Link number {i}</a> "))
                        + "<p style='margin-top:3000px'><a href='#'>Last part</a><script>setTimeout(() => document.body.insertAdjacentHTML('beforeend', \"<div role=dialog aria-label='Your privacy' style='position:fixed;inset:30%;background:#cde'>Cookies? <button>Refuse</button></div>\"), 1500)</script>");
                }
            });
            var call = b.Ask();
            var shown = await b.See("slow", b.Hands.OpenAddressAsync(call, $"http://127.0.0.1:{((System.Net.IPEndPoint)site.LocalEndpoint).Port}/page", default));
            b.Say(shown.Content.Contains("Link number 40"), "a page that comes in parts is shown whole");
            await Task.Delay(2500);
            var late = await b.See("late", b.Hands.ClickAsync(call, "First part", null, MouseButton.Left, 1, "Clicked.", null, default));
            b.Say(late.Content.Contains("has opened since your picture"), "a notice that came after the picture is shown before anything is clicked");
            b.Say(late.Content.Contains("In front, the dialog \"Your privacy\":\nButtons: Refuse\nBehind it:"), "and is the first in the list, past 80 links");
            b.Say(late.Content.Contains("You have read this page only to here"), "a page longer than its window is said to go on");
            await b.See("to-its-end", b.Hands.PressAsync(call, "Ctrl+End", null, default));
            b.Say(!(await b.See("at-its-end", b.Hands.LookAsync(call, default))).Content.Contains("goes on below"), "and not at its end");
            await b.See("close-slow", b.Hands.PressAsync(call, "Ctrl+W", null, default));
        });

        await b.Check("pages", async () =>
        {
            await PowerShell("Get-Process msedge -ErrorAction SilentlyContinue | Stop-Process -Force");
            var took = new Dictionary<string, long>();
            foreach (var page in (string[])["moving", "still"])
            {
                var file = Path.Combine(b.Folder, page + ".html");
                File.WriteAllText(file, Page(page, moves: page == "moving"));
                var call = b.Ask();
                var shown = await b.See(page, b.Hands.OpenPathAsync(call, file, default));
                b.Say(!shown.Content.Contains("goes on below"), $"a page that is seen whole does not go on: {page}");
                b.Say(shown.Content.Contains("Do nothing"), $"a page just opened comes with its names: {page}");
                await b.See("nothing", b.Hands.ClickAsync(call, "Do nothing", null, MouseButton.Left, 1, "Clicked.", null, default));
                var nothing = await b.See("nothing-again", b.Hands.ClickAsync(call, "Do nothing", null, MouseButton.Left, 1, "Clicked.", null, default));
                b.Say(nothing.Pictures.Count == 0, $"a click that did nothing is said so: {page}");
                var watch = Stopwatch.StartNew();
                for (var i = 1; i <= 10; i++)
                {
                    var from = watch.ElapsedMilliseconds;
                    await b.Hands.ClickAsync(call, $"Count {i}", null, MouseButton.Left, 1, "Clicked.", null, default);
                    b.Note($"click {i}: {watch.ElapsedMilliseconds - from} ms");
                }

                took[page] = watch.ElapsedMilliseconds;
                var counted = await b.See("counted", b.Hands.LookAsync(call, default));
                b.Say(counted.Content.Contains("Counted 10"), $"each of ten clicks arrives: {page}");
            }

            b.Say(took["moving"] < took["still"] * 1.5, $"ten clicks take about as long beside a moving picture, {took["moving"]} ms, as on a still page, {took["still"]} ms");
            var last = b.Ask();
            await b.See("close-pages", b.Hands.CloseAsync(last, null, default));
        });

        await b.Check("tabs", async () =>
        {
            using var site = new System.Net.HttpListener();
            site.Prefixes.Add("http://localhost:8124/");
            site.Start();
            _ = Task.Run(async () =>
            {
                while (true)
                {
                    var one = await site.GetContextAsync();
                    var page = one.Request.Url!.AbsolutePath.Trim('/');
                    // A page that plays is titled as its song.
                    var text = System.Text.Encoding.UTF8.GetBytes($"<!doctype html><title>Page {page}</title><h1>This is {page}</h1>" + (page == "music/liked" ? "<script>setTimeout(() => document.title = 'Some Song', 300)</script>" : ""));
                    one.Response.ContentType = "text/html";
                    try { await one.Response.OutputStream.WriteAsync(text); one.Response.Close(); } catch (System.Net.HttpListenerException) { }
                }
            });
            foreach (var (browser, program) in Browsers)
            {
                await PowerShell("Get-Process msedge,firefox -ErrorAction SilentlyContinue | Stop-Process -Force");
                bool At(ToolOutcome shown, string page) => shown.Content.Contains($"localhost:8124/{page}\"", StringComparison.Ordinal);
                int Tabs() => b.Desktop.Windows.Focused() is { } front ? b.Desktop.Names!.Controls(front).Count(c => c.Kind == ControlKind.Tab) : 0;
                foreach (var page in (string[])["one", "music/liked", "two"])
                {
                    var title = page == "music/liked" ? "Some Song" : $"Page {page}";
                    await Browse(b, program, "http://localhost:8124/" + page, title, title);
                }

                var call = b.Ask();
                await b.See(browser, b.Hands.SwitchAsync(call, browser == "edge" ? "msedge" : browser, default));
                var tabs = Tabs();
                foreach (var page in (string[])["music/liked", "one", "music/liked"])
                {
                    var watch = Stopwatch.StartNew();
                    var shown = await b.See($"{browser}-tab", b.Hands.OpenAddressAsync(call, "http://localhost:8124/" + page, default));
                    b.Say(shown.Content.Contains("open in a tab already") && At(shown, page) && Tabs() == tabs, $"{browser}: the tab of {page} is found among {tabs}, in {watch.ElapsedMilliseconds - 200} ms");
                }

                var same = await b.See($"{browser}-same", b.Hands.OpenAddressAsync(call, "localhost:8124/music/liked", default));
                b.Say(same.Content.EndsWith("The window in front did not change.") && Tabs() == tabs, $"{browser}: the page in front stays");
                var fresh = await b.See($"{browser}-new", b.Hands.OpenAddressAsync(call, "http://localhost:8124/absent", default));
                // Windows asks which browser is meant after one was installed, and shows no page until a person has said.
                if (fresh.Content.Contains("(openwith)"))
                {
                    b.Note("Windows asks which browser is meant, so the new page is not judged");
                    await PowerShell("Get-Process OpenWith -ErrorAction SilentlyContinue | Stop-Process -Force");
                }
                else
                {
                    b.Say(!fresh.Content.Contains("in a tab already") && At(fresh, "absent"), $"{browser}: a page that is not open is opened");
                    await b.Hands.SwitchAsync(call, browser == "edge" ? "msedge" : browser, default);
                    var open = Tabs();
                    var back = await b.See($"{browser}-back", b.Hands.OpenAddressAsync(call, "http://localhost:8124/music/liked", default));
                    b.Say(back.Content.Contains("open in a tab already") && At(back, "music/liked") && Tabs() == open, $"{browser}: and the page that was in front is still in its tab");
                }
            }

            await PowerShell("Get-Process msedge,firefox -ErrorAction SilentlyContinue | Stop-Process -Force");
        });

        await b.Check("menus", async () =>
        {
            foreach (var (browser, program) in Browsers)
            {
                var file = Path.Combine(b.Folder, "stream.html");
                File.WriteAllText(file, Stream);
                var call = b.Ask();
                await Browse(b, program, file, "Stream", "Channel 7");
                await b.See(browser, b.Hands.LookAsync(call, default));
                foreach (var (thing, wants) in ((string, string)[])[("Watch the stream", "Mute the stream"), ("Plain text", browser == "edge" ? "Print" : "Select All")])
                {
                    var watch = Stopwatch.StartNew();
                    var menu = await b.See($"{browser}-{(thing[0] == 'W' ? "own" : "browser")}-menu", b.Hands.ClickAsync(call, thing, null, MouseButton.Right, 1, "Right-clicked.", null, default));
                    var took = watch.ElapsedMilliseconds - 200;
                    var (width, height) = menu.Pictures.Count == 0 ? (0, 0) : SizeOf(menu.Pictures[0].Bytes.Span);
                    b.Say(menu.Content.Contains(wants), $"{browser}: the menu of '{thing}' is read, in {took} ms");
                    b.Say(width is > 0 and < 1200 && height < 1500 && !menu.Content.Contains("Channel 7"), $"{browser}: and shown alone, {width} x {height}");
                    var after = thing[0] == 'W'
                        ? await b.See("mute", b.Hands.ClickAsync(call, wants, null, MouseButton.Left, 1, "Clicked.", null, default))
                        : await b.See("away", b.Hands.PressAsync(call, "Escape", null, default));
                    b.Say(after.Content.Contains("Channel 7") && !after.Content[after.Content.IndexOf("<on_screen>", StringComparison.Ordinal)..].Contains(wants), $"{browser}: once it is closed the window is shown again");
                    b.Say(!menu.Content.Contains(wants + " #"), $"{browser}: nothing in it is told twice");
                    if (thing[0] == 'W')
                        b.Say(b.Desktop.Names!.Controls(b.Desktop.Windows.Focused()!).Any(c => c.Name == "Muted"), $"{browser}: and what was clicked in it was done");
                }

                await b.See("close-stream", b.Hands.CloseAsync(call, null, default));
            }

            var last = b.Ask();
            await b.See("notepad", b.Hands.OpenAsync(last, "Notepad", default));
            var file2 = await b.See("file-menu", b.Hands.PressAsync(last, "Alt+F", null, default));
            b.Say(file2.Pictures.Count == 1 && SizeOf(file2.Pictures[0].Bytes.Span).Width < 900 && file2.Content.Contains("Save As"), "a program's own menu is shown alone");
            await b.See("file-escape", b.Hands.PressAsync(last, "Escape", null, default));
            await b.See("close-notepad", b.Hands.CloseAsync(last, null, default));
        });

        await b.Check("media", async () =>
        {
            foreach (var (browser, program) in Browsers)
            {
                var file = Path.Combine(b.Folder, "songs.html");
                File.WriteAllText(file, EveryDesktop.Songs);
                var call = b.Ask();
                await Browse(b, program, file, "Songs", "Start the music");
                await b.See(browser, b.Hands.LookAsync(call, default));
                await b.See("start", b.Hands.ClickAsync(call, "Start the music", null, MouseButton.Left, 1, "Clicked.", null, default));
                for (var i = 0; i < 30 && b.Desktop.Media!.Now().Count == 0; i++)
                    await Task.Delay(100);
                foreach (var playing in b.Desktop.Media!.Now())
                    b.Note(playing.ToString());
                b.Computer("Playing: 'Song 1' by Tester, in ");
                foreach (var (act, said) in ((string, string)[])[("next", "Now playing 'Song 2'"), ("previous", "Now playing 'Song 1'"), ("pause", "Paused 'Song 1'"), ("play", "Now playing 'Song 1'")])
                {
                    var watch = Stopwatch.StartNew();
                    var came = await b.See(act, b.Hands.MediaAsync(call, act, null, default));
                    b.Say(came.Content.Contains(said), $"{browser}: {act}, in {watch.ElapsedMilliseconds - 200} ms");
                }

                await b.See("close-songs", b.Hands.CloseAsync(call, null, default));
                await Task.Delay(500);
            }

            b.Say((await b.See("nothing-plays", b.Hands.MediaAsync(b.Ask(), "pause", null, default))).Content.Contains("Nothing on this computer plays"), "with nothing playing it says so");
        });

        await b.Check("capture", async () =>
        {
            foreach (var (browser, program) in Browsers)
            {
                var file = Path.Combine(b.Folder, "clock.html");
                File.WriteAllText(file, Clock);
                var call = b.Ask();
                await Browse(b, program, file, "Clock", "Runs");
                var window = b.Desktop.Windows.Focused()!;
                await b.See(browser, b.Hands.LookAsync(call, default));
                b.Note($"shapes: {string.Join("; ", b.Desktop.Names!.Shapes(window))}");

                using (var film = b.Desktop.Screen.Film(window.Bounds, 1920, 1080))
                {
                    // Fresh pictures of a page that never rests.
                    film.Take(window.Bounds);
                    const int many = 40;
                    var watch = Stopwatch.StartNew();
                    for (var i = 0; i < many; i++)
                    {
                        film.Take(window.Bounds);
                        await Task.Delay(1);
                    }

                    b.Note($"a picture of {window.Bounds.Width}x{window.Bounds.Height} takes {watch.Elapsed.TotalMilliseconds / many:0.0} ms");
                }

                // From outside a person sees the outline and the red dot; the recording has neither.
                var recording = b.Hands.CaptureAsync(call, "this", "video", null, 6, null, default);
                await Task.Delay(1500);
                b.Signal($"screen-{browser}");
                var video = await b.See("video", recording);
                b.Say(video.Content.Contains("Recorded 6 seconds of the page 'Clock'") && new FileInfo(Saved(video)).Length > 20_000, $"{browser}: the page is recorded");
                File.Copy(Saved(video), Path.Combine(b.Folder, browser + ".mp4"));

                var card = await b.See("card", b.Hands.CaptureAsync(call, "part", "gif", BoxOf(b, window, "The card", 40), 2, null, default));
                b.Say(card.Content.Contains("'The card'"), $"{browser}: a box with its top off is the picture it was meant for");
                if (card.Content.Contains(".gif"))
                    File.Copy(Saved(card), Path.Combine(b.Folder, browser + ".gif"));
                b.Say((await b.See("window", b.Hands.CaptureAsync(call, "window", "picture", null, null, null, default))).Content.Contains("the window 'Clock"), $"{browser}: its window is captured");
                b.Say((await b.See("monitor", b.Hands.CaptureAsync(call, "monitor", "picture", null, null, null, default))).Content.Contains("the whole monitor"), $"{browser}: so is the monitor");
                await b.See("close-clock", b.Hands.CloseAsync(call, null, default));
                await Task.Delay(500);
            }

            static string Saved(ToolOutcome came) => System.Text.RegularExpressions.Regex.Match(came.Content, @": (\w:\\.*?\.(mp4|gif|png)), ").Groups[1].Value;

            // A box on the picture of the window, with its top further down than it is.
            static int[] BoxOf(Bench b, WindowInfo window, string name, int down)
            {
                var (at, whole) = (b.Desktop.Names!.Shapes(window).First(s => s.Name == name).Area, window.Bounds);
                return [(at.Y - whole.Y) * 1000 / whole.Height + down, (at.X - whole.X) * 1000 / whole.Width, (at.Bottom - whole.Y) * 1000 / whole.Height, (at.Right - whole.X) * 1000 / whole.Width];
            }
        });

        await b.Check("clipboard", async () =>
        {
            static string Number(ToolOutcome came) => System.Text.RegularExpressions.Regex.Match(came.Content, @"clipboard as (\d+)").Groups[1].Value;
            const string harbour = "The harbour was first built in 1702, by hand.";
            async Task Persons(string text) { await PowerShell($"Set-Clipboard -Value '{text}'"); await Task.Delay(300); }
            async Task<string> Person() => (await PowerShell("[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false); Get-Clipboard -Raw")).Trim();
            await PowerShell("Stop-Process -Name notepad,wordpad,mspaint -Force -ErrorAction SilentlyContinue");
            var folder = Directory.CreateDirectory(Path.Combine(b.Folder, "kept")).FullName;

            // A text that is selected in one program and pasted in another, with the person's own clipboard as it was.
            var call = b.Ask();
            await Persons("of the person");
            await b.See("notepad", b.Hands.OpenAsync(call, "Notepad", default));
            await b.See("type", b.Hands.TypeAsync(call, harbour, null, null, null, default));
            var chosen = await b.See("select", b.Hands.PressAsync(call, "Ctrl+A", null, default));
            b.Say(chosen.Content.Contains($", {harbour.Length} characters: \"{harbour}"), "Notepad: what is selected goes in by itself");
            b.Say(await Person() == "of the person", "and the person's clipboard is untouched");
            await b.See("wordpad", b.Hands.OpenAsync(call, "WordPad", default));
            var pasted = await b.See("paste-text", b.Hands.PasteAsync(call, Number(chosen), null, null, null, default));
            b.Say(pasted.Content.Contains($"Pasted {Number(chosen)}"), "WordPad takes the text");
            var bold = await b.See("bold", b.Hands.ClickAsync(call, "Bold", null, MouseButton.Left, 1, "Clicked.", null, default));
            b.Say(bold.Content.StartsWith("Clicked 'Bold'") && !bold.Content.Contains("That pasted") && await Person() == "of the person", "a button that pastes nothing says nothing of it, and the person's clipboard is theirs");
            var read = await b.See("read-back", b.Hands.PressAsync(call, "Ctrl+A", null, default));
            b.Say(read.Content.Contains(harbour), "and holds it");
            b.Say(await Person() == "of the person", "the person's clipboard is theirs again");

            await b.See("to-the-start", b.Hands.PressAsync(call, "Ctrl+Home", "notepad", default));
            b.Say(b.Desktop.Names!.CursorAtStart(b.Desktop.Windows.Focused()!), "Notepad: the cursor is known to stand before the first word");
            b.Say((await b.See("paste-nowhere", b.Hands.PasteAsync(call, "person", null, null, null, default))).Content.Contains("nothing was pasted yet"), "and it is asked where a thing goes");
            await b.See("to-the-end", b.Hands.PressAsync(call, "Ctrl+End", null, default));
            b.Say(!b.Desktop.Names!.CursorAtStart(b.Desktop.Windows.Focused()!), "and at the end that it does not");
            b.Say((await b.See("paste-persons", b.Hands.PasteAsync(call, "person", null, "the last line", "notepad", default))).Content.Contains("of the person"), "what the person copied is pasted, on a line of its own");
            b.Say(await Person() == "of the person", "and stays theirs");
            await b.See("wordpad-again", b.Hands.SwitchAsync(call, "wordpad", default));

            // What is captured, into a document, a drawing, a folder and a field that takes none.
            var picture = await b.See("capture", b.Hands.CaptureAsync(call, "window", "picture", null, null, null, default));
            b.Say(picture.Content.Contains("It is in your clipboard as "), "a capture goes in by itself");
            await b.See("end", b.Hands.PressAsync(call, "Ctrl+End", null, default));
            b.Say((await b.See("paste-picture-wordpad", b.Hands.PasteAsync(call, Number(picture), null, null, null, default))).Content.Contains($"Pasted {Number(picture)}"), "WordPad takes the picture");
            b.Say((await b.See("paste-button", b.Hands.ClickAsync(call, "Paste #1", null, MouseButton.Left, 1, "Clicked.", "wordpad", default))).Content.Contains($"That pasted {Number(picture)}"), "WordPad's own button pastes the newest thing");
            await b.See("paint", b.Hands.OpenAsync(call, "Paint", default));
            b.Say((await b.See("paste-picture-paint", b.Hands.PasteAsync(call, Number(picture), null, null, null, default))).Content.Contains($"Pasted {Number(picture)}"), "Paint takes the picture");
            await b.See("folder", b.Hands.OpenPathAsync(call, folder, default));
            await b.See("paste-picture-folder", b.Hands.PasteAsync(call, Number(picture), null, null, null, default));
            await Task.Delay(500);
            b.Say(Directory.GetFiles(folder, "*.png").Length == 1, "a folder takes its file");
            var refused = await b.See("paste-picture-notepad", b.Hands.PasteAsync(call, Number(picture), null, null, "notepad", default));
            b.Say(refused.Content.Contains("did not take the picture"), "Notepad takes none, which is said");

            var other = Directory.CreateDirectory(Path.Combine(b.Folder, "other")).FullName;
            File.WriteAllText(Path.Combine(other, "tickets.txt"), "two");
            foreach (var (browser, program) in Browsers)
            {
                var file = Path.Combine(b.Folder, "chat.html");
                File.WriteAllText(file, Chat);
                call = b.Ask();
                await Browse(b, program, file, "Chat", "Message");
                await b.See(browser, b.Hands.LookAsync(call, default));
                b.Say((await b.See("paste-chat-text", b.Hands.PasteAsync(call, Number(chosen), "Message", null, null, default))).Content.Contains("into 'Message"), $"{browser}: a field takes the text");
                await b.See("paste-chat-picture", b.Hands.PasteAsync(call, Number(picture), "Message", null, null, default));
                await b.See("paste-chat-file", b.Hands.PasteAsync(call, Path.Combine(other, "tickets.txt"), "Message", null, null, default));
                b.Say(b.Desktop.Names!.Controls(b.Desktop.Windows.Focused()!).Any(c => c.Name.StartsWith("Message") && c.Value == harbour), $"{browser}: what was written there stays");
                b.Note($"{browser} was given: {b.Desktop.Windows.Focused()?.Title}");
                b.Say(b.Desktop.Windows.Focused()?.Title.Contains("Chat text | file image/png | file text/plain") == true, $"{browser}: a page is given the text, then the picture once, then the file");
                await b.See("click-page", b.Hands.ClickAsync(call, "the empty part of the page", [700, 500, 720, 520], MouseButton.Left, 1, "Clicked.", null, default));
                var all = await b.See("select-page", b.Hands.PressAsync(call, "Ctrl+A", null, default));
                b.Say(all.Content.Contains("In your clipboard as"), $"{browser}: what is selected on a page goes in");
                var copied = await b.See("copy-page", b.Hands.PressAsync(call, "Ctrl+C", null, default));
                b.Say(copied.Content.Contains("In your clipboard as"), $"{browser}: what is copied goes in");
                b.Say((await Person()).Contains("Harbour history"), $"{browser}: and is the person's, when nothing was pasted since");
                await Persons("of the person");
                await b.See("close-chat", b.Hands.CloseAsync(call, null, default));
                await Task.Delay(500);
            }

            var again = new TheKrystalShip.Desktop.Clipboards.ClipboardHistory(Path.Combine(b.Folder, "clipboard"), TimeProvider.System).Told();
            b.Note(again);
            b.Say(again.Contains("tickets.txt") && again.Contains(harbour), "all of it is there after a restart");
            await PowerShell("Stop-Process -Name notepad,wordpad,mspaint -Force -ErrorAction SilentlyContinue");
        });

        await b.Check("clipboard files", async () =>
        {
            await PowerShell("Set-Clipboard -Value 'of the person'");
            var (from, to) = (Directory.CreateDirectory(Path.Combine(b.Folder, "from here")).FullName, Directory.CreateDirectory(Path.Combine(b.Folder, "to there")).FullName);
            File.WriteAllText(Path.Combine(from, "tickets.txt"), "two");
            File.WriteAllText(Path.Combine(from, "map.txt"), "north");
            var call = b.Ask();
            foreach (var (keys, name) in ((string, string)[])[("Ctrl+X", "tickets"), ("Ctrl+C", "map")])
            {
                await b.See("from", b.Hands.OpenPathAsync(call, from, default));
                await b.See("choose", b.Hands.ClickAsync(call, name, null, MouseButton.Left, 1, "Clicked.", null, default));
                b.Say((await b.See("take", b.Hands.PressAsync(call, keys, null, default))).Content.Contains($"the file '{name}.txt'"), $"{keys} on a file puts it in");
                await b.See("to", b.Hands.OpenPathAsync(call, to, default));
                await b.See("put", b.Hands.PressAsync(call, "Ctrl+V", null, default));
                await Task.Delay(500);
            }

            b.Say(File.Exists(Path.Combine(to, "tickets.txt")) && !File.Exists(Path.Combine(from, "tickets.txt")), "what was cut is moved");
            b.Say(File.Exists(Path.Combine(to, "map.txt")) && File.Exists(Path.Combine(from, "map.txt")), "what was copied is copied");
            b.Say((await PowerShell("Get-Clipboard -Raw")).Trim() == "of the person", "the person's clipboard is theirs again");
        });

        // Every line of Notes/, done as it says.
        await b.Check("notes", async () =>
        {
            var call = b.Ask();
            var home = Directory.CreateDirectory(Path.Combine(b.Folder, "home")).FullName;
            File.WriteAllText(Path.Combine(home, "tickets.txt"), "two");
            File.WriteAllText(Path.Combine(home, "map.txt"), "north");
            Task<ToolOutcome> Press(string keys) => b.See(keys.Replace('+', '-').ToLowerInvariant(), b.Hands.PressAsync(call, keys, null, default));
            Task<ToolOutcome> Type(string text, string? below = null) => b.See("type", b.Hands.TypeAsync(call, text, null, below, null, default));
            Task<ToolOutcome> Choose(string name) => b.See("choose", b.Hands.ClickAsync(call, name, null, MouseButton.Left, 1, "Clicked.", null, default));
            async Task<bool> Becomes(Func<bool> so) { for (var i = 0; i < 30 && !so(); i++) await Task.Delay(100); return so(); }
            string In(params string[] parts) => Path.Combine([home, .. parts]);

            var opened = await b.See("home", b.Hands.OpenPathAsync(call, home, default));
            b.Say(opened.Content.Contains("To move a file into another folder"), "File Explorer brings its note");
            await Press("Ctrl+Shift+N");
            await Type("Trip");
            await Press("Enter");
            b.Say(await Becomes(() => Directory.Exists(In("Trip"))), "a new folder is made");
            await Choose("tickets");
            await Press("Ctrl+X");
            b.Say((await b.See("trip", b.Hands.OpenPathAsync(call, In("Trip"), default))).Content.Contains("is cut and not pasted yet"), "what waits to be pasted is said");
            await Press("Ctrl+V");
            b.Say(await Becomes(() => File.Exists(In("Trip", "tickets.txt")) && !File.Exists(In("tickets.txt"))), "a file is moved");
            await b.See("home-again", b.Hands.OpenPathAsync(call, home, default));
            await Choose("map");
            await Press("Ctrl+C");
            b.Say((await Press("Ctrl+V")).Content.Contains("nothing was pasted") && Directory.GetFiles(home, "map*").Length == 1, "a file is not pasted beside itself");
            await Choose("Trip");
            b.Say((await Press("Ctrl+V")).Content.Contains("Opened the folder 'Trip'."), "a folder that is chosen is opened for it");
            b.Say(await Becomes(() => File.Exists(In("Trip", "map.txt"))) && File.Exists(In("map.txt")), "a file is copied");
            await Choose("map");
            await Press("F2");
            await Type("plan");
            await Press("Enter");
            b.Say(await Becomes(() => Directory.GetFiles(In("Trip"), "plan*").Length == 1), "a file is renamed");
            await Press("Ctrl+Z");
            b.Say(await Becomes(() => File.Exists(In("Trip", "map.txt"))), "and Ctrl+Z undoes it");

            await b.See("notepad", b.Hands.OpenAsync(call, "Notepad", default));
            await Type("one\ntwo\nthree");
            string Held() => (b.Desktop.Names!.Controls(b.Desktop.Windows.Focused()!).First(c => c.Focused).Value ?? "").ReplaceLineEndings("\n");
            await Press("Ctrl+Home");
            await Press("End");
            await Type("!");
            b.Say(Held() == "one!\ntwo\nthree", "End is the end of the line");
            await Press("Ctrl+End");
            await Type("!");
            b.Say(Held() == "one!\ntwo\nthree!", "Ctrl+End is the end of the document");
            await Press("Ctrl+Home");
            await Type("four", "the last line");
            b.Say(Held() == "one!\ntwo\nthree!\nfour", "a line goes to the end");
            await Press("Ctrl+A");
            await Type("new");
            b.Say(Held() == "new", "the whole text is replaced");
            await Press("Ctrl+Z");
            b.Say(Held() != "new", "and Ctrl+Z undoes it");

            foreach (var (browser, program) in Browsers)
            {
                foreach (var name in (string[])["First", "Second"])
                    File.WriteAllText(In(name + ".html"), $"<!doctype html><meta charset=utf-8><title>{name}</title><h1>{name} page</h1><a href=Second.html>Go on</a>");
                await Browse(b, program, In("First.html"), "First", "Go on");
                bool Shows(string title) => b.Desktop.Windows.Focused()?.Title.StartsWith(title, StringComparison.Ordinal) == true;
                b.Say((await b.See(browser, b.Hands.LookAsync(call, default))).Content.Contains("To take the whole text of a web page"), $"{browser} brings its note");
                b.Say((await Press("Ctrl+A")).Content.Contains("First page"), $"{browser}: the whole text is taken");
                await Choose("Go on");
                await Becomes(() => Shows("Second"));
                await Press("Alt+Left");
                b.Say(await Becomes(() => Shows("First")), $"{browser}: Alt+Left goes back");
                await Press("Ctrl+T");
                await Type(new Uri(In("Second.html")).AbsoluteUri);
                await Press("Enter");
                await Becomes(() => Shows("Second"));
                await Press("Ctrl+W");
                b.Say(await Becomes(() => Shows("First")), $"{browser}: Ctrl+W closes the tab in front");
                await Press("Ctrl+Shift+T");
                b.Say(await Becomes(() => Shows("Second")), $"{browser}: Ctrl+Shift+T opens it again");
                await b.See("close", b.Hands.CloseAsync(b.Ask(), null, default));
            }

            await PowerShell("Stop-Process -Name notepad -Force -ErrorAction SilentlyContinue");
        });

        await b.Check("scrolling", async () =>
        {
            await PowerShell("Get-Process msedge -ErrorAction SilentlyContinue | Stop-Process -Force");
            string Lines(string of, int count) => string.Concat(Enumerable.Range(1, count).Select(i => $"<p>{of} {i}</p>"));
            const string head = "<!doctype html><meta charset=utf-8><style>body{margin:0;font:16px sans-serif}p{margin:14px}</style>";
            foreach (var (name, body, scrolls) in ((string, string, string)[])
            [
                ("long page", Lines("Line", 200), "long page"),
                ("list at the side", $"<div style='display:flex;height:100vh'><div tabindex=0 aria-label=Messages style='width:30%;overflow:auto'>{Lines("Message", 200)}</div><h1>Pick one</h1></div>", "Messages"),
                ("two parts", $"<div style='display:flex;height:100vh'><div tabindex=0 aria-label=Folders style='width:25%;overflow:auto'>{Lines("Folder", 200)}</div><div tabindex=0 aria-label=Letter style='flex:1;overflow:auto'>{Lines("Line", 200)}</div></div>", "Letter"),
                ("box in a page", $"{Lines("Intro", 8)}<div tabindex=0 aria-label=Terms style='height:420px;overflow:auto'>{Lines("Clause", 100)}</div>{Lines("Line", 100)}", "box in a page"),
            ])
            {
                var file = Path.Combine(b.Folder, name.Replace(' ', '-') + ".html");
                File.WriteAllText(file, $"{head}<title>{name}</title>{body}");
                var call = b.Ask();
                await b.See(name, b.Hands.OpenPathAsync(call, file, default));
                ScrollPart Part() => b.Desktop.Names!.Scrolling(b.Desktop.Windows.Focused()!).First(p => p.Name.StartsWith(scrolls, StringComparison.Ordinal));
                foreach (var turn in (string[])["down", "down again"])
                {
                    var before = Part();
                    var watch = Stopwatch.StartNew();
                    await b.See($"{name} {turn}", b.Hands.ScrollAsync(call, "down", null, default));
                    var share = (Part().Above - before.Above) / before.Area.Height;
                    b.Say(share is > 0.6 and <= 1, $"{name}, {turn}: one page goes on by {share:0.00} of what shows, in {watch.ElapsedMilliseconds} ms");
                }

                await b.See("close-" + name, b.Hands.CloseAsync(call, null, default));
            }

            var text = Path.Combine(b.Folder, "long.txt");
            File.WriteAllText(text, string.Join("\r\n", Enumerable.Range(1, 120).Select(i => $"Line {i}")));
            var last = b.Ask();
            await b.See("long-text", b.Hands.OpenPathAsync(last, text, default));
            var said = "";
            for (var i = 0; i < 20 && !said.Contains("nothing further") && !said.Contains("Nothing scrolls"); i++)
                said = (await b.See($"text-{i}", b.Hands.ScrollAsync(last, "down", null, default))).Content;
            b.Say(said.Contains("nothing further") || said.Contains("Nothing scrolls"), $"a text is read to its end, which is said: {said}");
            await b.See("close-text", b.Hands.CloseAsync(last, null, default));
        });

        await b.Check("renaming", async () =>
        {
            var folder = Path.Combine(b.Folder, "renaming");
            Directory.CreateDirectory(folder);
            var call = b.Ask();
            await b.See("open-folder", b.Hands.OpenPathAsync(call, folder, default));
            foreach (var (name, field) in ((string, string?)[])[("Trip", "Name"), ("Boat", "New folder"), ("Train", null)])
            {
                await b.See("new-folder", b.Hands.PressAsync(call, "Ctrl+Shift+N", null, default));
                await b.See("rename-" + name, b.Hands.TypeAsync(call, name, field, null, null, default));
                await b.See("enter", b.Hands.PressAsync(call, "{Enter}", null, default));
                b.Say(Directory.Exists(Path.Combine(folder, name)), $"a new folder takes its name, typed into {field ?? "no field by name"}: {string.Join(", ", Directory.GetDirectories(folder).Select(Path.GetFileName))}");
            }

            await b.See("close-folder", b.Hands.CloseAsync(call, null, default));
        });

        await b.Check("typing", async () =>
        {
            var text = string.Join(' ', Enumerable.Range(0, 120).Select(i => $"Word {i:000}."));
            var file = Path.Combine(b.Folder, "typing.html");
            File.WriteAllText(file, "<!doctype html><title>typing</title><input aria-label=Name><br><input aria-label=Day maxlength=4><br><input aria-label=Secret type=password><br><textarea aria-label=Letter rows=20 cols=80></textarea>");
            foreach (var where in (string[])["Notepad", "WordPad", file])
            {
                var call = b.Ask();
                await b.See("open-to-type", where == file ? b.Hands.OpenPathAsync(call, where, default) : b.Hands.OpenAsync(call, where, default));
                var watch = Stopwatch.StartNew();
                var typed = await b.See("typed", b.Hands.TypeAsync(call, text, where == file ? "Letter" : null, null, null, default));
                b.Note($"{(double)watch.ElapsedMilliseconds / text.Length:0.0} ms a character");
                await b.Hands.PressAsync(call, "Ctrl+A", null, default);
                await b.Hands.PressAsync(call, "Ctrl+C", null, default);
                var arrived = (await PowerShell("Get-Clipboard -Raw")).TrimEnd();
                b.Say(arrived == text, $"{text.Length} characters arrive as they were typed ({arrived.Length} did): {where}");
                // WordPad gives no value for its page.
                b.Say(typed.Content.StartsWith("Typed it", StringComparison.Ordinal) && !typed.Content.Contains(" now"), "and the answer does not doubt it");
                if (where != file)
                {
                    await PowerShell("Stop-Process -Name notepad,wordpad -Force -ErrorAction SilentlyContinue");
                    continue;
                }

                await b.See("name", b.Hands.TypeAsync(call, "Ana", "Name", null, null, default));
                var again = await b.See("name-again", b.Hands.TypeAsync(call, "Ana", "Name", null, null, default));
                b.Say(again.Content.Contains("holds this text already"), "the same text is not typed twice");
                var cut = await b.See("day", b.Hands.TypeAsync(call, "25/12/2026", "Day", null, null, default));
                b.Say(cut.Content.Contains("which now holds \"25/1\""), "a field that made something else of it is quoted");
                var secret = await b.See("secret", b.Hands.TypeAsync(call, "harbour", "Secret", null, null, default));
                b.Say(secret.Content.StartsWith("Typed it into 'Secret'. ", StringComparison.Ordinal), "a password is not doubted, and not told");
                await b.See("close-typing", b.Hands.CloseAsync(call, null, default));
            }
        });

        await b.Check("letter", async () =>
        {
            const string first = "Dear Ana,", last = "The keys are under the mat.", line = "See you soon";
            var file = Path.Combine(b.Folder, "letter.txt");
            File.WriteAllText(file, $"{first}\r\n{last}");
            var call = b.Ask();
            await b.See("open-letter", b.Hands.OpenPathAsync(call, file, default));
            var typed = await b.See("at-the-end", b.Hands.TypeAsync(call, line, null, "the last line", null, default));
            b.Say(typed.Content.StartsWith("Typed it into 'Text Editor', at the end. ", StringComparison.Ordinal), "a line for the end is said to be there");
            typed = await b.See("below-the-first", b.Hands.TypeAsync(call, "Milk", null, first, null, default));
            b.Say(typed.Content.StartsWith("Typed it into 'Text Editor', below 'Dear Ana,'. ", StringComparison.Ordinal), "and one for below the first line too");
            await b.See("save-letter", b.Hands.PressAsync(call, "Ctrl+S", null, default));
            await Task.Delay(500);
            b.Say(File.ReadAllText(file) == $"{first}\r\nMilk\r\n{last}\r\n{line}", $"each stands on a line of its own: {File.ReadAllText(file).ReplaceLineEndings("|")}");
            await PowerShell("Stop-Process -Name notepad -Force -ErrorAction SilentlyContinue");

            // A line so long that it is shown as several.
            var wrapped = string.Join(' ', Enumerable.Range(0, 60).Select(i => $"word {i}"));
            file = Path.Combine(b.Folder, "letter.html");
            File.WriteAllText(file, $"<!doctype html><title>letter</title><textarea aria-label=Letter rows=20 cols=60>{first}\n{wrapped}\n{last}</textarea>");
            await b.See("open-page", b.Hands.OpenPathAsync(call, file, default));
            typed = await b.See("below-a-wrapped", b.Hands.TypeAsync(call, line, "Letter", wrapped, null, default));
            await b.Hands.PressAsync(call, "Ctrl+A", null, default);
            await b.Hands.PressAsync(call, "Ctrl+C", null, default);
            var letter = (await PowerShell("Get-Clipboard -Raw")).TrimEnd().ReplaceLineEndings("\n");
            b.Say(letter == $"{first}\n{wrapped}\n{line}\n{last}" && typed.Content.Contains(", below 'word 0 "), $"and below a line that is shown as several: {letter.Replace(wrapped, "...").ReplaceLineEndings("|")}");
            await b.See("close-page", b.Hands.CloseAsync(call, null, default));
        });

        await b.Check("arranging", async () =>
        {
            // A program of each kind: Windows' own frame, one that draws its own, and a store app.
            foreach (var program in (string[])["Notepad", "File Explorer", "Microsoft Edge", "Settings"])
            {
                var call = b.Ask();
                await b.See("arrange-" + program, b.Hands.OpenAsync(call, program, default));
                await Task.Delay(1500);
                var id = b.Desktop.Windows.Focused()!.Id;
                WindowInfo It() => b.Desktop.Windows.All().First(w => w.Id == id);
                MonitorInfo On() => b.Desktop.Screen.Monitors().First(m => m.Bounds.Contains(It().Bounds.X + It().Bounds.Width / 2, It().Bounds.Y + It().Bounds.Height / 2));
                static bool Is(Area a, Area c) => Math.Abs(a.X - c.X) <= 2 && Math.Abs(a.Y - c.Y) <= 2 && Math.Abs(a.Width - c.Width) <= 2 && Math.Abs(a.Height - c.Height) <= 2;
                foreach (var place in (string[])["left", "bottom right", "maximized", "right", "restored", "minimized", "top"])
                {
                    var came = await b.See($"{program}-{place}", b.Hands.ArrangeAsync(call, place, null, place == "minimized" || It().Minimized ? It().Title : null, default));
                    var stands = It();
                    var good = Places.Read(place) switch
                    {
                        Place.Minimized => stands.Minimized,
                        Place.Maximized => stands.Maximized,
                        Place.Restored => !stands.Maximized && !stands.Minimized,
                        { } part => Is(stands.Bounds, Places.Part(part, On().Room)!.Value) || came.Content.Contains("does not go that small"),
                        _ => false,
                    };
                    b.Say(good, $"{program}: {place} ({stands.Bounds}, {came.Content.Split('\n')[0]})");
                }

                if (b.Desktop.Screen.Monitors().Count > 1)
                {
                    foreach (var fills in (bool[])[false, true])
                    {
                        if (fills)
                            await b.See($"{program}-fills", b.Hands.ArrangeAsync(call, "maximized", null, null, default));
                        foreach (var _ in (int[])[1, 2])
                        {
                            var from = On().Number;
                            var came = await b.See($"{program}-other-{fills}-{from}", b.Hands.ArrangeAsync(call, null, "other", null, default));
                            var (bounds, room) = (It().Bounds, On().Room);
                            b.Say(On().Number != from && It().Maximized == fills && (fills || Is(bounds, Places.Middle(bounds, room)) && bounds.Within(room) == bounds),
                                $"{program}: from monitor {from} to the other{(fills ? ", maximized" : ", in its middle")} ({bounds} in {room}, {came.Content.Split('\n')[0]})");
                        }
                    }
                }
                else
                {
                    b.Note("one monitor alone: moving between two was not tried");
                }

                await b.See($"{program}-close", b.Hands.CloseAsync(call, null, default));
                b.Say(b.Desktop.Windows.All().All(w => w.Id != id), $"{program}: closed");
            }

            // A question open before a window is what is closed, and the window under it stays.
            var last = b.Ask();
            await b.See("asks", b.Hands.OpenAsync(last, "Notepad", default));
            await b.See("asks-type", b.Hands.TypeAsync(last, "not saved", null, null, null, default));
            var asked = await b.See("asks-close", b.Hands.CloseAsync(last, null, default));
            b.Say(asked.Content.Contains("still open") && b.Desktop.Windows.Focused()?.Class == "#32770", $"a program that asks whether to save stays open, and its question is shown ({asked.Content.Split('\n')[0]})");
            var pressed = await b.See("asks-chord", b.Hands.PressAsync(last, "Alt+F4", null, default));
            b.Say(pressed.IsError && b.Desktop.Windows.Focused()?.Class == "#32770", "Alt+F4 is not pressed");
            var put = await b.See("asks-minimized", b.Hands.ArrangeAsync(last, "minimized", null, null, default));
            b.Say(b.Desktop.Windows.All().Any(w => w.Program == "notepad" && w.Minimized), $"a dialog is minimized with its window ({put.Content.Split('\n')[0]})");
            await PowerShell("Stop-Process -Name notepad -Force");
        });

        await PowerShell("Stop-Process -Name notepad,SystemSettings -Force -ErrorAction SilentlyContinue");
    }

    private static string Names(ToolOutcome outcome) => outcome.Content[(outcome.Content.IndexOf("<on_screen>", StringComparison.Ordinal) + 1)..];

    // A page with a button that does nothing, ten that count, and a picture beside them that never rests.
    // Its title says what it was given by pasting.
    internal const string Chat = """
        <!doctype html><meta charset="utf-8"><title>Chat</title><h1>Harbour history</h1><p>The harbour was first built in 1702, by hand.</p>
        <label>Message <input id="m" size="60"></label>
        <script>
          let given = [];
          m.addEventListener('paste', e => {
            const files = [...e.clipboardData.files];
            given.push(files.length ? files.map(f => 'file ' + f.type).join(' and ') : 'text');
            document.title = 'Chat ' + given.join(' | ');
          });
        </script>
        """;

    private static string Page(string title, bool moves) => $$"""
        <!doctype html><meta charset="utf-8"><title>{{title}}</title>
        <style>button { display: block; margin: 8px; padding: 8px 24px; } canvas { float: right }</style>
        {{(moves ? "<canvas width=640 height=360></canvas>" : "")}}<button>Do nothing</button>
        {{string.Concat(Enumerable.Range(1, 10).Select(i => $"<button onclick=\"said.value = 'Counted ' + ++n\">Count {i}</button>"))}}
        <input id="said" aria-label="Said">
        <script>
        let n = 0; const film = document.querySelector('canvas')?.getContext('2d');
        if (film) setInterval(() => { for (let x = 0; x < 640; x += 40) for (let y = 0; y < 360; y += 40) {
            film.fillStyle = `hsl(${Math.random() * 360} 80% 50%)`; film.fillRect(x, y, 40, 40); } }, 60);
        </script>
        """;

    private static Task<string> PowerShell(string command) => Bench.RunAsync("powershell.exe", "-NoProfile", "-NonInteractive", "-Command", command);
}
