using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;

using TheKrystalShip.Desktop.Waiting;

namespace TheKrystalShip.Desktop.Windows;

/// <summary>The programs that run on Windows, and the end of one, which Windows tells whoever holds the process.</summary>
[SupportedOSPlatform("windows10.0.19041")]
internal sealed unsafe partial class RunningPrograms : IRuns
{
    private const uint Limited = 0x1000, Synchronize = 0x100000;

    // What takes commands in a terminal: what one of these started, and what is none itself, is a command somebody gave.
    private static readonly HashSet<string> Shells = new(StringComparer.OrdinalIgnoreCase) { "cmd", "powershell", "pwsh", "bash", "zsh", "fish", "sh", "nu", "elvish", "xonsh" };
    // A shell that was given something to do, and does not wait for a person.
    [GeneratedRegex(@"\s(-f(ile)?|-c(ommand)?|/c|-ec|-e(ncodedcommand)?)\s|\.(ps1|sh|cmd|bat)\b", RegexOptions.IgnoreCase)]
    private static partial Regex Given();

    private static readonly HashSet<string> Terminals = new(StringComparer.OrdinalIgnoreCase) { "conhost", "openconsole", "windowsterminal" };

    public IReadOnlyList<Run> All()
    {
        var found = new Dictionary<int, (int Parent, string Name)>();
        var snapshot = CreateToolhelp32Snapshot(2, 0);
        if (snapshot == -1)
            return [];
        try
        {
            var one = new ProcessEntry { Bytes = (uint)sizeof(ProcessEntry) };
            for (var more = Process32FirstW(snapshot, ref one); more != 0; more = Process32NextW(snapshot, ref one))
                found[(int)one.Process] = ((int)one.Parent, Path.GetFileNameWithoutExtension(new string(one.File)));
        }
        finally
        {
            Native.CloseHandle(snapshot);
        }

        var runs = new Dictionary<int, Run>();
        foreach (var (id, (parent, name)) in found)
            // One that may not even be asked when it began is the system's own.
            if (Began(id, out var command, wanted: found.TryGetValue(parent, out var by) && Shells.Contains(by.Name)) is { } began)
                runs[id] = new Run(id, parent, began, name, command);
        var mine = Run.OfThis(runs);
        return
        [
            .. runs.Values.Where(r => !mine.Contains(r.Id))
                // A number is given anew once its process has ended: one that began later did not start this one.
                .Select(r => runs.TryGetValue(r.Parent, out var by) && by.Began <= r.Began ? r with { InTerminal = Shells.Contains(by.Name) && (!Shells.Contains(r.Name) || Given().IsMatch(r.Command)) && !Terminals.Contains(r.Name) && !HasWindow(r.Id) } : r with { Parent = 0 }),
        ];
    }

    // A program with a window that was started from a terminal is no command that ends there: Notepad gives the terminal back at once.
    private static bool HasWindow(int process)
    {
        try
        {
            using var one = System.Diagnostics.Process.GetProcessById(process);
            return one.MainWindowHandle != 0;
        }
        catch (Exception ex) when (ex is ArgumentException or InvalidOperationException)
        {
            // It has ended meanwhile.
            return false;
        }
    }

    private static long? Began(int process, out string command, bool wanted)
    {
        command = "";
        var handle = Native.OpenProcess(Limited, 0, (uint)process);
        if (handle == 0)
            return null;
        try
        {
            if (GetProcessTimes(handle, out var began, out _, out _, out _) == 0)
                return null;
            if (wanted)
                command = CommandOf(handle);
            return DateTimeOffset.FromFileTime(began).ToUnixTimeMilliseconds();
        }
        finally
        {
            Native.CloseHandle(handle);
        }
    }

    // Windows gives the line a program was started with to whoever may ask when it began.
    private static string CommandOf(nint process)
    {
        const int commandLine = 60;
        var buffer = new byte[66_000];
        fixed (byte* at = buffer)
        {
            if (NtQueryInformationProcess(process, commandLine, at, (uint)buffer.Length, out _) != 0)
                return "";
            // Its length in bytes, and where the text stands in the same block.
            var length = *(ushort*)at;
            var text = *(char**)(at + sizeof(nint));
            return text is null ? "" : new string(text, 0, length / 2);
        }
    }

    public string Called(Run run)
    {
        var handle = Native.OpenProcess(Limited, 0, (uint)run.Id);
        if (handle == 0)
            return run.Name;
        try
        {
            var buffer = stackalloc char[1024];
            uint length = 1024;
            return Native.QueryFullProcessImageNameW(handle, 0, buffer, ref length) != 0 ? OpenWindows.NameOf(new string(buffer, 0, (int)length)) : run.Name;
        }
        finally
        {
            Native.CloseHandle(handle);
        }
    }

    public IEnd? Follow(Run run, Action ended)
    {
        var handle = Native.OpenProcess(Limited | Synchronize, 0, (uint)run.Id);
        return handle == 0 ? null : new End(handle, ended);
    }

    private sealed class End : IEnd
    {
        private readonly Lock _gate = new();
        private nint _process;

        public End(nint process, Action ended)
        {
            _process = process;
            new Thread(() =>
            {
                // It looks up now and then, so that it is gone soon after nobody follows any more.
                while (true)
                {
                    lock (_gate)
                        if (_process == 0)
                            return;
                    var waited = WaitForSingleObject(process, 500);
                    if (waited == 0)
                    {
                        ended();
                        return;
                    }

                    if (waited != 258)
                        return;
                }
            }) { IsBackground = true, Name = "a program's end" }.Start();
        }

        public bool Over
        {
            get
            {
                lock (_gate)
                    return _process == 0 || WaitForSingleObject(_process, 0) == 0;
            }
        }

        public int? Code
        {
            get
            {
                lock (_gate)
                    return _process != 0 && Over && GetExitCodeProcess(_process, out var code) != 0 ? code : null;
            }
        }

        public void Dispose()
        {
            nint process;
            lock (_gate)
                (process, _process) = (_process, 0);
            if (process != 0)
                // The thread may be waiting for it still, for half a second at most.
                _ = Task.Delay(1000).ContinueWith(_ => Native.CloseHandle(process), TaskScheduler.Default);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessEntry
    {
        public uint Bytes, Usage, Process;
        public nint Heap;
        public uint Module, Threads, Parent;
        public int Priority;
        public uint Flags;
        public fixed char File[260];
    }

    [LibraryImport("kernel32")] private static partial nint CreateToolhelp32Snapshot(uint what, uint process);
    [LibraryImport("kernel32")] private static partial int Process32FirstW(nint snapshot, ref ProcessEntry one);
    [LibraryImport("kernel32")] private static partial int Process32NextW(nint snapshot, ref ProcessEntry one);
    [LibraryImport("kernel32")] private static partial int GetProcessTimes(nint process, out long began, out long ended, out long kernel, out long user);
    [LibraryImport("kernel32")] private static partial uint WaitForSingleObject(nint what, uint milliseconds);
    [LibraryImport("kernel32")] private static partial int GetExitCodeProcess(nint process, out int code);
    [LibraryImport("ntdll")] private static partial int NtQueryInformationProcess(nint process, int what, void* data, uint length, out uint needed);
}
