using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.App;

namespace TheKrystalShip.Desktop.Windows.App;

/// <summary>
/// The programs the app runs, from <see cref="Start"/> on and for exactly as long as it does. Each is started again when it ends, its output goes to
/// <c>logs\&lt;name&gt;.log</c> (the run before is kept as <c>.log.1</c>), and Windows ends every one of them with this process, however it ends.
/// </summary>
/// <remarks>
/// That is a job object that closes with its last handle. What a program of the job starts is outside it: the harness's agent
/// ends with the harness, and what the agent opened for the person is theirs and stays.
/// </remarks>
[SupportedOSPlatform("windows10.0.19041")]
internal sealed class Stack : IDisposable
{
    private readonly string _logs;
    private readonly nint _job;
    private readonly Lock _gate = new();
    private readonly Dictionary<string, Process> _running = [];
    private readonly HashSet<string> _asked = [];
    // The programs that are kept running, each until its source is cancelled, and the last work on each, ended or not.
    private readonly Dictionary<string, CancellationTokenSource> _kept = [];
    private readonly Dictionary<string, Task> _work = [];
    private volatile IReadOnlyDictionary<string, string> _environment = new Dictionary<string, string>();
    private readonly CancellationTokenSource _ending = new();

    /// <summary>Told when a program ended that nobody asked to, from any thread.</summary>
    public event Action<string>? Ended;

    public Stack(string logs)
    {
        _logs = logs;
        const uint killOnClose = 0x2000, silentBreakaway = 0x1000;
        const int extendedLimits = 9;
        _job = AppNative.CreateJobObjectW(0, 0);
        var limits = new AppNative.JobLimits { Flags = killOnClose | silentBreakaway };
        if (_job == 0 || AppNative.SetInformationJobObject(_job, extendedLimits, limits, (uint)Marshal.SizeOf<AppNative.JobLimits>()) == 0)
            throw new Win32Exception(Marshal.GetLastPInvokeError());
    }

    /// <summary>Starts the programs that do not run yet, or those of them that are named.</summary>
    /// <param name="plan">What they are, which from now on is what runs.</param>
    /// <exception cref="FileNotFoundException">A program is not there.</exception>
    public void Start(StackPlan plan, params string[] names)
    {
        StackProgram[] wanted;
        lock (_gate)
        {
            _environment = plan.Environment;
            wanted = [.. plan.Programs.Where(p => (names.Length == 0 ? !p.OnlyNamed : names.Contains(p.Name)) && !_kept.ContainsKey(p.Name))];
            if (wanted.FirstOrDefault(p => !File.Exists(p.File)) is { } missing)
                throw new FileNotFoundException($"{missing.File} is missing, so the {missing.Name} cannot start.", missing.File);
            foreach (var program in wanted)
            {
                var until = _kept[program.Name] = CancellationTokenSource.CreateLinkedTokenSource(_ending.Token);
                var before = _work.GetValueOrDefault(program.Name) ?? Task.CompletedTask;
                _work[program.Name] = Task.Run(async () =>
                {
                    // One that was ended lets go of its log and its port first.
                    await before.ConfigureAwait(false);
                    await KeepAsync(program, until.Token).ConfigureAwait(false);
                });
            }
        }
    }

    /// <summary>Ends a program for good, until it is started again. One that does not run is let be.</summary>
    public void Stop(string name)
    {
        lock (_gate)
        {
            if (!_kept.Remove(name, out var until))
                return;
            until.Cancel();
            if (_running.TryGetValue(name, out var process))
                End(process);
        }
    }

