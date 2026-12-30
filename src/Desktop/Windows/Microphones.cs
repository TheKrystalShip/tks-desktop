using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Waiting;

using static TheKrystalShip.Desktop.Windows.WinRt;

namespace TheKrystalShip.Desktop.Windows;

/// <summary>
/// Who listens to a microphone, by the sound sessions of Windows. The record its settings show of the same (<c>ConsentStore</c>) says of some programs that they
/// listen when they do not, once one of them ended badly.
/// </summary>
[SupportedOSPlatform("windows10.0.19041")]
internal sealed unsafe partial class Microphones(RunningPrograms runs) : ICalls
{
    public IReadOnlyList<Caller> Now()
    {
        const int active = 1;
        CoIncrementMTAUsage(out _);
        var found = new HashSet<int>();
        nint enumerator = 0, devices = 0;
        var (kind, face) = (new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"), new Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"));
        if (CoCreateInstance(&kind, 0, 1, &face, &enumerator) != 0)
            return [];
        if (((delegate* unmanaged<nint, int, int, nint*, int>)Call(enumerator, 3))(enumerator, 1, active, &devices) == 0) // EnumAudioEndpoints, of those that record
        {
            uint count = 0;
            ((delegate* unmanaged<nint, uint*, int>)Call(devices, 3))(devices, &count); // GetCount
            for (var i = 0u; i < count; i++)
            {
                nint device = 0;
                if (((delegate* unmanaged<nint, uint, nint*, int>)Call(devices, 4))(devices, i, &device) != 0) // Item
                    continue;
                Of(device, found);
                Release(device);
            }

            Release(devices);
        }

        Release(enumerator);
        if (found.Count == 0)
            return [];
        // Without this program's own and the app's, which listen all day.
        var others = runs.All().ToDictionary(r => r.Id);
        return [.. found.Where(others.ContainsKey).Select(p => new Caller(p, runs.Called(others[p])))];
    }

    private static void Of(nint device, HashSet<int> found)
    {
        const int all = 23, active = 1;
        nint manager = 0, sessions = 0;
        var (face, control) = (new Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), new Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"));
        if (((delegate* unmanaged<nint, Guid*, int, nint, nint*, int>)Call(device, 3))(device, &face, all, 0, &manager) != 0) // Activate
            return;
        if (((delegate* unmanaged<nint, nint*, int>)Call(manager, 5))(manager, &sessions) == 0) // GetSessionEnumerator
        {
            var count = 0;
            ((delegate* unmanaged<nint, int*, int>)Call(sessions, 3))(sessions, &count); // GetCount
            for (var i = 0; i < count; i++)
            {
                nint session = 0, its = 0;
                if (((delegate* unmanaged<nint, int, nint*, int>)Call(sessions, 4))(sessions, i, &session) != 0) // GetSession
                    continue;
                if (((delegate* unmanaged<nint, Guid*, nint*, int>)Call(session, 0))(session, &control, &its) == 0)
                {
                    int state = 0, process = 0;
                    ((delegate* unmanaged<nint, int*, int>)Call(its, 3))(its, &state); // GetState
                    ((delegate* unmanaged<nint, int*, int>)Call(its, 14))(its, &process); // GetProcessId
                    if (state == active && process > 0)
                        found.Add(process);
                    Release(its);
                }

                Release(session);
            }

            Release(sessions);
        }

        Release(manager);
    }

    [LibraryImport("ole32")] private static partial int CoCreateInstance(Guid* kind, nint outer, int where, Guid* face, nint* made);
}
