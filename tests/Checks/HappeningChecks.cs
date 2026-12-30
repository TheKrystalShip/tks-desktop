using System.Diagnostics;
using System.Net;
using System.Text;

using TheKrystalShip.Agent.Contracts;
using TheKrystalShip.Desktop.Waiting;

namespace Desktop.Checks;

/// <summary>What real programs do by themselves, as the system tells it: a command in a terminal, a window, a sound in a browser, a page that takes the microphone, a window that asks for attention, the person away and back.</summary>
/// <param name="Terminal">Runs a command in a terminal of its own, which shows <c>Work</c> for some seconds and ends with 3.</param>
/// <param name="Work">What the command is called.</param>
/// <param name="Window">Opens a window called <c>Letter</c>, which closes by itself after some seconds.</param>
/// <param name="Attention">Opens a window called <c>Match found</c> behind another one, which asks for attention after five seconds.</param>
internal sealed record Doings(Action Terminal, string Work, Action Window, Action Attention);

internal static class HappeningChecks
{
    internal const string Site = "http://127.0.0.1:18779/";

    public static async Task RunAsync(Bench b, IEnumerable<Browser> browsers, Doings does)
    {
        await b.Check("happenings", async () =>
        {
            using var way = Way(b);
            does.Terminal();
            await EndsAsync(b, way, "a command in a terminal", "program_ends", does.Work, p => p is { State: ProgressStates.Lost } && p.Detail.Contains("code 3", StringComparison.Ordinal));
            var opening = way.Look("Letter", "window_opens").Progress!;
            does.Window();
            await UntilAsync(b, way, "a window opens", opening, p => p.State == ProgressStates.Over);
            await EndsAsync(b, way, "a window closes", "window_closes", "Letter", p => p is { State: ProgressStates.Over });
            var wants = way.Look("Match found", "wants_attention").Progress!;
            does.Attention();
            await UntilAsync(b, way, "a window asks for attention", wants, p => p.State == ProgressStates.Over, 25);
            var runs = b.Desktop.Signs.Runs!;
            var watch = Stopwatch.StartNew();
            b.Note($"{runs.All().Count} programs are read in {watch.ElapsedMilliseconds} ms; in a terminal: {string.Join("; ", runs.All().Where(r => r.InTerminal).Select(r => r.Command))}");
        });

        foreach (var browser in browsers.Where(x => File.Exists(x.Program)))
            await b.Check("sounds", async () =>
            {
                using var way = Way(b);
                using var site = new HttpListener { Prefixes = { Site } };
                site.Start();
                _ = Task.Run(() => ServeAsync(site));
                End(browser);
                var begins = way.Look(null, "call_begins").Progress;
                Open(browser, "tone");
                await EndsAsync(b, way, $"{browser.Name}: what plays ends", "playing_ends", null, p => p.State == ProgressStates.Over && p.Name.Contains("Episode", StringComparison.Ordinal), 40);
                if (begins is null)
                    return;
                Open(browser, "call");
                await UntilAsync(b, way, $"{browser.Name}: a call begins", begins, p => p.State == ProgressStates.Over, 25);
                await EndsAsync(b, way, $"{browser.Name}: a call ends", "call_ends", null, p => p.State == ProgressStates.Over, 35);
                End(browser);
            });
    }

    /// <summary>Nobody touches anything for a minute, and then a key is pressed on the machine's own keyboard.</summary>
    public static Task PersonAsync(Bench b) => b.Check("person", async () =>
    {
        using var way = Way(b);
        var made = way.Look(null, "person_back").Progress!;
        await UntilAsync(b, way, "the person is away", made, p => p.Detail == "Away now", 90);
        b.Signal("press");
        await UntilAsync(b, way, "the person is back", made, p => p.State == ProgressStates.Over, 20);
    });

    internal static UnderWay Way(Bench b) => new([], TimeProvider.System, null, new Happenings(b.Desktop.Windows, b.Desktop.Media, b.Desktop.Signs, b.Desktop.Hands.Still, () => b.Stop.Acted, TimeProvider.System));

    internal static async Task EndsAsync(Bench b, UnderWay way, string what, string kind, string? name, Func<WatchedProgress, bool> good, int seconds = 20)
    {
        var found = way.Look(name, kind);
        for (var i = 0; i < 60 && found.IsError; i++)
        {
            await Task.Delay(200);
            found = way.Look(name, kind);
        }

        b.Say(!found.IsError, $"{what}: it is found ({found.Content[..Math.Min(found.Content.Length, 200)]})");
        if (found.Progress is { } made)
            await UntilAsync(b, way, what, made, good, seconds);
    }

