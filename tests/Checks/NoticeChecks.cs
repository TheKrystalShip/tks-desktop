using System.Diagnostics;
using System.Net;
using System.Text;

using TheKrystalShip.Agent.Mcp;
using TheKrystalShip.Desktop.Notices;
using TheKrystalShip.Desktop.Screen;
using TheKrystalShip.Desktop.Tools;

namespace Desktop.Checks;

/// <summary>
/// The notifications of real browsers: whether the system lists them among its programs, how soon what a page sends is heard, that nothing is of one that is off, and
/// what the listening costs. The machine's browsers are told by their policies that the page may send some.
/// </summary>
internal static class NoticeChecks
{
    private const string Site = "http://127.0.0.1:18778/";

    public static Task RunAsync(Bench b, IEnumerable<Browser> browsers) => b.Check("notices", async () =>
    {
        using var book = new NoticeBook(b.Desktop.Notices!(), TimeProvider.System);
        var watch = Stopwatch.StartNew();
        book.Refresh();
        b.Note($"The system lists {book.Programs.Count} programs in {watch.ElapsedMilliseconds} ms, {book.Programs.Count(p => p.Sends)} of them known to send: {string.Join(", ", book.Programs.Where(p => p.Sends).Select(p => p.Name))}");
        b.Say(book.Now().Shown, "the system shows notifications and lets them be read");
        using var site = new HttpListener { Prefixes = { Site } };
        site.Start();
        long sent = 0;
        _ = Task.Run(() => ServeAsync(site, () => Interlocked.Exchange(ref sent, Stopwatch.GetTimestamp())));
        foreach (var browser in browsers.Where(x => File.Exists(x.Program)))
        {
            End(browser);
            var program = book.Programs.FirstOrDefault(p => p.Name.Contains(browser.Name, StringComparison.OrdinalIgnoreCase));
            b.Say(program is not null, $"{browser.Name}: it is in the system's list ({program?.Name}, {program?.Id})");
            if (program is null)
                continue;
            book.Allow([new ChosenProgram(program.Name, program.Id)]);
            // What the system still lists of it, from an earlier run too, is read as it is switched on.
            await Task.Delay(1500);
            var heard = await SendAsync(browser, "Alex", "On my way");
            b.Say(heard is { } ms && book.Now().Kept.Any(n => n.Title == "Alex" && n.Text.Contains("On my way", StringComparison.Ordinal)), $"{browser.Name}: what it sent is heard {heard:0} ms after ({string.Join(" | ", book.Now().Kept.Select(n => $"{n.Who}: {n.Title}: {n.Text}"))})");
            if (browser.Fox)
            {
                using var me = Process.GetCurrentProcess();
                var (before, during) = (me.TotalProcessorTime, Stopwatch.StartNew());
                await Task.Delay(8000);
                me.Refresh();
                b.Note($"Listening takes {(me.TotalProcessorTime - before) / during.Elapsed * 100:0.0}% of one processor");
            }

            book.Allow([]);
            b.Say(book.Now().Kept.Count == 0, $"{browser.Name}: switched off, what was kept is gone");
            await SendAsync(browser, "Alex", "Not for you");
            b.Say(book.Now().Kept.Count == 0, $"{browser.Name}: and nothing more is heard");
            End(browser);
        }

        // One that ran before the policies were written knows nothing of them.
        static void End(Browser browser)
        {
            foreach (var one in Process.GetProcessesByName(browser.Process))
                using (one)
                    try
                    {
                        one.Kill();
                    }
                    catch (InvalidOperationException)
                    {
                        // It has gone meanwhile.
                    }
        }

        // The milliseconds from the page's word that it sent to the book's; null when it never came.
        async Task<double?> SendAsync(Browser browser, string title, string text)
        {
            Interlocked.Exchange(ref sent, 0);
            var had = book.Now().Kept.Count;
            using (Process.Start(new ProcessStartInfo(browser.Program, [.. browser.Fox ? (string[])[] : ["--no-first-run", "--no-default-browser-check"], $"{Site}say?title={Uri.EscapeDataString(title)}&text={Uri.EscapeDataString(text)}"]) { UseShellExecute = false }))
            {
            }

            for (var i = 0; i < 300 && Interlocked.Read(ref sent) == 0; i++)
                await Task.Delay(100);
            b.Say(Interlocked.Read(ref sent) != 0, $"{browser.Name}: the page sent one");
            for (var i = 0; i < 100; i++)
            {
                if (book.Now().Kept.Count > had)
                    return Stopwatch.GetElapsedTime(Interlocked.Read(ref sent)).TotalMilliseconds;
                await Task.Delay(30);
            }

            return null;
        }
    });

