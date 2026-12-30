namespace TheKrystalShip.Desktop.Waiting;

/// <summary>What a system tells of the things that happen on it by themselves. One that is null it does not tell, and it cannot be waited for there.</summary>
public sealed record Signs
{
    public IRuns? Runs { get; init; }

    public ICalls? Calls { get; init; }

    public IAttention? Attention { get; init; }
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
