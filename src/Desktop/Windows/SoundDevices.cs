using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Waiting;

using static TheKrystalShip.Desktop.Windows.WinRt;

namespace TheKrystalShip.Desktop.Windows;

/// <summary>What Windows plays to and records from.</summary>
[SupportedOSPlatform("windows10.0.19041")]
internal static unsafe partial class SoundDevices
{
    public const int Plays = 0, Records = 1;

    /// <summary>What is plugged in to hear with. A screen's own sound is left out: it comes and goes with the screen.</summary>
    public static IReadOnlyList<Plugged> Headsets()
    {
        const int headphones = 3, headset = 5, digital = 8, screen = 9;
        var found = new List<Plugged>();
        Each(Plays, device =>
        {
            nint id = 0, properties = 0;
            if (((delegate* unmanaged<nint, nint*, int>)Call(device, 5))(device, &id) != 0) // GetId
                return;
            var name = Marshal.PtrToStringUni(id) ?? "";
            Marshal.FreeCoTaskMem(id);
            if (((delegate* unmanaged<nint, int, nint*, int>)Call(device, 4))(device, 0, &properties) != 0) // OpenPropertyStore, to read
                return;
            // The same socket may be a speaker's now and a headphone's then.
            var form = (int)Read(properties, new Guid("1da5d803-d492-4edd-8c23-e0c0ffee7f0e"), 0, value => *(uint*)(value + 8), 0u);
            var called = Read(properties, new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), 14, value => Marshal.PtrToStringUni(*(nint*)(value + 8)), null) ?? "Headset";
            Release(properties);
            if (form is not (digital or screen))
                found.Add(new Plugged($"{name}#{form}", called, Certain: form is headphones or headset));
        });
        return found;
    }

    /// <summary>Goes through those that are plugged in and switched on, each released after.</summary>
    public static void Each(int flow, Action<nint> with)
    {
        const int active = 1;
        CoIncrementMTAUsage(out _);
        nint enumerator = 0, devices = 0;
        var (kind, face) = (new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"), new Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"));
        if (CoCreateInstance(&kind, 0, 1, &face, &enumerator) != 0)
            return;
        if (((delegate* unmanaged<nint, int, int, nint*, int>)Call(enumerator, 3))(enumerator, flow, active, &devices) == 0) // EnumAudioEndpoints
        {
            uint count = 0;
            ((delegate* unmanaged<nint, uint*, int>)Call(devices, 3))(devices, &count); // GetCount
            for (var i = 0u; i < count; i++)
            {
                nint device = 0;
                if (((delegate* unmanaged<nint, uint, nint*, int>)Call(devices, 4))(devices, i, &device) != 0) // Item
                    continue;
                with(device);
                Release(device);
            }

            Release(devices);
        }

        Release(enumerator);
    }

    private delegate T Reading<out T>(byte* value);

    private static T Read<T>(nint properties, Guid group, int number, Reading<T> read, T otherwise)
    {
        var key = new PropertyKey { Group = group, Number = number };
        var value = stackalloc byte[24];
        new Span<byte>(value, 24).Clear();
        if (((delegate* unmanaged<nint, PropertyKey*, byte*, int>)Call(properties, 5))(properties, &key, value) != 0 || *(ushort*)value == 0) // GetValue
            return otherwise;
        var got = read(value);
        PropVariantClear(value);
        return got;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PropertyKey { public Guid Group; public int Number; }

    [LibraryImport("ole32")] private static partial int CoCreateInstance(Guid* kind, nint outer, int where, Guid* face, nint* made);
    [LibraryImport("ole32")] private static partial int PropVariantClear(byte* value);
}
