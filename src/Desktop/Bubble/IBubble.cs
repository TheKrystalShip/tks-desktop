using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Bubble;

/// <summary>The speaking bubble on the desktop: there while the agent works, gone when it does nothing.</summary>
public interface IBubble
{
    /// <summary>The agent works on <paramref name="monitor"/>: the bubble drops in, or stays when it is there.</summary>
    void Show(MonitorInfo monitor);

    /// <summary>The agent is done, or was stopped: the bubble rises out.</summary>
    void Hide();
}
