using System.Text.Json;
using System.Text.Json.Serialization;

namespace TheKrystalShip.Desktop.Notices;

/// <summary>A notification of a program, as the system showed it to the person.</summary>
/// <param name="Program">The program, by the system's id of it (<see cref="Sender.Id"/>).</param>
/// <param name="Who">What the program is called.</param>
/// <param name="Title">Its first line: for a message mostly who wrote it.</param>
/// <param name="Text">The rest.</param>
public sealed record Notice(string Program, string Who, DateTimeOffset At, string Title, string Text);

/// <summary>An installed program, as the system lists it.</summary>
/// <param name="Id">What the system knows it by.</param>
/// <param name="Name">What the system calls it.</param>
/// <param name="Sends">It may send notifications: false where the system keeps a list of those that do and it is not on it.</param>
public sealed record Sender(string Id, string Name, bool Sends);

/// <summary>A notification as the system tells it.</summary>
/// <param name="At">When it was shown.</param>
public sealed record Heard(DateTimeOffset At, string Title, string Text);

/// <summary>The notifications of a system, and the programs that may send some.</summary>
public interface INoticeSource : IDisposable
{
    /// <summary>The installed programs, as the system lists them now. None is ever written into this program.</summary>
    IReadOnlyList<Sender> Programs();

    /// <summary>Whether the system shows notifications at all, and lets this program read them.</summary>
    bool Shown { get; }

    /// <summary>Has the system open the page of its settings that is about them; null where it has none.</summary>
    Action? OpenSettings { get; }

    /// <summary>Opens a program of the list, or brings it to the front where it runs.</summary>
    void Open(string id);

    /// <summary>
    /// Begins to hear, or hears for other programs from now on. With none, nothing is listened to. What the system still lists of a program that
    /// comes in is told too.
    /// </summary>
    /// <param name="of">The ids of the programs whose notifications may be read. What another one sent is never looked into.</param>
    void Hear(IReadOnlySet<string> of);

    /// <summary>Raised with each one and the id of its program, on a thread of the source's.</summary>
    event Action<string, Heard>? Came;
}

/// <summary>What the app tells the agent, whole each time: the agent is another program and starts anew with each model.</summary>
/// <param name="Shown">Whether the system shows notifications.</param>
/// <param name="On">What the programs are called that may be seen.</param>
/// <param name="Off">What the others are called that are installed.</param>
/// <param name="Kept">What is kept, the oldest first.</param>
public sealed record NoticesTold(bool Shown, IReadOnlyList<string> On, IReadOnlyList<string> Off, IReadOnlyList<Notice> Kept);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(NoticesTold))]
internal sealed partial class NoticesJson : JsonSerializerContext;
