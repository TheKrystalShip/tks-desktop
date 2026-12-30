using System.Net;
using System.Text.RegularExpressions;

using Tmds.DBus.Protocol;

using TheKrystalShip.Desktop.Notices;

namespace TheKrystalShip.Desktop.Linux.Common;

/// <summary>
/// The notifications of a Linux session, heard as the programs send them to whoever shows them (<c>org.freedesktop.Notifications</c>). It is the same on every
/// desktop, and nothing is listened to while no program is switched on.
/// </summary>
/// <param name="session">Asked which process sent one.</param>
internal sealed partial class NoticeBus(Bus session) : INoticeSource
{
    private const string Face = "org.freedesktop.Notifications";
    private static readonly TimeSpan Again = TimeSpan.FromSeconds(5);

    private readonly CancellationTokenSource _ending = new();
    private readonly Lock _gate = new();
    private volatile IReadOnlySet<string> _of = new HashSet<string>();
    private IReadOnlyList<AppEntry> _entries = [];
    private DBusConnection? _ear;
    private bool _listens;

    public event Action<string, Heard>? Came;

    public bool Shown => true;

    public Action? OpenSettings => null;

    public IReadOnlyList<Sender> Programs()
    {
        var entries = DesktopEntries.All(Environment.GetEnvironmentVariable).Where(e => !e.Terminal).ToList();
        _entries = entries;
        // An entry may say that its program sends some, and hardly any does: here none is known not to.
        return [.. entries.Select(e => new Sender(e.Id, e.Name, Sends: true))];
    }

    public void Open(string id)
    {
        if (_entries.FirstOrDefault(e => e.Id == id) is { } entry)
            DesktopEntries.Start(entry.Command);
    }

    public void Hear(IReadOnlySet<string> of)
    {
        lock (_gate)
        {
            _of = of;
            if (of.Count == 0)
            {
                _ear?.Dispose();
                (_ear, _listens) = (null, false);
            }
            else if (!_listens)
            {
                _listens = true;
                _ = ListenAsync();
            }
        }
    }

    private async Task ListenAsync()
    {
        while (true)
        {
            var over = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            // One that listens to others can say nothing itself, so it is a connection of its own.
            var ear = new DBusConnection(DBusAddress.Session!);
            lock (_gate)
            {
                if (!_listens || _ending.IsCancellationRequested)
                {
                    ear.Dispose();
                    return;
                }

                _ear = ear;
            }

            try
            {
                await ear.ConnectAsync().ConfigureAwait(false);
                await ear.BecomeMonitorAsync((ended, message) =>
                {
                    if (ended is not null)
                    {
                        over.TrySetResult();
                        return;
                    }

                    using (message)
                        Take(message.Message);
                }, [new MatchRule { Type = MessageType.MethodCall, Interface = Face, Member = "Notify" }]).ConfigureAwait(false);
                await over.Task.WaitAsync(_ending.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex) when (ex is DBusExceptionBase or InvalidOperationException or IOException or ObjectDisposedException)
            {
                Console.Error.WriteLine($"The notifications cannot be heard: {ex.Message}");
            }

            lock (_gate)
            {
                if (_ear != ear)
                    return;
                ear.Dispose();
            }

            await Task.Delay(Again, _ending.Token).ContinueWith(_ => { }, TaskScheduler.Default).ConfigureAwait(false);
        }
    }

    // Is called on the connection's own thread, one message after another, so what takes time is done elsewhere.
    private void Take(Message message)
    {
        // The bus tells first of the name it gave and took away.
        if (message.MessageType != MessageType.MethodCall || message.MemberAsString != "Notify")
            return;
        string app, title, text;
        Dictionary<string, VariantValue> hints;
        try
        {
            var reader = message.GetBodyReader();
            app = reader.ReadString();
            reader.ReadUInt32();
            reader.ReadString();
            (title, text) = (reader.ReadString(), reader.ReadString());
            reader.ReadArrayOfString();
            hints = reader.ReadDictionaryOfStringToVariantValue();
        }
        catch (Exception ex) when (ex is DBusExceptionBase or InvalidOperationException or IndexOutOfRangeException)
        {
            return;
        }

        var (sender, at) = (message.SenderAsString, DateTimeOffset.Now);
        var entry = hints.GetValueOrDefault("desktop-entry") is { Type: VariantValueType.String } named ? named.GetString() : "";
        _ = Task.Run(async () =>
        {
            var whose = Whose(_entries, app, entry) ?? await OfProcessAsync(sender).ConfigureAwait(false);
            if (whose is not null && _of.Contains(whose))
                Came?.Invoke(whose, new Heard(at, title, Bare(text)));
        });
    }

    /// <summary>The program that sent one: by the entry it names, else by what it calls itself.</summary>
    internal static string? Whose(IReadOnlyList<AppEntry> entries, string app, string entry)
    {
        static string Bare(string id) => id.EndsWith(".desktop", StringComparison.OrdinalIgnoreCase) ? id[..^8] : id;
        return (entries.FirstOrDefault(e => entry.Length > 0 && Bare(e.Id).Equals(Bare(entry), StringComparison.OrdinalIgnoreCase))
            ?? entries.FirstOrDefault(e => app.Length > 0 && (e.Name.Equals(app, StringComparison.OrdinalIgnoreCase) || Bare(e.Id).Equals(app, StringComparison.OrdinalIgnoreCase))))?.Id;
    }

    // One that says neither is known by the file its process runs.
    private async Task<string?> OfProcessAsync(string? sender)
    {
        if (string.IsNullOrEmpty(sender) || await Bus.Or(session.ProcessAsync(sender), 0u).ConfigureAwait(false) is var process && process == 0)
            return null;
        try
        {
            var file = Path.GetFileName(File.ResolveLinkTarget($"/proc/{process}/exe", returnFinalTarget: false)?.FullName ?? "");
            return file.Length == 0 ? null : _entries.FirstOrDefault(e => Path.GetFileName(e.Command[0]).Equals(file, StringComparison.OrdinalIgnoreCase))?.Id;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>The text without the few marks it may carry for bold, links and pictures, and without the site that Chromium puts before what a page says.</summary>
    internal static string Bare(string text) => WebUtility.HtmlDecode(Marks().Replace(Site().Replace(text, ""), " "));

    public void Dispose()
    {
        _ending.Cancel();
        lock (_gate)
            _ear?.Dispose();
    }

    [GeneratedRegex(@"\A<a href=[^>]*>[^<]*</a>\s*\n\s*\n")]
    private static partial Regex Site();

    [GeneratedRegex("</?[a-zA-Z][^>]*>")]
    private static partial Regex Marks();
}
