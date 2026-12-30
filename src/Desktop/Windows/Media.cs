using System.Collections.Concurrent;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Screen;

using static TheKrystalShip.Desktop.Windows.WinRt;

namespace TheKrystalShip.Desktop.Windows;

/// <summary>
/// What plays on the computer and the asking of it, through <c>Windows.Media.Control</c>, which the keys of a keyboard and the lock screen use too.
/// </summary>
[SupportedOSPlatform("windows10.0.19041")]
internal static unsafe class Media
{
    private const string Manager = "Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager";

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
            var (at, length) = Timeline(session, state == playing);
            // One that is stopped or has yet to load anything has nothing to be told of.
            if (state is not (playing or paused))
                return true;
            var (title, artist) = ("", "");
            if (Answer(session, 7) is var about and not 0) // TryGetMediaPropertiesAsync
            {
                (title, artist) = (Text(about, 6), Text(about, 9)); // get_Title, get_Artist
                Release(about);
            }

            found.Add(new Playing(source, number, NameOf(source), title, artist, state == playing, meant, can) { Position = at, Length = length });
            return true;
        });
        return found;
    }

    // How far it is, and how long. A program says the first now and then, with when it did.
    private static (TimeSpan? At, TimeSpan? Length) Timeline(nint session, bool plays)
    {
        var line = Get(session, 8); // GetTimelineProperties
        if (line == 0)
            return (null, null);
        long begins = 0, ends = 0, at = 0, said = 0;
        ((delegate* unmanaged<nint, long*, int>)Call(line, 6))(line, &begins); // get_StartTime
        ((delegate* unmanaged<nint, long*, int>)Call(line, 7))(line, &ends); // get_EndTime
        ((delegate* unmanaged<nint, long*, int>)Call(line, 10))(line, &at); // get_Position
        ((delegate* unmanaged<nint, long*, int>)Call(line, 11))(line, &said); // get_LastUpdatedTime
        Release(line);
        if (ends <= begins)
            return (null, null);
        var since = plays && said > 0 ? DateTimeOffset.UtcNow - DateTimeOffset.FromFileTime(said) : TimeSpan.Zero;
        var now = TimeSpan.FromTicks(at - begins) + (since > TimeSpan.Zero && since < TimeSpan.FromDays(1) ? since : TimeSpan.Zero);
        var length = TimeSpan.FromTicks(ends - begins);
        return (now < length ? now : length, length);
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
        var factory = Factory(Manager, new Guid("2050c4ee-11a0-57de-aed7-c97c70338245"));
        if (factory == 0)
            return 0;
        var manager = Answer(factory, 6); // RequestAsync
        Release(factory);
        return manager;
    }

    // The name the Start menu has for a program, as a person says it; a browser is known to Windows by a number alone.
    private static string NameOf(string source) => s_names.GetOrAdd(source, static s =>
        Programs.NameOf(s) is { Length: > 0 } name ? name : s.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? OfFile(Path.GetFileNameWithoutExtension(s)) : s);

    // One that Windows knows by its file alone says itself what it is called.
    private static string OfFile(string name)
    {
        var all = System.Diagnostics.Process.GetProcessesByName(name);
        try
        {
            return all.FirstOrDefault()?.MainModule?.FileName is { } file ? OpenWindows.NameOf(file) : name;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            return name;
        }
        finally
        {
            foreach (var one in all)
                one.Dispose();
        }
    }
}
