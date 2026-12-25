using System.Diagnostics;

using TheKrystalShip.Desktop;
using TheKrystalShip.Desktop.Screen;

namespace Desktop.Checks;

/// <summary>
/// Writes down when the screen moves after an action and when the names of what is on it do, which is what the agent's waiting rests on:
/// <c>desktop-checks moments &lt;file&gt; &lt;step&gt; ...</c>. A step opens a program or a web address, or clicks what is called <c>@this</c>. After
/// <c>quiet</c> no names are asked for, and <c>ask</c> does nothing but ask for them.
/// </summary>
internal static class Moments
{
    private static readonly TimeSpan Watched = TimeSpan.FromSeconds(3);

    public static async Task<int> RunAsync(string file, string[] steps)
    {
        using var log = new StreamWriter(file) { AutoFlush = true };
        var desktop = Platform.Here().Desktop;
        var ask = true;
        foreach (var step in steps)
        {
            if (step == "quiet")
            {
                ask = false;
                continue;
            }

            log.WriteLine($"=== {step}");
            var front = desktop.Focused();
            var watch = Stopwatch.StartNew();
            if (step == "ask")
            {
                ask = true;
            }
            else if (step.StartsWith('@'))
            {
                if (desktop.Controls(front!).FirstOrDefault(c => c.Name == step[1..]) is not { } control)
                {
                    log.WriteLine("  not there");
                    continue;
                }

                desktop.MoveTo(control.Area.X + Math.Min(control.Area.Width / 2, 60), control.Area.Y + control.Area.Height / 2);
                await Task.Delay(40);
                watch.Restart();
                desktop.Click(MouseButton.Left, 1);
            }
            else
            {
                if (Uri.TryCreate(step, UriKind.Absolute, out var address) && address.Scheme.StartsWith("http", StringComparison.Ordinal))
                    desktop.OpenAddress(address);
                else
                    desktop.Open(step);
                while (watch.Elapsed < TimeSpan.FromSeconds(8) && (desktop.Focused() is not { Shell: false } now || (now.Id == front?.Id && now.Title == front.Title)))
                    await Task.Delay(20);
                log.WriteLine($"  {watch.ElapsedMilliseconds,5} ms  in front: {desktop.Focused()?.Title}");
                watch.Restart();
            }

            await Task.WhenAll(Task.Run(() => Pixels(desktop, watch, log)), ask ? Task.Run(() => Names(desktop, watch, log)) : Task.CompletedTask);
        }

        log.WriteLine("DONE");
        return 0;
    }

    private static void Pixels(IDesktop desktop, Stopwatch watch, StreamWriter log)
    {
        Frame? last = null;
        while (watch.Elapsed < Watched)
        {
            if (desktop.Focused() is not { } front)
                continue;
            var at = watch.ElapsedMilliseconds;
            var now = desktop.Glance(front.Bounds);
            var changed = last is null ? 0 : now.Width != last.Width || now.Height != last.Height ? now.Cells : now.CellsFrom(last).Count();
            if (changed > 0)
                lock (log) log.WriteLine($"  {at,5} ms  {changed} of {now.Cells} cells");
            last = now;
        }
    }

    private static void Names(IDesktop desktop, Stopwatch watch, StreamWriter log)
    {
        var last = "";
        while (watch.Elapsed < Watched)
        {
            if (desktop.Focused() is not { } front)
                continue;
            var at = watch.ElapsedMilliseconds;
            var names = desktop.Controls(front);
            var said = string.Join("; ", names.Select(n => n.Name));
            if (said != last)
                lock (log) log.WriteLine($"  {at,5} ms  asked, {watch.ElapsedMilliseconds} answered: {names.Count} names, {names.Count(n => n.Kind == ControlKind.Page)} pages, last '{names.LastOrDefault()?.Name}'");
            last = said;
            Thread.Sleep(20);
        }
    }
}
