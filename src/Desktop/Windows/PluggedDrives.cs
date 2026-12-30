using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Waiting;

namespace TheKrystalShip.Desktop.Windows;

/// <summary>The drives a person plugged in. Windows calls a disk over USB fixed like the one inside, so it is asked how each is connected.</summary>
[SupportedOSPlatform("windows10.0.19041")]
internal static unsafe partial class PluggedDrives
{
    public static IReadOnlyList<Plugged> Now()
    {
        var found = new List<Plugged>();
        foreach (var drive in DriveInfo.GetDrives())
            try
            {
                // One for floppy disks would turn each time it is asked.
                if (drive.DriveType is not (DriveType.Removable or DriveType.Fixed) || drive.Name[0] is 'A' or 'B' || !(drive.DriveType == DriveType.Removable || IsOutside(drive.Name)))
                    continue;
                var letter = drive.Name.TrimEnd('\\');
                // A reader without a card has a letter too, and so has a stick that is locked or not formatted.
                if (!drive.IsReady)
                {
                    found.Add(new Plugged(letter, $"Drive ({letter})", Certain: false));
                    continue;
                }

                found.Add(new Plugged($"{letter} {drive.VolumeLabel} {drive.TotalSize}", $"{(drive.VolumeLabel is { Length: > 0 } label ? label : "Drive")} ({letter})", drive.Name));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // It was pulled out while it was read.
            }

        return found;
    }

    private static bool IsOutside(string drive)
    {
        const uint shared = 3, existing = 3, query = 0x2D1400;
        const int firewire = 4, usb = 7, card = 12, multimedia = 13;
        // With no right to read or write, which nobody has to be an administrator for.
        var held = CreateFileW($@"\\.\{drive[..2]}", 0, shared, 0, existing, 0, 0);
        if (held == -1)
            return false;
        var asked = stackalloc int[3];
        var answer = stackalloc byte[1024];
        new Span<int>(asked, 3).Clear();
        var told = DeviceIoControl(held, query, asked, 12, answer, 1024, out var length, 0) != 0 && length >= 32;
        CloseHandle(held);
        return told && *(int*)(answer + 28) is firewire or usb or card or multimedia;
    }

    [LibraryImport("kernel32", StringMarshalling = StringMarshalling.Utf16)] private static partial nint CreateFileW(string name, uint access, uint share, nint security, uint how, uint flags, nint like);
    [LibraryImport("kernel32")] private static partial int DeviceIoControl(nint device, uint what, void* with, int size, void* answer, int room, out int length, nint overlapped);
    [LibraryImport("kernel32")] private static partial int CloseHandle(nint held);
}
