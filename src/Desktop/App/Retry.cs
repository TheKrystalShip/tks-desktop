namespace TheKrystalShip.Desktop.App;

/// <summary>How long a program that ended waits before it is started again: longer each time it ends within a minute of its start.</summary>
public sealed class Retry
{
    private static readonly TimeSpan Quick = TimeSpan.FromMinutes(1);

    private int _failures;

    public TimeSpan After(TimeSpan ran)
    {
        _failures = ran < Quick ? _failures + 1 : 0;
        return TimeSpan.FromSeconds(Math.Min(60, 3 * Math.Pow(2, Math.Max(0, _failures - 1))));
    }
}
