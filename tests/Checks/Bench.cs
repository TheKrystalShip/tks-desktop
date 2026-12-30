using System.Diagnostics;

using TheKrystalShip.Agent.Mcp;
using TheKrystalShip.Desktop;
using TheKrystalShip.Desktop.Bubble;
using TheKrystalShip.Desktop.Captures;
using TheKrystalShip.Desktop.Clipboards;
using TheKrystalShip.Desktop.Harness;
using TheKrystalShip.Desktop.Pages;
using TheKrystalShip.Desktop.Screen;
using TheKrystalShip.Desktop.Stop;
using TheKrystalShip.Desktop.Tools;

namespace Desktop.Checks;

/// <summary>The agent on this system's own desktop, and the report of what came of each check.</summary>
internal sealed class Bench : IDisposable
{
    private readonly StreamWriter _log;
    private readonly BubbleThread _bubble;
    private readonly IDisposable _watch;
    private readonly OutlineThread? _outline;
    private int _turn;
    private int _picture;

    public Bench(string folder)
    {
        Folder = folder;
        Directory.CreateDirectory(folder);
        _log = new StreamWriter(Path.Combine(folder, "checks.txt")) { AutoFlush = true };
        Console.SetError(_log);
        Desktop = Platform.Here();
        Note(Desktop.Told());
        Stop = new EmergencyStop(TimeProvider.System, Desktop.Hands.ReleaseAll);
        _bubble = new BubbleThread(Desktop.Bubble!, new DesktopSettings().Accent);
        Work = new Work(Harness, _bubble, TimeProvider.System);
        Stop.Pulled += Work.Stopped;
        _watch = Desktop.Watch(Stop);
        Hands = new Operator(Desktop, Stop, Work, OffLimits.Read(AppContext.BaseDirectory, Folder), new DesktopSettings(), new PageSignals(), TimeProvider.System,
            Desktop.Outline is null ? null : new CaptureParts(_outline = new OutlineThread(Desktop.Outline), _ => Task.FromResult<ICaptureTalk>(new BubbleTalk(_bubble, new DesktopSettings().Accent)), Folder, Folder),
            Desktop.Clipboard is null ? null : new ClipboardHistory(Path.Combine(Folder, "clipboard"), TimeProvider.System));
    }

    public string Folder { get; }
    public Platform Desktop { get; }
    public EmergencyStop Stop { get; }
    public Quiet Harness { get; } = new();
    public Work Work { get; }
    public Operator Hands { get; }
    public IBubble Bubble => _bubble;
    public int Failed { get; private set; }

    public CallMeta Ask() => new() { ConversationId = "c", TurnId = $"t{++_turn}", CallId = "k", TurnStartedAt = TimeProvider.System.GetUtcNow() };

    public void Note(string what) => _log.WriteLine("     " + what);

    public void Say(bool good, string what)
    {
        Failed += good ? 0 : 1;
        _log.WriteLine($"{(good ? "ok  " : "FAIL")} {what}");
    }

    /// <summary>Tells run.sh something is ready for it to do from outside.</summary>
    public void Signal(string name) => File.WriteAllText(Path.Combine(Folder, name + ".txt"), "now");

    /// <summary>Has run.sh do something to the machine itself, with QEMU's own commands: something is plugged in, or a cable pulled out.</summary>
    /// <param name="name">Letters and hyphens, and no other's.</param>
    public void Machine(string name, params string[] orders)
    {
        // It is there whole or not at all.
        var file = Path.Combine(Folder, $"machine-{name}.txt");
        File.WriteAllLines(file + "~", orders);
        File.Move(file + "~", file);
    }

    public async Task<ToolOutcome> See(string name, Task<ToolOutcome> call)
    {
        var watch = Stopwatch.StartNew();
        var outcome = await call;
        Note($"{name}: {outcome.Content} [{watch.ElapsedMilliseconds} ms]");
        foreach (var shown in outcome.Pictures)
            await File.WriteAllBytesAsync(Path.Combine(Folder, $"{++_picture:00}-{name}.png"), shown.Bytes.ToArray());
        await Task.Delay(200);
        return outcome;
    }

    /// <summary>What the model is told of the computer holds these words, and is known at once: it is read around every action.</summary>
    public void Computer(params string[] words)
    {
        const int quick = 50;
        Hands.Beside();
        var watch = Stopwatch.StartNew();
        var told = Hands.Beside();
        var took = watch.Elapsed.TotalMilliseconds;
        Note($"{told} [{took:0.0} ms]");
        Say(words.All(told.Contains), $"the model is told what is open: {string.Join(", ", words)}");
        Say(took < quick, $"what is open is known within {quick} ms ({took:0.0})");
    }

    /// <summary>The check to run, or several joined by commas; null for all.</summary>
    public string? Only { get; init; }

    private bool _ran;

    /// <summary>A name that is no check's has checked nothing, which is no good result.</summary>
    public void Ended()
    {
        if (!_ran)
            Say(false, $"there is no check named '{Only}'");
    }

    public async Task Check(string name, Func<Task> body)
    {
        if (Only?.Split(',').Contains(name) == false)
            return;
        _ran = true;
        try
        {
            _log.WriteLine($"--- {name}");
            await body();
        }
        catch (Exception ex)
        {
            Say(false, $"{name}: {ex}");
        }
    }