    // As the harness does: it is asked when the system has said something, and every few seconds.
    internal static async Task UntilAsync(Bench b, UnderWay way, string what, WatchedProgress made, Func<WatchedProgress, bool> good, int seconds = 20)
    {
        using var told = new SemaphoreSlim(0);
        void Heard() => told.Release();
        way.Stirred += Heard;
        var (watch, now, before) = (Stopwatch.StartNew(), made, "");
        while (watch.Elapsed.TotalSeconds < seconds && !ProgressStates.Ends(now.State))
        {
            now = way.Look(made.Again!["name"]).Progress!;
            if (now.Detail != before)
                b.Note($"{what}: {now.Name}: {before = now.Detail}{(now.Percent is { } percent ? $", {percent}%" : "")}");
            if (good(now) || now.State != ProgressStates.Going)
                break;
            await told.WaitAsync(3000);
        }

        way.Stirred -= Heard;
        b.Say(good(now), $"{what}: {now.Name} ({now.State}, {now.Detail}) after {watch.Elapsed.TotalSeconds:0.0} s");
    }

    internal static void Open(Browser browser, string page) =>
        Apart(browser.Program, [.. browser.Fox ? (string[])[] : ["--no-first-run", "--no-default-browser-check", "--autoplay-policy=no-user-gesture-required", "--use-fake-ui-for-media-stream"], Site + page]);

    /// <summary>Starts a program that is not this one's: what the assistant started itself is left out of all this.</summary>
    public static void Apart(string program, params string[] arguments)
    {
        using var one = Process.Start(OperatingSystem.IsWindows()
            ? new ProcessStartInfo("cmd.exe", $"/c start \"\" \"{program}\" {string.Join(' ', arguments)}") { CreateNoWindow = true }
            : new ProcessStartInfo("setsid", ["--fork", program, .. arguments]))!;
        one.WaitForExit();
    }

    internal static void End(Browser browser)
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

    internal static async Task ServeAsync(HttpListener site)
    {
        const string tone = """<title>Episode 4</title><video id=v src=/sound autoplay controls></video><script>navigator.mediaSession.metadata=new MediaMetadata({title:"Episode 4"});v.play().catch(e=>document.title=e.name)</script>""";
        const string call = """<title>Weekly</title><script>navigator.mediaDevices.getUserMedia({audio:true}).then(s=>{document.title="in call";const c=new AudioContext();c.createMediaStreamSource(s).connect(c.createMediaStreamDestination());setTimeout(()=>{s.getTracks().forEach(t=>t.stop());document.title="over"},9000)}).catch(e=>document.title=e.name)</script>""";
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

            if (asked.Request.RawUrl == "/letter")
            {
                await LetterAsync(asked.Response);
                continue;
            }

            var sound = asked.Request.RawUrl == "/sound";
            asked.Response.ContentType = sound ? "audio/wav" : "text/html";
            var bytes = sound ? Sound(12) : Encoding.UTF8.GetBytes(asked.Request.RawUrl == "/tone" ? tone : asked.Request.RawUrl == "/call" ? call : "");
            asked.Response.ContentLength64 = bytes.Length;
            try
            {
                await asked.Response.OutputStream.WriteAsync(bytes);
                asked.Response.Close();
            }
            catch (HttpListenerException)
            {
                // The browser asks for a part of it anew.
            }
        }
    }

    // A download that takes eight seconds.
    private static async Task LetterAsync(HttpListenerResponse to)
    {
        to.ContentType = "application/octet-stream";
        to.AddHeader("Content-Disposition", "attachment; filename=\"letter.dat\"");
        to.ContentLength64 = 8 * 65536;
        try
        {
            for (var i = 0; i < 8; i++)
            {
                await to.OutputStream.WriteAsync(new byte[65536]);
                await to.OutputStream.FlushAsync();
                await Task.Delay(1000);
            }

            to.Close();
        }
        catch (HttpListenerException)
        {
            // The browser asks for it anew.
        }
    }

    private static byte[] Sound(int seconds)
    {
        const int rate = 16000;
        using var file = new MemoryStream();
        using var to = new BinaryWriter(file);
        var length = rate * seconds * 2;
        to.Write("RIFF"u8); to.Write(36 + length); to.Write("WAVEfmt "u8); to.Write(16); to.Write((short)1); to.Write((short)1); to.Write(rate); to.Write(rate * 2); to.Write((short)2); to.Write((short)16); to.Write("data"u8); to.Write(length);
        for (var i = 0; i < rate * seconds; i++)
            to.Write((short)(3000 * Math.Sin(i / 6.0)));
        to.Flush();
        return file.ToArray();
    }
}