    /// <summary>
    /// Somebody who wrote is answered in a chat of a real browser: by the notification where the system lets one be clicked, and past another chat that is open.
    /// </summary>
    public static Task ReplyAsync(Bench b, IEnumerable<Browser> browsers, string editor) => b.Check("reply", async () =>
    {
        const string text = "I'll be on after dinner, at 9:30 or so :)";
        using var book = new NoticeBook(b.Desktop.Notices!(), TimeProvider.System);
        book.Refresh();
        var messages = new Messages(new OwnNotices(book), TimeProvider.System);
        using var site = new HttpListener { Prefixes = { Site } };
        site.Start();
        var sent = new System.Collections.Concurrent.ConcurrentQueue<string>();
        _ = Task.Run(() => ServeAsync(site, () => { }, sent.Enqueue));
        foreach (var browser in browsers.Where(x => File.Exists(x.Program)))
        {
            End(browser);
            if (book.Programs.FirstOrDefault(p => p.Name.Contains(browser.Name, StringComparison.OrdinalIgnoreCase)) is not { } program)
                continue;
            book.Allow([]);
            book.Allow([new ChosenProgram(program.Name, program.Id)]);
            await Task.Delay(1500);
            // What the system still lists from an earlier run is somebody else's. On Linux a browser of Chromium's says what stands in its pages only when it is started so.
            var who = $"Jake{Environment.TickCount64 % 100000}";
            using (Process.Start(new ProcessStartInfo(browser.Program, [.. browser.Fox ? (string[])[] : ["--no-first-run", "--no-default-browser-check", .. b.Desktop.NoticeKeys is null ? (string[])["--force-renderer-accessibility"] : []], $"{Site}chat?who={who}"]) { UseShellExecute = false }))
            {
            }

            for (var i = 0; i < 200 && b.Desktop.Windows.Focused()?.Title.Contains("Harbour Chat", StringComparison.Ordinal) != true; i++)
                await Task.Delay(100);
            await b.See($"{browser.Name}-editor", b.Hands.OpenAsync(b.Ask(), editor, default));
            var before = b.Desktop.Windows.Focused();
            for (var i = 0; i < 150 && book.Now().Kept.All(n => n.Title != who); i++)
                await Task.Delay(100);

            var call = b.Ask();
            var first = await b.See($"{browser.Name}-reply", b.Hands.ReplyAsync(call, messages, who, text, default));
            if (b.Desktop.NoticeKeys is null)
                await ByHandAsync(first);
            b.Say(sent.TryDequeue(out var heard) && heard == $"{who}: {text}" && sent.IsEmpty, $"{browser.Name}: it was sent to the one who wrote, whole and once ({heard})");
            b.Say(b.Desktop.Windows.Focused()?.Id == before?.Id, $"{browser.Name}: the window before is in front again ({b.Desktop.Windows.Focused()?.Title})");

            // Its notification is gone now, and another chat is open.
            call = b.Ask();
            await b.See($"{browser.Name}-other", b.Hands.SwitchAsync(call, "Harbour Chat", default));
            await b.See($"{browser.Name}-ana", b.Hands.ClickAsync(call, "Ana", null, MouseButton.Left, 1, "Clicked.", null, default));
            b.Desktop.Windows.Bring(before!);
            await Task.Delay(500);
            call = b.Ask();
            await ByHandAsync(await b.See($"{browser.Name}-again", b.Hands.ReplyAsync(call, messages, who, "One more", default)), "One more");
            b.Say(sent.TryDequeue(out heard) && heard == $"{who}: One more" && sent.IsEmpty, $"{browser.Name}: with another chat open it was sent to the right one alone ({heard})");
            End(browser);

            // What the model does when it is told that the chat is not open.
            async Task ByHandAsync(ToolOutcome not, string what = text)
            {
                b.Say(not.Content.Contains("Nothing was sent") && sent.IsEmpty, $"{browser.Name}: with another chat open nothing is sent");
                await b.See($"{browser.Name}-found", b.Hands.ClickAsync(call, who, null, MouseButton.Left, 1, "Clicked.", null, default));
                await b.See($"{browser.Name}-sent", b.Hands.ReplyAsync(call, messages, who, what, default));
            }
        }

        static void End(Browser browser)
        {
            foreach (var one in Process.GetProcessesByName(browser.Process))
                using (one)
                    try
                    {
                        one.Kill();
                    }
                    catch (InvalidOperationException)
                    {
                        // It has gone meanwhile.
                    }
        }
    });

