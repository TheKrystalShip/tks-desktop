using System.Diagnostics;
using System.Net;
using System.Text.RegularExpressions;

using TheKrystalShip.Agent.Contracts;
using TheKrystalShip.Agent.Mcp;
using TheKrystalShip.Desktop.Waiting;

namespace Desktop.Checks;

/// <summary>A browser of the test machine, and where it keeps its settings: Chrome's in a file of JSON, Firefox's in one of its own.</summary>
internal sealed record Browser(string Name, string Program, string Process, string Settings)
{
    public bool Fox => Process == "firefox";
}

/// <summary>What real browsers leave on the disk as they download, and that a wait for it ends as the download does: into the person's Downloads folder, and into one they chose in the browser.</summary>
internal static class DownloadChecks
{
    public static Task RunAsync(Bench b, IEnumerable<Browser> browsers, string downloads) => b.Check("downloads", async () =>
    {
        var chosen = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(downloads)!, "Chosen for downloads")).FullName;
        foreach (var browser in browsers.Where(x => File.Exists(x.Program)))
        {
            await OneAsync(b, browser, downloads, browser.Name + " film.zip");
            Close(browser);
            // It writes its settings as it closes.
            await Task.Delay(2000);
            if (!Choose(browser, chosen))
            {
                b.Say(false, $"{browser.Name}: its settings are where they are looked for ({browser.Settings})");
                continue;
            }

            await OneAsync(b, browser, chosen, browser.Name + " film 2.zip");
            Close(browser);
        }
    });

    private static async Task OneAsync(Bench b, Browser browser, string into, string name)
    {
        using var site = new HttpListener { Prefixes = { "http://127.0.0.1:18777/" } };
        site.Start();
        var sent = Task.Run(() => SlowlyAsync(site, name));
        var way = new UnderWay(b.Desktop.GoingOn, TimeProvider.System);
        long stirred = 0;
        way.Stirred += () => Interlocked.CompareExchange(ref stirred, Stopwatch.GetTimestamp(), 0);
        using (Process.Start(new ProcessStartInfo(browser.Program, [.. browser.Fox ? (string[])[] : ["--no-first-run", "--no-default-browser-check"], "http://127.0.0.1:18777/" + Uri.EscapeDataString(name)]) { UseShellExecute = false }))
        {
        }

        ToolOutcome found = way.Look(name);
        for (var i = 0; i < 150 && found.IsError; i++)
        {
            await Task.Delay(200);
            found = way.Look(name);
        }

        b.Note($"{browser.Name} writes: {string.Join(", ", Directory.GetFiles(into).Select(Path.GetFileName).Where(f => f != "desktop.ini"))}");
        b.Say(found.Progress is { State: ProgressStates.Going } first && first.Name == name, $"{browser.Name}: it is found by its name ({found.Content})");
        if (found.Progress?.Again is not { } again)
            return;
        await Task.Delay(1500);
        var before = way.Look(again["name"]).Content;
        await Task.Delay(1500);
        var after = way.Look(again["name"]).Content;
        b.Say(before != after && after.Contains("MB so far", StringComparison.Ordinal), $"{browser.Name}: how much has come grows ({before} / {after})");

        Interlocked.Exchange(ref stirred, 0);
        var ended = await sent;
        for (var i = 0; i < 100 && (Interlocked.Read(ref stirred) == 0 || way.Look(again["name"]).Progress!.State == ProgressStates.Going); i++)
            await Task.Delay(50);
        var over = way.Look(again["name"]).Progress!;
        b.Say(over.State == ProgressStates.Over && Path.GetFileName(over.Place) == name && File.Exists(over.Place), $"{browser.Name}: it is over, and where it is is known ({over.State}, {over.Place})");
        // Edge has a process that stays, and may write its settings over again.
        if (over.Place is { } at && Path.GetDirectoryName(at) != into)
            b.Note($"{browser.Name} did not take the folder that was written into its settings");
        b.Say(stirred != 0, $"{browser.Name}: the system told of it {(stirred == 0 ? "never" : $"{Stopwatch.GetElapsedTime(ended, Math.Max(ended, stirred)).TotalMilliseconds:0} ms after the last of it was sent")}");
        if (over.Place is { } file && File.Exists(file))
            File.Delete(file);
    }

    // A file of 40 MB in about seven seconds; answers when the last of it was sent.
    private static async Task<long> SlowlyAsync(HttpListener site, string name)
    {
        while (true)
        {
            var asked = await site.GetContextAsync();
            if (!asked.Request.RawUrl!.Contains("film", StringComparison.Ordinal))
            {
                asked.Response.StatusCode = 404;
                asked.Response.Close();
                continue;
            }

            const int parts = 70, part = 40_000_000 / parts;
            asked.Response.ContentType = "application/octet-stream";
            asked.Response.AddHeader("Content-Disposition", $"attachment; filename=\"{name}\"");
            asked.Response.ContentLength64 = parts * (long)part;
            var bytes = new byte[part];
            for (var i = 0; i < parts; i++)
            {
                await asked.Response.OutputStream.WriteAsync(bytes);
                await Task.Delay(100);
            }

            var ended = Stopwatch.GetTimestamp();
            asked.Response.Close();
            return ended;
        }
    }

    internal static void Close(Browser browser)
    {
        // Asked to, a browser ends in order.
        if (!OperatingSystem.IsWindows())
        {
            using var asks = Process.Start("pkill", ["-TERM", "-x", browser.Process]);
            asks.WaitForExit();
            Thread.Sleep(2500);
            return;
        }

        foreach (var one in Process.GetProcessesByName(browser.Process))
            using (one)
                if (!one.CloseMainWindow() || !one.WaitForExit(4000))
                    try
                    {
                        one.Kill();
                    }
                    catch (InvalidOperationException)
                    {
                        // It has gone meanwhile.
                    }
    }

    // As the person's choice in the browser's own settings leaves it.
    internal static bool Choose(Browser browser, string folder)
    {
        var file = Directory.Exists(browser.Settings) ? Directory.GetDirectories(browser.Settings).Select(p => Path.Combine(p, browser.Fox ? "prefs.js" : "Preferences")).Where(File.Exists).MaxBy(File.GetLastWriteTimeUtc) : null;
        if (file is null)
            return false;
        var written = folder.Replace(@"\", @"\\", StringComparison.Ordinal);
        if (browser.Fox)
        {
            File.AppendAllText(file, $"user_pref(\"browser.download.folderList\", 2);\nuser_pref(\"browser.download.dir\", \"{written}\");\n");
            return true;
        }

        var text = Regex.Replace(File.ReadAllText(file), "\"default_directory\":\"[^\"]*\",?", "");
        text = text.Contains("\"download\":{", StringComparison.Ordinal)
            ? text.Replace("\"download\":{", $"\"download\":{{\"default_directory\":\"{written}\",", StringComparison.Ordinal).Replace(",}", "}", StringComparison.Ordinal)
            : "{" + $"\"download\":{{\"default_directory\":\"{written}\"}}," + text[1..];
        File.WriteAllText(file, text);
        return true;
    }
}
