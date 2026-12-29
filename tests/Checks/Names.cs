using System.Diagnostics;

using TheKrystalShip.Desktop;

namespace Desktop.Checks;

/// <summary>Writes down what each program says stands in its window, as the agent reads it: <c>desktop-checks names &lt;file&gt; &lt;what the shell opens&gt; ...</c></summary>
internal static class Names
{
    public static async Task<int> RunAsync(string file, string[] programs)
    {
        using var log = new StreamWriter(file) { AutoFlush = true };
        var desktop = Platform.Here();
        foreach (var program in programs)
        {
            var before = desktop.Windows.Focused()?.Id;
            if (Uri.TryCreate(program, UriKind.Absolute, out var address) && address.Scheme.StartsWith("http", StringComparison.Ordinal))
                desktop.Programs.OpenAddress(address);
            else
                desktop.Programs.Open(program);
            for (var i = 0; i < 40 && (desktop.Windows.Focused() is not { Shell: false } now || now.Id == before); i++)
                await Task.Delay(250);
            await Task.Delay(3000);
            var window = desktop.Windows.Focused()!;
            for (var i = 0; i < 3; i++)
            {
                await Task.Delay(i * 1500);
                var watch = Stopwatch.StartNew();
                var controls = desktop.Names!.Controls(window);
                log.WriteLine($"=== {program}: {window.Title} ({window.Program}) {window.Bounds}: {controls.Count} in {watch.ElapsedMilliseconds} ms");
                if (i == 2)
                    foreach (var control in controls)
                        log.WriteLine($"  {control}");
            }
        }

        log.WriteLine("DONE");
        return 0;
    }
}
