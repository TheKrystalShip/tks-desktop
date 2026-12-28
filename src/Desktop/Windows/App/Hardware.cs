using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.App;

namespace TheKrystalShip.Desktop.Windows.App;

/// <summary>What the computer has for a model: its graphics card, its free memory and its disks.</summary>
/// <remarks>DXGI's interfaces are called by their place in the table, which Windows fixes for good (<c>dxgi.h</c>).</remarks>
[SupportedOSPlatform("windows10.0.19041")]
internal static unsafe partial class Hardware
{
    private static readonly Guid Factory = new("770aae78-f26f-4dba-a829-253c83d1b387"), Device = new("54ec77fa-1377-44e6-8c32-88fd5f44c84c");

    [StructLayout(LayoutKind.Sequential)]
    private struct Adapter
    {
        public fixed char Name[128];
        public uint Vendor, Id, Subsystem, Revision;
        public nuint Memory, SystemMemory, SharedMemory;
        public long Luid;
        public uint Flags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatus
    {
        public uint Bytes, Load;
        public ulong Total, Free, TotalPage, FreePage, TotalVirtual, FreeVirtual, FreeExtended;
    }

    [LibraryImport("dxgi")] private static partial int CreateDXGIFactory1(in Guid id, out nint factory);
    [LibraryImport("kernel32")] private static partial int GlobalMemoryStatusEx(ref MemoryStatus status);

    /// <summary>The card a model would run on: the NVIDIA one with the most memory, or else the largest of any make. Null when there is none.</summary>
    public static GraphicsCard? Card()
    {
        const uint nvidia = 0x10DE, microsoft = 0x1414, software = 2;
        var cards = new List<GraphicsCard>();
        if (CreateDXGIFactory1(Factory, out var factory) < 0)
            return null;
        for (uint i = 0; ; i++)
        {
            nint adapter;
            if (((delegate* unmanaged<nint, uint, nint*, int>)Slot(factory, 12))(factory, i, &adapter) < 0)
                break;
            Adapter about;
            // Where there is no card, Windows draws by itself and lists that as a card of its own make.
            if (((delegate* unmanaged<nint, Adapter*, int>)Slot(adapter, 10))(adapter, &about) >= 0 && (about.Flags & software) == 0 && about.Vendor != microsoft)
            {
                long version;
                fixed (Guid* device = &Device)
                    if (((delegate* unmanaged<nint, Guid*, long*, int>)Slot(adapter, 9))(adapter, device, &version) < 0)
                        version = 0;
                var ours = about.Vendor == nvidia;
                cards.Add(new(new string(about.Name), (long)about.Memory, ours, ours ? Driver(version) : 0));
            }

            Marshal.Release(adapter);
        }

        Marshal.Release(factory);
        return cards.OrderByDescending(c => c.Nvidia).ThenByDescending(c => c.Bytes).FirstOrDefault();
    }

    // Windows numbers a driver 32.0.15.8088, and NVIDIA the same one 580.88: the last five digits.
    private static int Driver(long version) => (int)((((version >> 16) & 0xFFFF) % 10 * 10_000 + (version & 0xFFFF)) / 100);

    /// <summary>The bytes of the computer's memory that nothing uses.</summary>
    public static long FreeMemory()
    {
        var status = new MemoryStatus { Bytes = (uint)sizeof(MemoryStatus) };
        return GlobalMemoryStatusEx(ref status) != 0 ? (long)status.Free : 0;
    }

    /// <summary>The bytes free on the disk of a folder, which need not be there; null when it does not say.</summary>
    public static long? FreeDisk(string folder)
    {
        try
        {
            return new DriveInfo(Path.GetPathRoot(folder)!).AvailableFreeSpace;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return null;
        }
    }

    /// <summary>Where the models go when nobody says otherwise: the fixed disk with the most room, and on the one of Windows the person's own part of it.</summary>
    public static string ModelsFolder()
    {
        var windows = Path.GetPathRoot(Environment.SystemDirectory);
        var best = DriveInfo.GetDrives().Where(d => d is { DriveType: DriveType.Fixed, IsReady: true }).MaxBy(d => d.AvailableFreeSpace);
        return best is null || string.Equals(best.Name, windows, StringComparison.OrdinalIgnoreCase) ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), OwnFolder) : Path.Combine(best.Name, OwnFolder);
    }

    private const string OwnFolder = "TKS Assistant models";

    /// <summary>The folder for the models within one the person picked: itself when it is empty or has them already, and else one of its own in it.</summary>
    public static string ModelsFolderIn(string picked) =>
        !Directory.EnumerateFileSystemEntries(picked).Any() || Directory.Exists(Path.Combine(picked, "models")) || Directory.Exists(Path.Combine(picked, Selection.EngineFolder))
            ? picked : Path.Combine(picked, OwnFolder);

    private static void* Slot(nint made, int place) => (*(void***)made)[place];
}
