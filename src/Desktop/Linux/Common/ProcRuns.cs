using System.Globalization;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

using TheKrystalShip.Desktop.Waiting;

namespace TheKrystalShip.Desktop.Linux.Common;

/// <summary>The programs that run on a Linux, as the kernel lists them, and the end of one, which the kernel tells whoever holds it (<c>pidfd</c>).</summary>
[SupportedOSPlatform("linux")]
internal sealed unsafe partial class ProcRuns : IRuns
{
    private static readonly long Ticks = sysconf(2);
    private static readonly long Booted = BootTime();

    public IReadOnlyList<Run> All()
    {
        var runs = new Dictionary<int, Run>();
        foreach (var folder in Directory.EnumerateDirectories("/proc"))
            if (int.TryParse(Path.GetFileName(folder), CultureInfo.InvariantCulture, out var id) && Read(id) is { } run)
                runs[id] = run;
        var mine = Run.OfThis(runs);
        return [.. runs.Values.Where(r => !mine.Contains(r.Id))];
    }

    // One of the kernel's own has no command, and one that ended while it was read has nothing.
    private static Run? Read(int id)
    {
        try
        {
            var stat = File.ReadAllText($"/proc/{id}/stat");
            // The name stands in brackets and may hold some itself.
            var rest = stat[(stat.LastIndexOf(')') + 2)..].Split(' ');
            var command = Encoding.UTF8.GetString(File.ReadAllBytes($"/proc/{id}/cmdline")).TrimEnd('\0').Split('\0');
            if (rest[0] is "Z" or "X" || command is [""])
                return null;
            int Number(int at) => int.Parse(rest[at], CultureInfo.InvariantCulture);
            var (parent, group, session, terminal, front) = (Number(1), Number(2), Number(3), Number(4), Number(5));
            var began = Booted + long.Parse(rest[19], CultureInfo.InvariantCulture) * 1000 / Ticks;
            var name = Path.GetFileName(command[0].Split(' ')[0]);
            return new Run(id, parent, began, name.Length == 0 ? Path.GetFileName(command[0]) : name.TrimStart('-'), string.Join(' ', command),
                // The shell gives the terminal to the command it runs, and has it itself otherwise.
                InTerminal: terminal != 0 && id == group && group == front && id != session);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or FormatException or IndexOutOfRangeException or ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    public string Called(Run run) =>
        DesktopEntries.All(Environment.GetEnvironmentVariable).FirstOrDefault(e => Path.GetFileName(e.Command[0]).Equals(run.Name, StringComparison.OrdinalIgnoreCase))?.Name ?? run.Name;

    public IEnd? Follow(Run run, Action ended)
    {
        const int pidfdOpen = 434;
        var held = (int)syscall(pidfdOpen, run.Id, 0);
        if (held < 0)
            return null;
        // Its number may have been given to another one before it was held.
        if (Read(run.Id)?.Began != run.Began)
        {
            close(held);
            return null;
        }

        return new End(held, ended);
    }

    private sealed class End : IEnd
    {
        private readonly Lock _gate = new();
        private int _held;

        public End(int held, Action ended)
        {
            _held = held;
            new Thread(() =>
            {
                while (true)
                {
                    lock (_gate)
                        if (_held < 0)
                            return;
                    if (Waited(held, 500))
                    {
                        ended();
                        return;
                    }
                }
            }) { IsBackground = true, Name = "a program's end" }.Start();
        }

        public bool Over
        {
            get
            {
                lock (_gate)
                    return _held < 0 || Waited(_held, 0);
            }
        }

        public int? Code
        {
            get
            {
                lock (_gate)
                    return _held < 0 ? null : CodeOf(_held);
            }
        }

        // What it ended with, also for a program that is not this one's child. A kernel that does not know the question leaves its bit out of the answer.
        private static int? CodeOf(int held)
        {
            const ulong exit = 1 << 3;
            const nuint getInfo = 0xC040FF0B;
            var info = stackalloc byte[64];
            new Span<byte>(info, 64).Clear();
            *(ulong*)info = exit;
            if (ioctl(held, getInfo, info) != 0 || (*(ulong*)info & exit) == 0)
                return null;
            var status = *(int*)(info + 60);
            // One that a signal ended says which in the lower part.
            return (status & 0x7F) != 0 ? 128 + (status & 0x7F) : (status >> 8) & 0xFF;
        }

        private static bool Waited(int held, int milliseconds)
        {
            var one = new Waiting { File = held, Wanted = 1 };
            return poll(&one, 1, milliseconds) > 0;
        }

        public void Dispose()
        {
            int held;
            lock (_gate)
                (held, _held) = (_held, -1);
            if (held >= 0)
                // The thread may be waiting for it still, for half a second at most.
                _ = Task.Delay(1000).ContinueWith(_ => close(held), TaskScheduler.Default);
        }
    }

    private static long BootTime()
    {
        var line = File.ReadLines("/proc/stat").First(l => l.StartsWith("btime ", StringComparison.Ordinal));
        return long.Parse(line[6..], CultureInfo.InvariantCulture) * 1000;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Waiting { public int File; public short Wanted, Got; }

    [LibraryImport("libc")] private static partial long syscall(long number, int process, uint flags);
    [LibraryImport("libc")] private static partial int close(int file);
    [LibraryImport("libc")] private static partial int poll(Waiting* files, ulong count, int milliseconds);
    [LibraryImport("libc")] private static partial int ioctl(int file, nuint what, void* with);
    [LibraryImport("libc")] private static partial long sysconf(int name);
}