    private async Task KeepAsync(StackProgram program, CancellationToken until)
    {
        var retry = new Retry();
        while (!until.IsCancellationRequested)
        {
            var clock = Stopwatch.StartNew();
            try
            {
                var code = await RunAsync(program, until).ConfigureAwait(false);
                if (until.IsCancellationRequested)
                    return;
                Say($"{program.Name} ended with code {code}");
            }
            catch (Exception ex) when (ex is Win32Exception or IOException or InvalidOperationException)
            {
                Say($"{program.Name} could not run: {ex.Message}");
            }

            lock (_gate)
            {
                // It was ended to be started anew, and that is no failure of its own.
                if (_asked.Remove(program.Name))
                    continue;
            }

            Ended?.Invoke(program.Name);
            var wait = retry.After(clock.Elapsed);
            Say($"{program.Name} is started again in {wait.TotalSeconds:0} s");
            await Task.Delay(wait, until).ContinueWith(_ => { }, TaskScheduler.Default).ConfigureAwait(false);
        }
    }

    private async Task<int> RunAsync(StackProgram program, CancellationToken until)
    {
        var start = new ProcessStartInfo(program.File, program.Arguments)
        {
            WorkingDirectory = Path.GetDirectoryName(program.File)!,
            CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true,
        };
        foreach (var (key, value) in _environment.Where(v => program.Without is null || !v.Key.StartsWith(program.Without, StringComparison.Ordinal)).Concat(program.Own))
            start.Environment[key] = value;

        var log = Path.Combine(_logs, program.Name + ".log");
        if (File.Exists(log))
            File.Move(log, log + ".1", overwrite: true);
        await using var output = new FileStream(log, FileMode.Create, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete, bufferSize: 0);
        using var process = new Process { StartInfo = start };
        lock (_gate)
        {
            if (until.IsCancellationRequested)
                return 0;
            _asked.Remove(program.Name);
            process.Start();
            if (AppNative.AssignProcessToJobObject(_job, process.Handle) == 0)
            {
                var error = new Win32Exception(Marshal.GetLastPInvokeError());
                process.Kill();
                throw error;
            }

            _running[program.Name] = process;
        }

        Say($"{program.Name} started as process {process.Id}");
        // Each stream's lines go to the file as they come; a file opened with no buffer appends each write whole.
        var copies = new[] { process.StandardOutput, process.StandardError }.Select(async from =>
        {
            while (await from.ReadLineAsync().ConfigureAwait(false) is { } line)
            {
                var bytes = System.Text.Encoding.UTF8.GetBytes(line + "\n");
                lock (output)
                    output.Write(bytes);
            }
        }).ToArray();
        await process.WaitForExitAsync().ConfigureAwait(false);
        await Task.WhenAll(copies).ConfigureAwait(false);
        lock (_gate)
            _running.Remove(program.Name);
        return process.ExitCode;
    }

    /// <summary>Starts programs again at once, with another environment.</summary>
    public void Restart(IReadOnlyDictionary<string, string> environment, params string[] names)
    {
        lock (_gate)
        {
            _environment = environment;
            foreach (var name in names)
            {
                // One that is between two starts takes the new environment with the next.
                if (!_running.TryGetValue(name, out var process))
                    continue;
                _asked.Add(name);
                End(process);
            }
        }
    }

    private static void End(Process process)
    {
        try
        {
            process.Kill();
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            // It has ended already.
        }
    }

    /// <summary>Ends every program; each is started again as after any end of its own.</summary>
    public void Restart()
    {
        lock (_gate)
        {
            foreach (var process in _running.Values)
                End(process);
        }
    }

    private static void Say(string line) => DesktopApp.Log(line);

    /// <summary>Ends every program and waits until they are gone, which for the model server is once the graphics card has its memory back.</summary>
    public void Dispose()
    {
        Process[] running;
        lock (_gate)
        {
            _ending.Cancel();
            running = [.. _running.Values];
        }

        AppNative.TerminateJobObject(_job, 0);
        foreach (var process in running)
        {
            try
            {
                process.WaitForExit(10_000);
            }
            catch (InvalidOperationException)
            {
                // It was seen to end, and let go of, in the meantime.
            }
        }

        Native.CloseHandle(_job);
    }
}
