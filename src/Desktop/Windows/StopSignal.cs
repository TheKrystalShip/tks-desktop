using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Stop;

namespace TheKrystalShip.Desktop.Windows;

/// <summary>The emergency stop pulled in another program of this one's: the app has the button, and the agent the hands.</summary>
/// <remarks>It is an event of the person's own session, which their programs alone reach, and all it can do is stop.</remarks>
[SupportedOSPlatform("windows10.0.19041")]
public sealed class StopSignal : IDisposable
{
    private const string Name = @"Local\TKS Assistant stop";

    private readonly EventWaitHandle _given = new(false, EventResetMode.AutoReset, Name);
    private readonly RegisteredWaitHandle _waiting;

    /// <summary>Listens for it, for <paramref name="stop"/>.</summary>
    public StopSignal(EmergencyStop stop) => _waiting = ThreadPool.RegisterWaitForSingleObject(_given, (_, _) => stop.Pull(), null, Timeout.Infinite, executeOnlyOnce: false);

    /// <summary>Pulls it wherever somebody listens.</summary>
    public static void Give()
    {
        if (EventWaitHandle.TryOpenExisting(Name, out var there))
            using (there)
                there.Set();
    }

    public void Dispose()
    {
        _waiting.Unregister(null);
        _given.Dispose();
    }
}
