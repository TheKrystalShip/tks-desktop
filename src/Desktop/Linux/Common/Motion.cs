using Tmds.DBus.Protocol;

namespace TheKrystalShip.Desktop.Linux.Common;

/// <summary>Whether the person wants things to move, as they told their desktop. It is asked once and heard of from then on; until somebody answers, things move.</summary>
internal sealed class Motion
{
    private const string Portal = "org.freedesktop.portal.Desktop", Path = "/org/freedesktop/portal/desktop", Face = "org.freedesktop.portal.Settings";

    private volatile bool _wanted = true;

    /// <param name="session">The session's bus; null where there is none.</param>
    public Motion(Bus? session)
    {
        if (session is not null)
            _ = Task.Run(() => FollowAsync(session));
    }

    public bool Wanted => _wanted;

    private async Task FollowAsync(Bus session)
    {
        try
        {
            await session.HearAsync(Portal, Path, Face, "SettingChanged", () => _ = ReadAsync(session)).ConfigureAwait(false);
            await ReadAsync(session).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is DBusExceptionBase or InvalidOperationException or IOException)
        {
            // A plain window manager has nobody who knows.
        }
    }

    private async Task ReadAsync(Bus session)
    {
        // The word all desktops share, and the ones GNOME and KDE had before it.
        var (reduced, gnome, kde) = (OneAsync("org.freedesktop.appearance", "reduced-motion"), OneAsync("org.gnome.desktop.interface", "enable-animations"), OneAsync("org.kde.kdeglobals.KDE", "AnimationDurationFactor"));
        _wanted = Moves(await reduced.ConfigureAwait(false), await gnome.ConfigureAwait(false), await kde.ConfigureAwait(false));

        Task<VariantValue> OneAsync(string space, string key) =>
            Bus.Or(session.AskAsync(Portal, Path, Face, "ReadOne", static (m, _) => m.GetBodyReader().ReadVariantValue(), "ss", (ref MessageWriter w) =>
            {
                w.WriteString(space);
                w.WriteString(key);
            }), default);
    }

    internal static bool Moves(VariantValue reduced, VariantValue gnome, VariantValue kde) =>
        !(reduced.Type == VariantValueType.UInt32 && reduced.GetUInt32() == 1)
        && !(gnome.Type == VariantValueType.Bool && !gnome.GetBool())
        && !(kde.Type == VariantValueType.String && double.TryParse(kde.GetString(), System.Globalization.CultureInfo.InvariantCulture, out var factor) && factor == 0);
}
