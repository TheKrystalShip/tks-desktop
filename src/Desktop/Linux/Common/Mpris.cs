using Tmds.DBus.Protocol;

using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Linux.Common;

/// <summary>What plays on the computer and the asking of it, by MPRIS, which the keys of a keyboard and the panel of a desktop use too.</summary>
internal sealed class Mpris(Bus session) : IMedia
{
    private const string Prefix = "org.mpris.MediaPlayer2.", Path = "/org/mpris/MediaPlayer2", Face = "org.mpris.MediaPlayer2", Player = "org.mpris.MediaPlayer2.Player";

    // A program answers for itself what plays in it, and one that hangs is left out.
    private static readonly TimeSpan AnswersWithin = TimeSpan.FromMilliseconds(400);

    public IReadOnlyList<Playing> Now()
    {
        var asked = Task.Run(async () =>
        {
            var names = (await Bus.Or(session.NamesAsync(), []).ConfigureAwait(false)).Where(n => n.StartsWith(Prefix, StringComparison.Ordinal)).Order(StringComparer.Ordinal).ToList();
            // One that hangs does not hold the others up.
            var told = names.Select(n => Task.WhenAny(OneAsync(n), Task.Delay(AnswersWithin).ContinueWith(_ => (Playing?)null, TaskScheduler.Default)).Unwrap()).ToList();
            return Ordered([.. (await Task.WhenAll(told).ConfigureAwait(false)).OfType<Playing>()]);
        });
        return asked.Wait(2 * AnswersWithin) ? asked.Result : [];
    }

    // A browser may be told of twice, by itself and by its desktop's extension. Nobody says which one the person means: it is what plays.
    internal static IReadOnlyList<Playing> Ordered(IReadOnlyList<Playing> told)
    {
        var all = told.GroupBy(p => p.Title.Length == 0 ? p.Source : p.Title, StringComparer.Ordinal).Select(g => g.First()).ToList();
        var meant = all.FindIndex(p => p.Plays) is >= 0 and var plays ? plays : 0;
        return [.. all.Select((p, i) => p with { Meant = i == meant })];
    }

    private async Task<Playing?> OneAsync(string name)
    {
        var identity = Bus.Or(session.PropertyAsync(name, Path, Face, "Identity"), default);
        var about = await Bus.Or(session.AskAsync(name, Path, "org.freedesktop.DBus.Properties", "GetAll",
            static (m, _) => m.GetBodyReader().ReadDictionaryOfStringToVariantValue(), "s", (ref MessageWriter w) => w.WriteString(Player)), []).ConfigureAwait(false);
        return Of(name, await identity.ConfigureAwait(false) is { Type: VariantValueType.String } said ? said.GetString() : "", about);
    }

    /// <summary>What one program plays, by what it says of itself; null when it has nothing on.</summary>
    internal static Playing? Of(string name, string identity, Dictionary<string, VariantValue> about)
    {
        var state = about.GetValueOrDefault("PlaybackStatus") is { Type: VariantValueType.String } status ? status.GetString() : "";
        if (state is not ("Playing" or "Paused"))
            return null;
        var (title, artist, length) = ("", "", (TimeSpan?)null);
        if (about.GetValueOrDefault("Metadata") is { Type: VariantValueType.Dictionary } held)
        {
            var song = held.GetDictionary<string, VariantValue>();
            title = song.GetValueOrDefault("xesam:title") is { Type: VariantValueType.String } called ? called.GetString() : "";
            length = At(song.GetValueOrDefault("mpris:length")) is { } whole && whole > TimeSpan.Zero ? whole : null;
            artist = song.GetValueOrDefault("xesam:artist") is { Type: VariantValueType.Array } makers ? string.Join(", ", makers.GetArray<string>()) : "";
        }

        bool Can(string what) => about.GetValueOrDefault(what) is { Type: VariantValueType.Bool } can && can.GetBool();
        var acts = (Can("CanPlay") ? MediaActs.Play : 0) | (Can("CanPause") ? MediaActs.Pause : 0) | (Can("CanGoNext") ? MediaActs.Next : 0) | (Can("CanGoPrevious") ? MediaActs.Previous : 0);
        return new Playing(name, 0, identity.Length > 0 ? identity : name[Prefix.Length..], title, artist, state == "Playing", Meant: false, acts) { Position = At(about.GetValueOrDefault("Position")), Length = length };
    }

    // In microseconds, as a number of either sort.
    private static TimeSpan? At(VariantValue value) =>
        value.Type switch { VariantValueType.Int64 => TimeSpan.FromMicroseconds(value.GetInt64()), VariantValueType.UInt64 => TimeSpan.FromMicroseconds(value.GetUInt64()), _ => null };

    public bool Ask(Playing playing, MediaActs act)
    {
        var member = act switch { MediaActs.Play => "Play", MediaActs.Pause => "Pause", MediaActs.Next => "Next", _ => "Previous" };
        var asked = Task.Run(() => Bus.Or(TellAsync(), false));
        return asked.Wait(2 * AnswersWithin) && asked.Result;

        async Task<bool> TellAsync()
        {
            await session.TellAsync(playing.Source, Path, Player, member).ConfigureAwait(false);
            return true;
        }
    }
}
