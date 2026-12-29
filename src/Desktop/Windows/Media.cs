using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Windows;

/// <summary>
/// What plays on the computer and the asking of it, through <c>Windows.Media.Control</c>, which the keys of a keyboard and the lock screen use too. It is
/// called as Windows' own description of it (<c>Windows.Media.winmd</c>) lays its interfaces out: the first method of each is at place 6.
/// </summary>
[SupportedOSPlatform("windows10.0.19041")]
internal static unsafe partial class Media
{
    private const string Manager = "Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager";

    // A program answers for itself what plays in it, and one that hangs is left out.
    private static readonly TimeSpan AnswersWithin = TimeSpan.FromMilliseconds(400);

    private static readonly ConcurrentDictionary<string, string> s_names = new(StringComparer.Ordinal);
    private static readonly Lock s_gate = new();
    private static bool s_ready;

    /// <summary>What plays or is paused; empty when nothing is, or Windows does not say.</summary>
    public static IReadOnlyList<Playing> Now()
    {
        var found = new List<Playing>();
        Each((session, source, number, meant) =>
        {
            const int playing = 4, paused = 5;
            nint info, controls;
            if (((delegate* unmanaged<nint, nint*, int>)Call(session, 9))(session, &info) != 0 || info == 0) // GetPlaybackInfo
                return true;
            var state = 0;
            ((delegate* unmanaged<nint, int*, int>)Call(info, 7))(info, &state); // get_PlaybackStatus
            var can = MediaActs.None;
            if (((delegate* unmanaged<nint, nint*, int>)Call(info, 6))(info, &controls) == 0 && controls != 0) // get_Controls
            {
                foreach (var (place, act) in ((int, MediaActs)[])[(6, MediaActs.Play), (7, MediaActs.Pause), (12, MediaActs.Next), (13, MediaActs.Previous)])
                {
                    byte enabled = 0;
                    if (((delegate* unmanaged<nint, byte*, int>)Call(controls, place))(controls, &enabled) == 0 && enabled != 0)
                        can |= act;
                }

                Release(controls);
            }

            Release(info);
            // One that is stopped or has yet to load anything has nothing to be told of.
            if (state is not (playing or paused))
                return true;
            var (title, artist) = ("", "");
            if (Answer(session, 7) is var about and not 0) // TryGetMediaPropertiesAsync
            {
                (title, artist) = (Text(about, 6), Text(about, 9)); // get_Title, get_Artist
                Release(about);
            }

            found.Add(new Playing(source, number, NameOf(source), title, artist, state == playing, meant, can));
            return true;
        });
        return found;
    }

    /// <summary>Asks a program to do something with what plays in it; false when it is gone or says no. That it was done shows in <see cref="Now"/>.</summary>
    public static bool Ask(Playing playing, MediaActs act)
    {
        var place = act switch { MediaActs.Play => 10, MediaActs.Pause => 11, MediaActs.Next => 16, _ => 17 }; // TryPlayAsync, TryPauseAsync, TrySkipNextAsync, TrySkipPreviousAsync
        var taken = false;
        Each((session, source, number, _) =>
        {
            if (source != playing.Source || number != playing.Number)
                return true;
            taken = Answer(session, place, yesOrNo: true) != 0;
            return false;
        });
        return taken;
    }

    // Goes through what the programs have told Windows of, until it is told that it is enough.
    private static void Each(Func<nint, string, int, bool, bool> with)
    {
        lock (s_gate)
        {
            // Asked for anew each time: one that is kept says after a while that nothing plays, whatever does.
            var manager = Create();
            if (manager == 0)
                return;
            nint current = 0, all;
            ((delegate* unmanaged<nint, nint*, int>)Call(manager, 6))(manager, &current); // GetCurrentSession
            var meant = current == 0 ? "" : Text(current, 6); // get_SourceAppUserModelId
            Release(current);
            var given = ((delegate* unmanaged<nint, nint*, int>)Call(manager, 7))(manager, &all); // GetSessions
            Release(manager);
            if (given != 0 || all == 0)
                return;
            uint count;
            ((delegate* unmanaged<nint, uint*, int>)Call(all, 7))(all, &count); // get_Size
            var counted = new Dictionary<string, int>(StringComparer.Ordinal);
            for (var (i, goesOn) = (0u, true); i < count && goesOn; i++)
            {
                nint session;
                if (((delegate* unmanaged<nint, uint, nint*, int>)Call(all, 6))(all, i, &session) != 0 || session == 0) // GetAt
                    continue;
                var source = Text(session, 6);
                var number = counted.GetValueOrDefault(source);
                counted[source] = number + 1;
                goesOn = with(session, source, number, number == 0 && source == meant);
                Release(session);
            }

            Release(all);
        }
    }

