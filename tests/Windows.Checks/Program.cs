using System.Diagnostics;
using System.Text;

using TheKrystalShip.Agent.Mcp;
using TheKrystalShip.Desktop;
using TheKrystalShip.Desktop.Bubble;
using TheKrystalShip.Desktop.Harness;
using TheKrystalShip.Desktop.Screen;
using TheKrystalShip.Desktop.Stop;
using TheKrystalShip.Desktop.Tools;
using TheKrystalShip.Desktop.Windows;

// windows-checks <folder>: works Notepad, File Explorer and Settings through the agent's own hands and writes what came of each
// check to <folder>/checks.txt, with the pictures the model would have seen. Where a check needs the person's keyboard it
// writes <folder>/press.txt and waits: run.sh presses Escape twice on the machine's own keyboard.
if (args is ["serve", var port, var program])
    return await Serve.RunAsync(int.Parse(port), program);

var folder = args[0];
Directory.CreateDirectory(folder);
var log = new StreamWriter(Path.Combine(folder, "checks.txt")) { AutoFlush = true };
Console.SetError(log);
var failed = 0;
void Say(bool good, string what)
{
    failed += good ? 0 : 1;
    log.WriteLine($"{(good ? "ok  " : "FAIL")} {what}");
}

var clock = TimeProvider.System;
var desktop = new WindowsDesktop();
var stop = new EmergencyStop(clock, desktop.ReleaseAll);
using var bubble = new BubbleWindow((0x40, 0xA0, 0xC0));
var harness = new Quiet();
using var work = new Work(harness, bubble, clock);
stop.Pulled += work.Stopped;
using var keyboard = new KeyboardWatch(stop);
using var hands = new Operator(desktop, stop, work, new DesktopSettings(), clock);
await PowerShell("Stop-Process -Name notepad,SystemSettings,cmd -Force -ErrorAction SilentlyContinue");
var turn = 0;
CallMeta Ask() => new() { ConversationId = "c", TurnId = $"t{++turn}", CallId = "k", TurnStartedAt = clock.GetUtcNow() };
var picture = 0;
async Task<ToolOutcome> See(string name, Task<ToolOutcome> call)
{
    var watch = Stopwatch.StartNew();
    var outcome = await call;
    log.WriteLine($"     {name}: {outcome.Content} [{watch.ElapsedMilliseconds} ms]");
    foreach (var shown in outcome.Pictures)
        File.WriteAllBytes(Path.Combine(folder, $"{++picture:00}-{name}.png"), shown.Bytes.ToArray());
    await Task.Delay(200);
    return outcome;
}

async Task Check(string name, Func<Task> body)
{
    try
    {
        log.WriteLine($"--- {name}");
        await body();
    }
    catch (Exception ex)
    {
        Say(false, $"{name}: {ex}");
    }
}

await Check("the screen", async () =>
{
    foreach (var m in desktop.Monitors())
        log.WriteLine($"     monitor {m.Number}: {m.Bounds} primary {m.Primary} scale {m.Scale}");
    Say(stop.Heard, "the emergency stop is listened for");
    var outcome = await See("monitor", hands.LookAtMonitorAsync(Ask(), 1, default));
    Say(outcome.Pictures.Count == 1, "a monitor is shown");
});

await Check("notepad", async () =>
{
    var call = Ask();
    var opened = await See("open", hands.OpenAsync(call, "Notepad", default));
    Say(desktop.Focused()?.Program == "notepad", $"Notepad is in front (it is {desktop.Focused()?.Program})");
    const string text = "The assistant was here.\nñ, ü, € and 日本 too; 50% {ok} [x] C:\\a+b";
    var typed = await See("type", hands.TypeAsync(call, text, default));
    Say(typed.Pictures.Count == 1, "typing changed the screen");
    await See("select", hands.PressAsync(call, "Ctrl+A", default));
    await See("copy", hands.PressAsync(call, "Ctrl+C", default));
    var clipboard = await PowerShell("[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false); Get-Clipboard -Raw");
    Say(clipboard.TrimEnd().ReplaceLineEndings("\n") == text, $"the text arrived as it was typed: {clipboard.Trim()}");
    var again = await See("nothing", hands.PressAsync(call, "Shift", default));
    Say(again.Pictures.Count == 0 && again.Content.EndsWith("did not change."), "a key without effect says so, past the blinking caret");
    var menu = await See("menu", hands.PressAsync(call, "Alt+F", default));
    Say(menu.Pictures.Count == 1, "an open menu is seen");
    await See("escape", hands.PressAsync(call, "Escape", default));
    var twice = await See("escape-again", hands.PressAsync(call, "Escape", default));
    Say(!twice.Terminate, "the agent's own Escapes do not pull the stop");
});

