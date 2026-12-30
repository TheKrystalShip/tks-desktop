using System.Diagnostics;
using System.Net;

using TheKrystalShip.Agent.Contracts;
using TheKrystalShip.Desktop.Waiting;

namespace Desktop.Checks;

/// <summary>What a person does with files and a printer.</summary>
/// <param name="Write">Has another program write a file, slowly.</param>
/// <param name="Printer">Makes the printer ready, with nothing in its queue.</param>
/// <param name="Hold">Holds what is printed, or lets it go on.</param>
/// <param name="Print">Prints a letter.</param>
/// <param name="Cancel">Cancels what is in the queue.</param>
internal sealed record Hands(Action<string> Write, Func<Task> Printer, Func<bool, Task> Hold, Func<Task> Print, Func<Task> Cancel)
{
    /// <summary>What is printed is held after it was begun, and not the printer before.</summary>
    public bool StopsAfter { get; init; }
}

/// <summary>What comes to a computer from outside, as the system tells it: files, a stick and a headset on its USB sockets, the internet, the printer.</summary>
internal static class DeviceChecks
{
    public static async Task RunAsync(Bench b, IEnumerable<Browser> browsers, string downloads, Hands hands)
    {
        await b.Check("files", async () =>
        {
            // Two folders down, where the person's own are.
            var folder = Path.Combine(Path.GetDirectoryName(downloads)!, "Documents", "Office", "Scans");
            Directory.CreateDirectory(folder);
            foreach (var old in Directory.GetFiles(folder))
                File.Delete(old);
            var file = Path.Combine(folder, "Scan 12.pdf");
            var watch = Stopwatch.StartNew();
            await OneAsync(b, "a file that is written slowly", "new_file", "Scans", () =>
            {
                hands.Write(file);
                return Task.CompletedTask;
            }, p => p.State == ProgressStates.Over && p.Place == file && File.ReadAllBytes(file).Length > 1, 30);
            b.Say(watch.Elapsed.TotalSeconds > 8, $"not before it was whole ({watch.Elapsed.TotalSeconds:0.0} s)");
        });

        foreach (var browser in browsers.Where(x => File.Exists(x.Program)))
            await b.Check("files", async () =>
            {
                using var site = new HttpListener { Prefixes = { HappeningChecks.Site } };
                site.Start();
                _ = Task.Run(() => HappeningChecks.ServeAsync(site));
                // Another check may have left it with another folder.
                DownloadChecks.Close(browser);
                HappeningChecks.End(browser);
                DownloadChecks.Choose(browser, downloads);
                Directory.CreateDirectory(downloads);
                foreach (var old in Directory.GetFiles(downloads, "*letter*"))
                    File.Delete(old);
                await OneAsync(b, $"{browser.Name}: a download that comes into the folder", "new_file", "Downloads", () =>
                {
                    HappeningChecks.Open(browser, "letter");
                    return Task.CompletedTask;
                }, p => p is { State: ProgressStates.Over, Detail: "letter.dat" } && new FileInfo(p.Place!).Length == 8 * 65536, 45);
                HappeningChecks.End(browser);
            });

        await b.Check("plugged", async () =>
        {
            await OneAsync(b, "a stick is plugged in", "drive_connected", null, () =>
            {
                b.Machine("stick", "drive_add 0 if=none,id=stick,file=/vm/usb.img,format=raw", "device_add usb-storage,drive=stick,id=stick");
                return Task.CompletedTask;
            }, p => p.State == ProgressStates.Over, 40);
            b.Note($"drives: {string.Join("; ", b.Desktop.Signs.Drives!())}");
            b.Say(b.Desktop.Signs.Drives!().Count == 1, "it is the only one that was plugged in");
            await OneAsync(b, "a headset is plugged in", "headset_connected", null, () =>
            {
                b.Machine("headset", "device_add usb-audio,audiodev=a0,id=ear");
                return Task.CompletedTask;
            }, p => p.State == ProgressStates.Over, 60);
            b.Note($"to hear with: {string.Join("; ", b.Desktop.Signs.Headsets!())}");
            b.Machine("pulled", "device_del stick", "device_del ear");
            for (var i = 0; i < 40 && b.Desktop.Signs.Drives!().Count > 0; i++)
                await Task.Delay(500);
            b.Say(b.Desktop.Signs.Drives!().Count == 0, "the stick is gone once it was pulled out");
        });

        await b.Check("internet", async () =>
        {
            b.Say(b.Desktop.Signs.Internet!() == Reach.Internet, $"the internet is there ({b.Desktop.Signs.Internet!()})");
            await OneAsync(b, "the internet is back", "internet_back", null, () =>
            {
                b.Machine("cable", "set_link n0 off", "sleep 20", "set_link n0 on");
                return Task.CompletedTask;
            }, p => p.State == ProgressStates.Over, 90);
        });

        await b.Check("printing", async () =>
        {
            await hands.Printer();
            using var way = HappeningChecks.Way(b);
            b.Say(way.Look(null, "printing_ends").IsError, "with nothing in the queue there is no end");
            var printed = await StartAsync();
            var made = way.Look("letter", "printing_ends") is { IsError: false } named ? named : way.Look(null, "printing_ends");
            b.Say(!made.IsError, $"what is printed is found ({made.Content})");
            await HappeningChecks.UntilAsync(b, way, "a printer that waits for somebody", made.Progress!, p => p.State == ProgressStates.Still, 40);
            await hands.Hold(false);
            await printed;
            WatchedProgress Stands() => way.Look(made.Progress!.Again!["name"]).Progress!;
            for (var i = 0; i < 50 && Stands().State == ProgressStates.Still; i++)
                await Task.Delay(100);
            await HappeningChecks.UntilAsync(b, way, "printing ends", Stands(), p => p.State == ProgressStates.Over, 60);
            printed = await StartAsync();
            var other = way.Look(null, "printing_ends");
            await hands.Cancel();
            await HappeningChecks.UntilAsync(b, way, "printing is cancelled", other.Progress!, p => p.State == ProgressStates.Lost);

            async Task<Task> StartAsync()
            {
                if (!hands.StopsAfter)
                    await hands.Hold(true);
                var print = hands.Print();
                if (hands.StopsAfter)
                    await hands.Hold(true);
                else
                    await print;
                return print;
            }
        });
    }

    /// <summary>One wait, and what it waits for, done once it stands.</summary>
    public static async Task OneAsync(Bench b, string what, string kind, string? name, Func<Task> act, Func<WatchedProgress, bool> good, int seconds = 20)
    {
        using var way = HappeningChecks.Way(b);
        var made = way.Look(name, kind);
        b.Say(!made.IsError, $"{what}: it is waited for ({made.Content})");
        if (made.Progress is not { } waits)
            return;
        await Task.Delay(1500);
        await act();
        await HappeningChecks.UntilAsync(b, way, what, waits, good, seconds);
    }
}
