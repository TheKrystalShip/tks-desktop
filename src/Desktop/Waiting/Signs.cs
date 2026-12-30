namespace TheKrystalShip.Desktop.Waiting;

/// <summary>What a system tells of the things that happen on it by themselves. One that is null it does not tell, and it cannot be waited for there.</summary>
public sealed record Signs
{
    public IRuns? Runs { get; init; }

    public ICalls? Calls { get; init; }

    public IAttention? Attention { get; init; }

    public Folders? Folders { get; init; }

    /// <summary>The drives a person plugged in: sticks, disks and cards.</summary>
    public Func<IReadOnlyList<Plugged>>? Drives { get; init; }

    /// <summary>What sound can be heard from, without the speakers of the computer itself and of its screens where the system tells them apart.</summary>
    public Func<IReadOnlyList<Plugged>>? Headsets { get; init; }

    /// <summary>The battery; null from it on a computer without one.</summary>
    public Func<Power?>? Power { get; init; }

    public Func<Reach>? Internet { get; init; }

    public IPrinting? Printing { get; init; }
}

/// <summary>Something that was plugged in or connected.</summary>
/// <param name="Id">What tells it from the others for as long as it is there.</param>
/// <param name="Name">What people call it.</param>
/// <param name="Place">The folder of a drive; null while the system has not opened it.</param>
/// <param name="Certain">It is surely what it is taken for: a headset and not a speaker, a drive and not an empty reader of cards.</param>
public sealed record Plugged(string Id, string Name, string? Place = null, bool Certain = true);

/// <summary>How the computer is fed.</summary>
/// <param name="Percent">How full the battery is.</param>
/// <param name="Outlet">The charger is plugged in.</param>
/// <param name="Full">The system calls it full, which may be short of the whole.</param>
public sealed record Power(int Percent, bool Outlet, bool Charging, bool Full);

/// <summary>How far the network goes.</summary>
public enum Reach { None, Local, Internet }

/// <summary>A document of the person's that is printed or waits for it.</summary>
/// <param name="Trouble">Why it does not go on, as a sentence for the person; null while it does.</param>
public sealed record Printout(string Id, string Document, string Printer, string? Trouble = null);

public interface IPrinting
{
    /// <summary>What is not printed yet.</summary>
    IReadOnlyList<Printout> Now();

    /// <summary>Whether one that is not there any more was cancelled or failed, where the system remembers it.</summary>
    bool Failed(string id);
}

/// <summary>A program that runs.</summary>
/// <param name="Id">Its process.</param>
/// <param name="Parent">The process that started it.</param>
/// <param name="Began">When it did, in milliseconds since 1970: with <paramref name="Id"/> it names this one for good.</param>
/// <param name="Name">Its file's name, without <c>.exe</c>.</param>
/// <param name="Command">What it was started with, whole; empty where nobody may ask.</param>
/// <param name="InTerminal">It is a command that somebody gave in a terminal and that has it still.</param>
public sealed record Run(int Id, int Parent, long Began, string Name, string Command, bool InTerminal = false)
{
    /// <summary>This program and the app, with all they started: nobody waits for the assistant's own.</summary>
    internal static HashSet<int> OfThis(IReadOnlyDictionary<int, Run> runs)
    {
        var (root, name) = (Environment.ProcessId, runs.GetValueOrDefault(Environment.ProcessId)?.Name);
        for (var (at, steps) = (root, 0); steps < 20 && runs.TryGetValue(at, out var one); at = one.Parent, steps++)
            if (one.Name == name)
                root = at;
        var mine = new HashSet<int> { root };
        for (var grew = true; grew;)
        {
            grew = false;
            foreach (var run in runs.Values)
                grew |= mine.Contains(run.Parent) && mine.Add(run.Id);
        }

        return mine;
    }
}

/// <summary>The programs that run, and the end of one.</summary>
public interface IRuns
{
    /// <summary>Those that run now.</summary>
    IReadOnlyList<Run> All();

    /// <summary>What people call the program of one.</summary>
    string Called(Run run);

    /// <summary>Follows one to its end; null when it has ended already, or the system lets nobody wait for it.</summary>
    /// <param name="ended">Called once it has, on a thread of its own.</param>
    IEnd? Follow(Run run, Action ended);
}

/// <summary>The end of a program that is followed.</summary>
public interface IEnd : IDisposable
{
    bool Over { get; }

    /// <summary>What it ended with: 0 when it was content. Null while it runs, and where the system does not say.</summary>
    int? Code { get; }
}

/// <summary>A program that listens to a microphone.</summary>
/// <param name="Program">What people call it.</param>
public sealed record Caller(int Process, string Program);

/// <summary>Who listens to a microphone, which is how a call is known.</summary>
public interface ICalls
{
    IReadOnlyList<Caller> Now();
}

/// <summary>The windows that ask for the person's attention, as a taskbar shows them.</summary>
public interface IAttention : IDisposable
{
    /// <summary>Those that do now and have not been looked at since, with when they began. From the first time this is asked it is listened for.</summary>
    IReadOnlyDictionary<nint, DateTimeOffset> Now();

    /// <summary>Raised where the system tells of a new one.</summary>
    event Action? Stirred;
}
