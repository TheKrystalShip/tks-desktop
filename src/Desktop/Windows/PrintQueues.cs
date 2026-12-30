using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Waiting;

namespace TheKrystalShip.Desktop.Windows;

/// <summary>The person's documents in the queues of their printers.</summary>
[SupportedOSPlatform("windows10.0.19041")]
internal sealed unsafe partial class PrintQueues : IPrinting
{
    private const int Paused = 0x1, Error = 0x2, Deleting = 0x4, Offline = 0x20, NoPaper = 0x40, Printed = 0x80, Deleted = 0x100, Blocked = 0x200, Person = 0x400, Complete = 0x1000;

    private readonly Lock _gate = new();
    private readonly HashSet<string> _cancelled = new(StringComparer.Ordinal);

    public IReadOnlyList<Printout> Now()
    {
        var found = new List<Printout>();
        foreach (var printer in Printers())
        {
            if (OpenPrinterW(printer, out var held, 0) == 0)
                continue;
            Of(printer, held, found);
            ClosePrinter(held);
        }

        return found;
    }

    public bool Failed(string id)
    {
        lock (_gate)
            return _cancelled.Contains(id);
    }

    private static List<string> Printers()
    {
        const int local = 2, connections = 4, size = 24;
        EnumPrintersW(local | connections, 0, 4, null, 0, out var needed, out _);
        var names = new List<string>();
        if (needed <= 0)
            return names;
        fixed (byte* all = new byte[needed])
            if (EnumPrintersW(local | connections, 0, 4, all, needed, out _, out var count) != 0)
                for (var i = 0; i < count; i++)
                    if (Marshal.PtrToStringUni(*(nint*)(all + i * size)) is { Length: > 0 } name)
                        names.Add(name);
        return names;
    }

    // A job as Windows lays it out (JOB_INFO_1W): its number, the names, and how it stands.
    private void Of(string printer, nint held, List<Printout> found)
    {
        const int most = 100, size = 96, user = 24, document = 32, status = 56;
        EnumJobsW(held, 0, most, 1, null, 0, out var needed, out _);
        if (needed <= 0)
            return;
        fixed (byte* all = new byte[needed])
        {
            if (EnumJobsW(held, 0, most, 1, all, needed, out _, out var count) == 0)
                return;
            for (var job = all; job < all + count * size; job += size)
            {
                if (!Environment.UserName.Equals(Marshal.PtrToStringUni(*(nint*)(job + user)), StringComparison.OrdinalIgnoreCase))
                    continue;
                var (id, stands) = ($"{printer.Replace(',', ' ').Replace('|', ' ')}#{*(int*)job}", *(int*)(job + status));
                if ((stands & (Deleting | Deleted)) != 0 && (stands & (Printed | Complete)) == 0)
                    lock (_gate)
                        _cancelled.Add(id);
                // A printer may be set to keep what it has printed.
                if ((stands & (Printed | Complete | Deleted)) == 0)
                    found.Add(new Printout(id, Marshal.PtrToStringUni(*(nint*)(job + document)) is { Length: > 0 } name ? name : "A document", printer, Trouble(stands)));
            }
        }
    }

    private static string? Trouble(int stands) =>
        (stands & NoPaper) != 0 ? "The printer is out of paper"
        : (stands & Offline) != 0 ? "The printer is offline"
        : (stands & (Person | Blocked)) != 0 ? "The printer needs you"
        : (stands & Error) != 0 ? "The printer reports an error"
        : (stands & Paused) != 0 ? "Printing is paused" : null;

    [LibraryImport("winspool.drv", StringMarshalling = StringMarshalling.Utf16)] private static partial int OpenPrinterW(string name, out nint printer, nint defaults);
    [LibraryImport("winspool.drv")] private static partial int ClosePrinter(nint printer);
    [LibraryImport("winspool.drv")] private static partial int EnumPrintersW(int which, nint name, int level, byte* all, int size, out int needed, out int count);
    [LibraryImport("winspool.drv")] private static partial int EnumJobsW(nint printer, int first, int most, int level, byte* all, int size, out int needed, out int count);
}