    private static nint Create()
    {
        // Every thread that asks for nothing else may call it then.
        if (!s_ready)
            s_ready = CoIncrementMTAUsage(out _) >= 0;
        var statics = new Guid("2050c4ee-11a0-57de-aed7-c97c70338245");
        nint name, factory;
        fixed (char* text = Manager)
            if (WindowsCreateString(text, (uint)Manager.Length, &name) != 0)
                return 0;
        var made = RoGetActivationFactory(name, &statics, &factory);
        WindowsDeleteString(name);
        if (made != 0 || factory == 0)
            return 0;
        var manager = Answer(factory, 6); // RequestAsync
        Release(factory);
        return manager;
    }

    // Calls what answers later, and waits for it. What answers yes or no gives 1 or 0, and everything else a thing to be released.
    private static nint Answer(nint it, int place, bool yesOrNo = false)
    {
        const int started = 0, completed = 1;
        var asked = new Guid("00000036-0000-0000-c000-000000000046"); // IAsyncInfo
        nint operation, info, answer = 0;
        if (((delegate* unmanaged<nint, nint*, int>)Call(it, place))(it, &operation) != 0 || operation == 0)
            return 0;
        if (((delegate* unmanaged<nint, Guid*, nint*, int>)Call(operation, 0))(operation, &asked, &info) == 0)
        {
            var state = started;
            var watch = System.Diagnostics.Stopwatch.StartNew();
            while (((delegate* unmanaged<nint, int*, int>)Call(info, 7))(info, &state) == 0 && state == started && watch.Elapsed < AnswersWithin) // get_Status
                Thread.Sleep(1);
            if (state == completed)
            {
                if (yesOrNo)
                {
                    byte yes = 0;
                    answer = ((delegate* unmanaged<nint, byte*, int>)Call(operation, 8))(operation, &yes) == 0 && yes != 0 ? 1 : 0; // GetResults
                }
                else if (((delegate* unmanaged<nint, nint*, int>)Call(operation, 8))(operation, &answer) != 0)
                {
                    answer = 0;
                }
            }
            else if (state == started)
            {
                ((delegate* unmanaged<nint, int>)Call(info, 9))(info); // Cancel
            }

            Release(info);
        }

        Release(operation);
        return answer;
    }

    // The name the Start menu has for a program, as a person says it; a browser is known to Windows by a number alone.
    private static string NameOf(string source) => s_names.GetOrAdd(source, static s =>
        Programs.NameOf(s) is { Length: > 0 } name ? name : s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? Path.GetFileNameWithoutExtension(s) : s);

    private static nint Call(nint it, int place) => (*(nint**)it)[place];

    private static string Text(nint it, int place)
    {
        nint text = 0;
        if (((delegate* unmanaged<nint, nint*, int>)Call(it, place))(it, &text) != 0 || text == 0)
            return "";
        uint length;
        var read = new string(WindowsGetStringRawBuffer(text, &length), 0, (int)length);
        WindowsDeleteString(text);
        return read;
    }

    private static void Release(nint it)
    {
        if (it != 0)
            ((delegate* unmanaged<nint, uint>)Call(it, 2))(it);
    }

    [LibraryImport("ole32")] private static partial int CoIncrementMTAUsage(out nint cookie);
    [LibraryImport("combase")] private static partial int RoGetActivationFactory(nint name, Guid* face, nint* it);
    [LibraryImport("combase")] private static partial int WindowsCreateString(char* text, uint length, nint* made);
    [LibraryImport("combase")] private static partial int WindowsDeleteString(nint text);
    [LibraryImport("combase")] private static partial char* WindowsGetStringRawBuffer(nint text, uint* length);
}
