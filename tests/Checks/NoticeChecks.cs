using System.Diagnostics;
using System.Net;
using System.Text;

using TheKrystalShip.Desktop.Notices;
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

    private static async Task ServeAsync(HttpListener site, Action sent)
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
            asked.Response.ContentType = "text/html";
            await asked.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(asked.Request.RawUrl.StartsWith("/say", StringComparison.Ordinal) ? page : ""));
            asked.Response.Close();
        }
    }
}
