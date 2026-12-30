using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Waiting;

using static TheKrystalShip.Desktop.Windows.WinRt;

namespace TheKrystalShip.Desktop.Windows;

/// <summary>
/// Who listens to a microphone, by the sound sessions of Windows. The record its settings show of the same (<c>ConsentStore</c>) says of some programs that they
/// listen when they do not, once one of them ended badly.
/// </summary>
[SupportedOSPlatform("windows10.0.19041")]
internal sealed unsafe class Microphones(RunningPrograms runs) : ICalls
{
    public IReadOnlyList<Caller> Now()
    {
        var found = new HashSet<int>();
        SoundDevices.Each(SoundDevices.Records, device => Of(device, found));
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
}
