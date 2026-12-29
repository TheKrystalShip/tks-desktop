using System.Net.Sockets;

using TheKrystalShip.Desktop.Stop;

namespace TheKrystalShip.Desktop.Linux.Common;

/// <summary>The emergency stop pulled in another program of this one's: the app has the button, and the agent the hands.</summary>
/// <remarks>A socket in the folder the system keeps for the person's session, which their programs alone reach. All it can do is stop.</remarks>
internal sealed class StopSocket : IDisposable
{
    private readonly Socket _socket = new(AddressFamily.Unix, SocketType.Dgram, ProtocolType.Unspecified);

    private static string Place => Path.Combine(Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") is { Length: > 0 } own ? own : Path.GetTempPath(), "tks-assistant-stop");

    /// <summary>Listens for it, for <paramref name="stop"/>.</summary>
    public StopSocket(EmergencyStop stop, string? place = null)
    {
        File.Delete(place ?? Place);
        _socket.Bind(new UnixDomainSocketEndPoint(place ?? Place));
        _ = ListenAsync(stop);
    }

    private async Task ListenAsync(EmergencyStop stop)
    {
        var given = new byte[1];
        try
        {
            while (true)
            {
                await _socket.ReceiveAsync(given).ConfigureAwait(false);
                stop.Pull();
            }
        }
        catch (Exception ex) when (ex is SocketException or ObjectDisposedException)
        {
            // The agent ends.
        }
    }

    /// <summary>Pulls it where the agent listens.</summary>
    public static void Give() => Give(Place);

    internal static void Give(string place)
    {
        try
        {
            using var socket = new Socket(AddressFamily.Unix, SocketType.Dgram, ProtocolType.Unspecified);
            socket.SendTo([1], new UnixDomainSocketEndPoint(place));
        }
        catch (SocketException)
        {
            // Nobody listens.
        }
    }

    public void Dispose() => _socket.Dispose();
}