await Check("file explorer", async () =>
{
    var file = Path.Combine(folder, "double-click-me.txt");
    File.WriteAllText(file, "opened");
    using (Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{file}\"")))
    {
    }

    await Task.Delay(3000);
    var call = Ask();
    await See("explorer", hands.SwitchAsync(call, "explorer", default));
    await See("open-selected", hands.PressAsync(call, "Enter", default));
    Say(desktop.Focused()?.Title.Contains("double-click-me") == true, $"Enter opens the selected file (in front: {desktop.Focused()?.Title})");
    await See("close", hands.PressAsync(call, "Alt+F4", default));
});

await Check("pointer", async () =>
{
    // The recycle bin stands at the top left of an empty desktop.
    var call = Ask();
    await See("show-desktop", hands.PressAsync(call, "Win+D", default));
    await See("desktop", hands.LookAtMonitorAsync(call, 1, default));
    await See("click", hands.ClickAsync(call, "Recycle Bin", 38, 45, MouseButton.Left, 1, "Clicked.", default));
    var at = desktop.At((int)(38 * desktop.Monitors()[0].Bounds.Width / 1000.0), 40);
    log.WriteLine($"     under the pointer: {at}");
    await See("desktop-2", hands.LookAtMonitorAsync(call, 1, default));
    await See("open-item", hands.ClickAsync(call, "Recycle Bin", 38, 45, MouseButton.Left, 2, "Double-clicked.", default));
    Say(desktop.Focused()?.Title == "Recycle Bin", $"a double click opens the recycle bin (in front: {desktop.Focused()?.Title})");
    await See("close-bin", hands.PressAsync(call, "Alt+F4", default));
});

await Check("settings and switching", async () =>
{
    var call = Ask();
    await See("settings", hands.OpenAsync(call, "Settings", default));
    Say(desktop.Focused()?.Title == "Settings", $"Settings is in front (it is {desktop.Focused()?.Title})");
    var listed = await See("windows", hands.WindowsAsync(call, default));
    Say(listed.Content.Contains("notepad"), "the open windows are listed");
    await See("switch", hands.SwitchAsync(call, "notepad", default));
    Say(desktop.Focused()?.Program == "notepad", "a window is brought to the front");
    await See("switch-back", hands.SwitchAsync(call, "Settings", default));
    Say(desktop.Focused()?.Title == "Settings", "and the other again, without a click between");
});

await Check("off limits", async () =>
{
    var call = Ask();
    using (Process.Start(new ProcessStartInfo("cmd.exe") { UseShellExecute = true }))
    {
    }

    await Task.Delay(2000);
    await See("switch-cmd", hands.SwitchAsync(call, "cmd", default));
    var typed = await See("type-cmd", hands.TypeAsync(call, "echo no", default));
    Say(typed.Content.Contains("is a terminal"), $"a terminal takes no text (in front: {desktop.Focused()})");
    await PowerShell("Stop-Process -Name cmd -Force");
});

await Check("the bubble", async () =>
{
    var monitor = desktop.Monitors()[0];
    var corner = new Area(monitor.Bounds.Right - 160, monitor.Bounds.Bottom - 200, 160, 160);
    bubble.Hide();
    await Task.Delay(1500);
    var without = desktop.Capture(corner);
    bubble.Show(monitor);
    await Task.Delay(1500);
    var with = desktop.Capture(corner);
    Say(!with.DiffersFrom(without), "the bubble is in no screenshot of the agent's");
    File.WriteAllText(Path.Combine(folder, "bubble.txt"), "shown");
    await Task.Delay(4000);
    Say(desktop.At(corner.X + 100, corner.Y + 80)?.Program != "windows-checks", "a click passes through it");
    bubble.Hide();
});