    // Two chats. Ana's is open, and the other one's opens by its line in the list or by the notification.
    private const string Chats = """
        <!doctype html><meta charset=utf-8><title>Harbour Chat</title><style>body{margin:0;font:18px sans-serif;display:grid;grid-template-columns:240px 1fr;height:100vh}main{display:flex;flex-direction:column}#said{flex:1}#box{border:1px solid;padding:12px;min-height:22px}button{display:block}</style>
        <nav></nav><main><h1 id=h></h1><div id=said></div><div id=box contenteditable=plaintext-only role=textbox aria-multiline=true></div></main><script>
        const who = new URLSearchParams(location.search).get("who"), wrote = "will you be on later tonight?", all = { Ana: ["See you"], [who]: ["Hello", wrote] };
        let open = "Ana";
        function show(n) {
          open = n; h.textContent = n; document.title = n + " - Harbour Chat"; box.setAttribute("aria-label", "Message " + n);
          said.replaceChildren(...all[n].map(t => Object.assign(document.createElement("p"), { textContent: t })));
          document.querySelector("nav").replaceChildren(...Object.keys(all).map(k => Object.assign(document.createElement("button"), { textContent: k, onclick: () => show(k) })));
        }
        box.onkeydown = e => { if (e.key != "Enter") return; e.preventDefault(); const t = box.textContent; if (!t) return; all[open].push(t); box.textContent = ""; fetch("/told", { method: "POST", body: open + ": " + t }); show(open); };
        show("Ana");
        setTimeout(() => { const n = new Notification(who, { body: wrote }); n.onclick = () => { window.focus(); show(who); }; }, 5000);
        </script>
        """;

    private static async Task ServeAsync(HttpListener site, Action sent, Action<string>? told = null)
    {
        const string page = """
            <title>Chat</title><script>
            const q = new URLSearchParams(location.search);
            const n = new Notification(q.get("title"), { body: q.get("text") });
            n.onshow = () => fetch("/sent"); n.onerror = () => { document.title = "refused " + Notification.permission; };
            </script>
            """;
        while (site.IsListening)
        {
            HttpListenerContext asked;
            try
            {
                asked = await site.GetContextAsync();
            }
            catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException)
            {
                return;
            }

            if (asked.Request.RawUrl!.StartsWith("/sent", StringComparison.Ordinal))
                sent();
            if (asked.Request.RawUrl == "/told")
                using (var body = new StreamReader(asked.Request.InputStream, Encoding.UTF8))
                    told?.Invoke(await body.ReadToEndAsync());
            asked.Response.ContentType = "text/html";
            await asked.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(asked.Request.RawUrl.StartsWith("/say", StringComparison.Ordinal) ? page : asked.Request.RawUrl.StartsWith("/chat", StringComparison.Ordinal) ? Chats : ""));
            asked.Response.Close();
        }
    }
}