    /// <summary>The keys that are held, which the system tells whoever holds them.</summary>
    public Task HeldAsync() => Check("held keys", async () =>
    {
        foreach (var (key, name) in ((string, string)[])[("ctrl", "Ctrl"), ("shift", "Shift")])
        {
            Say(Desktop.Hands.Held().Count == 0, $"no key is held (held: {string.Join(", ", Desktop.Hands.Held())})");
            Desktop.Hands.Key(key, true);
            await Task.Delay(100);
            Say(Desktop.Hands.Held().SequenceEqual([name]), $"{name} is known to be held");
            var refused = await See("while-held", Hands.PressAsync(Ask(), "a", null, default));
            Say(refused.Content.Contains($"holding {name}"), "and nothing is pressed meanwhile");
            Desktop.Hands.Key(key, false);
            await Task.Delay(100);
        }
    });

    /// <summary>The bubble in the corner of the main monitor: seen from outside, and by nothing of the agent's.</summary>
    public Task BubbleAsync() => Check("the bubble", async () =>
    {
        var monitor = Desktop.Screen.Monitors()[0];
        // Without the taskbar, whose clock changes.
        var corner = new Area(monitor.Bounds.Right - 160, monitor.Bounds.Bottom - 200, 160, 200 - (int)(40 * monitor.Scale));
        Bubble.Hide();
        await Task.Delay(1500);
        var without = Desktop.Screen.Capture(corner);
        Bubble.Show(monitor);
        await Task.Delay(1500);
        var with = Desktop.Screen.Capture(corner);
        await File.WriteAllBytesAsync(Path.Combine(Folder, "corner-without.png"), without.Png());
        await File.WriteAllBytesAsync(Path.Combine(Folder, "corner-with.png"), with.Png());
        Say(!with.DiffersFrom(without), "the bubble is in no picture of the agent's");
        await Task.Delay(100);
        Signal("bubble");
        await Task.Delay(4000);
        Bubble.Hide();
    });

    /// <summary>The emergency stop, pulled on the machine's own keyboard while <paramref name="ready"/>'s window takes text.</summary>
    public Task StopAsync(Func<CallMeta, Task> ready) => Check("the emergency stop", async () =>
    {
        var call = Ask();
        await ready(call);
        await See("clear", Hands.PressAsync(call, "Ctrl+A", null, default));
        long pulled = 0, told = 0;
        var (began, wall, pulledWall) = (Stopwatch.GetTimestamp(), DateTime.UtcNow, default(DateTime));
        Stop.Pulled += () => (pulled, pulledWall) = (Stopwatch.GetTimestamp(), DateTime.UtcNow);
        Harness.OnHalt = () => told = Stopwatch.GetTimestamp();
        var typing = Hands.TypeAsync(call, new string('x', 3000), null, null, null, default);
        await Task.Delay(1500);
        Signal("press");
        var outcome = await typing;
        var ended = Stopwatch.GetTimestamp();
        var endedWall = DateTime.UtcNow;
        Note($"pulled {Stopwatch.GetElapsedTime(began, pulled).TotalSeconds:0.00} s after the typing was asked for, or {(pulledWall - wall).TotalSeconds:0.00} s by the clock on the wall; "
            + $"ended {Stopwatch.GetElapsedTime(began, ended).TotalSeconds:0.00} s after it, or {(endedWall - wall).TotalSeconds:0.00} s");
        Say(outcome.Terminate && outcome.Content == EmergencyStop.StoppedText, $"two presses of Escape stop the typing: {outcome.Content}");
        Say(pulled != 0 && ended - pulled < Stopwatch.Frequency / 20, $"the tool ended {(ended - pulled) * 1000.0 / Stopwatch.Frequency:0.0} ms after the stop was pulled");
        await Task.Delay(500);
        // Counted where the program says what it holds, and seen where it does not.
        int? Typed() => Desktop.Names?.Controls(Desktop.Windows.Focused()!).FirstOrDefault(c => c.Kind == ControlKind.Field && c.Focused)?.Value?.Count(c => c == 'x');
        var (before, count) = (Desktop.Screen.Glance(Desktop.Windows.Focused()!.Bounds), Typed());
        await Task.Delay(1000);
        var (moved, after) = (Desktop.Screen.Glance(Desktop.Windows.Focused()!.Bounds).DiffersFrom(before), Typed());
        Note($"{count} characters half a second after the stop, {after} a second later; the picture {(moved ? "changed" : "is the same")}; in front: {Desktop.Windows.Focused()?.Title}");
        Say(count is null ? !moved : count == after, "nothing more is typed after it");
        Say(told != 0, "the harness was told");
        Say((await Hands.PressAsync(call, "Enter", null, default)).Terminate, "the stopped turn stays refused");
        Say(!(await Hands.PressAsync(Ask(), "Ctrl+Z", null, default)).Terminate, "a new instruction works");
    });

    public void Dispose()
    {
        _log.WriteLine(Failed == 0 ? "ALL GOOD" : $"{Failed} FAILED");
        _watch.Dispose();
        Hands.Dispose();
        _outline?.Dispose();
        _bubble.Dispose();
        Desktop.Dispose();
        _log.Dispose();
        Signal("done");
    }

    /// <summary>What a program of the system writes.</summary>
    public static async Task<string> RunAsync(string program, params string[] arguments)
    {
        var start = new ProcessStartInfo(program) { CreateNoWindow = true, RedirectStandardOutput = true, StandardOutputEncoding = System.Text.Encoding.UTF8 };
        foreach (var argument in arguments)
            start.ArgumentList.Add(argument);
        using var process = Process.Start(start)!;
        var output = await process.StandardOutput.ReadToEndAsync();
        await process.WaitForExitAsync();
        return output;
    }
}

/// <summary>A harness that hears every halt.</summary>
internal sealed class Quiet : IHarnessLink
{
    public Action OnHalt { get; set; } = () => { };

    public Task<bool> HaltAsync(CancellationToken cancellationToken)
    {
        OnHalt();
        return Task.FromResult(true);
    }
}