await Check("the emergency stop", async () =>
{
    var call = Ask();
    await See("switch-notepad", hands.SwitchAsync(call, "notepad", default));
    await See("clear", hands.PressAsync(call, "Ctrl+A", default));
    long pulled = 0, last = 0, told = 0;
    stop.Pulled += () => pulled = Stopwatch.GetTimestamp();
    harness.OnHalt = () => told = Stopwatch.GetTimestamp();
    var typing = hands.TypeAsync(call, new string('x', 3000), default);
    await Task.Delay(1500);
    File.WriteAllText(Path.Combine(folder, "press.txt"), "now");
    var outcome = await typing;
    last = Stopwatch.GetTimestamp();
    Say(outcome.Terminate && outcome.Content == EmergencyStop.StoppedText, $"two presses of Escape stop the typing: {outcome.Content}");
    Say(pulled != 0 && last - pulled < Stopwatch.Frequency / 20, $"the tool ended {(last - pulled) * 1000.0 / Stopwatch.Frequency:0.0} ms after the stop was pulled");
    var before = desktop.Capture(desktop.Focused()!.Bounds);
    await Task.Delay(1000);
    Say(!desktop.Capture(desktop.Focused()!.Bounds).DiffersFrom(before), "nothing more is typed after it");
    Say(told != 0, "the harness was told");
    Say((await hands.PressAsync(call, "Enter", default)).Terminate, "the stopped turn stays refused");
    Say(!(await hands.PressAsync(Ask(), "Ctrl+Z", default)).Terminate, "a new instruction works");
});

await PowerShell("Stop-Process -Name notepad,SystemSettings -Force -ErrorAction SilentlyContinue");
log.WriteLine(failed == 0 ? "ALL GOOD" : $"{failed} FAILED");
log.Dispose();
File.WriteAllText(Path.Combine(folder, "done.txt"), failed.ToString());
return failed;

static async Task<string> PowerShell(string command)
{
    var start = new ProcessStartInfo("powershell.exe") { CreateNoWindow = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8 };
    foreach (var argument in (string[])["-NoProfile", "-NonInteractive", "-Command", command])
        start.ArgumentList.Add(argument);
    using var process = Process.Start(start)!;
    var output = await process.StandardOutput.ReadToEndAsync();
    await process.WaitForExitAsync();
    return output;
}

/// <summary>A harness whose turns go on until the check ends.</summary>
internal sealed class Quiet : IHarnessLink
{
    public Action OnHalt { get; set; } = () => { };

    public Task<bool> HaltAsync(CancellationToken cancellationToken)
    {
        OnHalt();
        return Task.FromResult(true);
    }

    public async Task<bool> TurnEndedAsync(string turnId, CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.Infinite, cancellationToken);
        return true;
    }
}

/// <summary>
/// Runs the agent in the signed-in session and lends its standard input and output to whoever connects to a port of this
/// machine, one at a time: how a harness on another computer starts it for a trial.
/// </summary>
internal static class Serve
{
    public static async Task<int> RunAsync(int port, string program)
    {
        var listener = new System.Net.Sockets.TcpListener(System.Net.IPAddress.Loopback, port);
        listener.Start();
        while (true)
        {
            using var client = await listener.AcceptTcpClientAsync();
            await using var stream = client.GetStream();
            using var agent = Process.Start(new ProcessStartInfo(program) { CreateNoWindow = true, RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true })!;
            await using var log = File.Create(Path.Combine(Path.GetDirectoryName(program)!, "agent.log"));
            var errors = agent.StandardError.BaseStream.CopyToAsync(log);
            var output = agent.StandardOutput.BaseStream.CopyToAsync(stream);
            await PumpAsync(stream, agent.StandardInput.BaseStream);
            agent.StandardInput.Close();
            if (!agent.WaitForExit(5000))
                agent.Kill();
            await Task.WhenAll(errors, output).ContinueWith(_ => { });
        }
    }

    // Each message goes on as it comes: the process's input is buffered otherwise.
    private static async Task PumpAsync(Stream from, Stream to)
    {
        var buffer = new byte[65536];
        try
        {
            for (int read; (read = await from.ReadAsync(buffer)) > 0;)
            {
                await to.WriteAsync(buffer.AsMemory(0, read));
                await to.FlushAsync();
            }
        }
        catch (IOException)
        {
        }
    }
}
