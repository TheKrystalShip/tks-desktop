using TheKrystalShip.Desktop.Tools;

namespace TheKrystalShip.Desktop.Notices;

/// <summary>
/// The notifications of the programs the person switched on, for a day and in memory alone: they are gone with the program that holds this. What another
/// program sent is neither kept nor read.
/// </summary>
public sealed class NoticeBook : IDisposable
{
    /// <summary>How long one is kept.</summary>
    public static readonly TimeSpan Keeps = TimeSpan.FromDays(1);

    /// <summary>The most that are kept. A program that sends without end pushes out the oldest.</summary>
    public const int Most = 500;

    // A notification has few words; what is longer is told by its beginning.
    private const int LongestTitle = 120, LongestText = 400;

    private readonly INoticeSource _source;
    private readonly TimeProvider _clock;
    private readonly Lock _gate = new();
    private readonly List<Notice> _kept = [];
    private Dictionary<string, string> _on = new(StringComparer.Ordinal);

    /// <summary>The installed programs, as the system listed them last.</summary>
    public IReadOnlyList<Sender> Programs { get; private set; } = [];

    /// <summary>Has the system list them anew.</summary>
    public void Refresh() => Programs = _source.Programs();

    /// <summary>Has the system open its own settings for notifications; null where it has none.</summary>
    public Action? OpenSettings => _source.OpenSettings;

    public NoticeBook(INoticeSource source, TimeProvider clock)
    {
        (_source, _clock) = (source, clock);
        source.Came += Came;
    }

    /// <summary>Raised after anything changed, on whatever thread changed it.</summary>
    public event Action? Changed;

    /// <summary>What there is now.</summary>
    public NoticesTold Now()
    {
        var shown = _source.Shown;
        lock (_gate)
        {
            Forget();
            return new NoticesTold(shown, [.. _on.Values.Order(StringComparer.OrdinalIgnoreCase)], [.. Programs.Where(p => !_on.ContainsKey(p.Id)).Select(p => p.Name)], [.. _kept]);
        }
    }

    /// <summary>These programs may be seen from now on, and no other. What was kept of one that is not among them is erased.</summary>
    public void Allow(IReadOnlyList<ChosenProgram> programs)
    {
        lock (_gate)
        {
            _on = new(programs.DistinctBy(p => p.Program).Select(p => KeyValuePair.Create(p.Program, p.Name)), StringComparer.Ordinal);
            _kept.RemoveAll(n => !_on.ContainsKey(n.Program));
        }

        _source.Hear(programs.Select(p => p.Program).ToHashSet(StringComparer.Ordinal));
        Changed?.Invoke();
    }

    /// <summary>Erases all that is kept.</summary>
    public void Erase()
    {
        lock (_gate)
            _kept.Clear();
        Changed?.Invoke();
    }

    private void Came(string program, Heard heard)
    {
        lock (_gate)
        {
            // It may have been switched off since the source read it.
            if (!_on.TryGetValue(program, out var who))
                return;
            var (title, text) = (Short(heard.Title, LongestTitle), Short(heard.Text, LongestText));
            if (title.Length + text.Length == 0)
                return;
            // A program that shows the same again has nothing new to say.
            if (_kept.FindLast(n => n.Program == program) is { } last && (last.Title, last.Text) == (title, text) && (heard.At - last.At).Duration() < TimeSpan.FromSeconds(3))
                return;
            // One the system still listed of a program just switched on is older than what is here.
            var place = _kept.FindLastIndex(n => n.At <= heard.At) + 1;
            _kept.Insert(place, new Notice(program, who, heard.At, title, text));
            Forget();
        }

        Changed?.Invoke();
    }

    private void Forget()
    {
        var since = _clock.GetUtcNow() - Keeps;
        _kept.RemoveAll(n => n.At < since);
        if (_kept.Count > Most)
            _kept.RemoveRange(0, _kept.Count - Most);
    }

    private static string Short(string text, int longest)
    {
        text = string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        return text.Length > longest ? text[..longest] + "…" : text;
    }

    public void Dispose()
    {
        _source.Came -= Came;
        _source.Dispose();
    }
}
