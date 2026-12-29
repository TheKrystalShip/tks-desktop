using Tmds.DBus.Protocol;

namespace TheKrystalShip.Desktop.Linux.Common;

/// <summary>Writes the arguments of a call.</summary>
internal delegate void Arguments(ref MessageWriter to);

/// <summary>A D-Bus connection, asked in one line. Many questions may be under way at once, and that is how a program is asked a thousand things in the time of a few.</summary>
internal sealed class Bus : IDisposable
{
    private readonly DBusConnection _connection;
    private readonly Lazy<Task> _connected;

    public Bus(string address)
    {
        _connection = new DBusConnection(address);
        _connected = new(() => _connection.ConnectAsync().AsTask());
    }

    /// <summary>The bus of the person's session; null where there is none.</summary>
    public static Bus? Session() => DBusAddress.Session is { Length: > 0 } address ? new Bus(address) : null;

    /// <exception cref="DBusExceptionBase">The other side is not there, or says no.</exception>
    public async Task<T> AskAsync<T>(string of, string path, string face, string member, MessageValueReader<T> read, string? signature = null, Arguments? with = null)
    {
        await _connected.Value.ConfigureAwait(false);
        return await _connection.CallMethodAsync(Call(of, path, face, member, signature, with), read).ConfigureAwait(false);
    }

    public async Task TellAsync(string to, string path, string face, string member, string? signature = null, Arguments? with = null)
    {
        await _connected.Value.ConfigureAwait(false);
        await _connection.CallMethodAsync(Call(to, path, face, member, signature, with)).ConfigureAwait(false);
    }

    private MessageBuffer Call(string to, string path, string face, string member, string? signature, Arguments? with)
    {
        var writer = _connection.GetMessageWriter();
        try
        {
            writer.WriteMethodCallHeader(to, path, face, member, signature);
            with?.Invoke(ref writer);
            return writer.CreateMessage();
        }
        finally
        {
            writer.Dispose();
        }
    }

    public Task<VariantValue> PropertyAsync(string of, string path, string face, string name) =>
        AskAsync(of, path, "org.freedesktop.DBus.Properties", "Get", static (m, _) => m.GetBodyReader().ReadVariantValue(), "ss", (ref MessageWriter w) =>
        {
            w.WriteString(face);
            w.WriteString(name);
        });

    public Task<string[]> NamesAsync() => AskAsync("org.freedesktop.DBus", "/org/freedesktop/DBus", "org.freedesktop.DBus", "ListNames", static (m, _) => m.GetBodyReader().ReadArrayOfString());

    /// <summary>The process that has a name on this bus.</summary>
    public Task<uint> ProcessAsync(string name) =>
        AskAsync("org.freedesktop.DBus", "/org/freedesktop/DBus", "org.freedesktop.DBus", "GetConnectionUnixProcessID", static (m, _) => m.GetBodyReader().ReadUInt32(), "s", (ref MessageWriter w) => w.WriteString(name));

    /// <summary>Is called with each signal of a kind, for as long as the connection stands.</summary>
    public async Task HearAsync(string of, string path, string face, string signal, Action heard)
    {
        await _connected.Value.ConfigureAwait(false);
        await _connection.WatchSignalAsync(of, path, face, signal, (Notification _) => heard(), ObserverFlags.None).ConfigureAwait(false);
    }

    /// <summary>What a question comes to, and something else when nobody answers it.</summary>
    public static async Task<T> Or<T>(Task<T> asked, T otherwise)
    {
        try
        {
            return await asked.ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is DBusExceptionBase or InvalidOperationException or IOException or ObjectDisposedException)
        {
            return otherwise;
        }
    }

    public void Dispose() => _connection.Dispose();
}
