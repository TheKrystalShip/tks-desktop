using System.Diagnostics;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;

using TheKrystalShip.Desktop.Tools;

namespace TheKrystalShip.Desktop.Notices;

/// <summary>Where the agent reads the notifications: the app's, or a book of its own where no app runs.</summary>
public interface INotices : IDisposable
{
    /// <summary>What there is; null while nobody says.</summary>
    NoticesTold? Now();

    event Action? Changed;

    /// <summary>Has the app show the page of its settings where the programs are switched on; false where there is no app.</summary>
    Task<bool> OpenSettingsAsync(CancellationToken cancellationToken);
}

/// <summary>The agent's own, where it runs without the app.</summary>
public sealed class OwnNotices(NoticeBook book) : INotices
{
    /// <summary>With the programs the person switched on, as they stand in the file of their choices.</summary>
    public static OwnNotices Of(INoticeSource source, TimeProvider clock)
    {
        var book = new NoticeBook(source, clock);
        book.Refresh();
        try
        {
            book.Allow(OffLimitsChoices.Read(OffLimitsChoices.PathIn(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData))).Notifications);
        }
        catch (FormatException ex)
        {
            Console.Error.WriteLine(ex.Message);
        }

        return new OwnNotices(book);
    }

    public NoticesTold? Now() => book.Now();

    public event Action? Changed
    {
        add => book.Changed += value;
        remove => book.Changed -= value;
    }

    public Task<bool> OpenSettingsAsync(CancellationToken cancellationToken) => Task.FromResult(false);

    public void Dispose() => book.Dispose();
}

/// <summary>
/// The agent's end of the link to the app, which keeps the notifications: the agent starts anew with each model and would forget them. The app says all there is as
/// something changes, and nothing is asked.
/// </summary>
/// <remarks>A pipe of the person's own session, which their programs alone reach.</remarks>
public sealed class LinkedNotices : INotices
{
    private static readonly TimeSpan Again = TimeSpan.FromSeconds(1);

    private readonly CancellationTokenSource _ending = new();
    private volatile NoticesTold? _told;
    private volatile NamedPipeClientStream? _pipe;

    internal static string Name => $"TKS Assistant notifications {Process.GetCurrentProcess().SessionId}";

    public LinkedNotices(string? name = null) => _ = Task.Run(() => HearAsync(name ?? Name));

    public NoticesTold? Now() => _told;

    public event Action? Changed;

    // Whatever the agent says is this: there is nothing else to ask.
    public async Task<bool> OpenSettingsAsync(CancellationToken cancellationToken)
    {
        try
        {
            if (_pipe is not { } pipe)
                return false;
            await pipe.WriteAsync("\n"u8.ToArray(), cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException or InvalidOperationException)
        {
            return false;
        }
    }

    private async Task HearAsync(string name)
    {
        while (!_ending.IsCancellationRequested)
        {
            try
            {
                await using var pipe = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.ConnectAsync(_ending.Token).ConfigureAwait(false);
                _pipe = pipe;
                using var reader = new StreamReader(pipe);
                while (await reader.ReadLineAsync(_ending.Token).ConfigureAwait(false) is { } line)
                {
                    _told = JsonSerializer.Deserialize(line, NoticesJson.Default.NoticesTold);
                    Changed?.Invoke();
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"The link to the app's notifications broke: {ex.Message}");
            }

            // What the app no longer says is not known.
            (_told, _pipe) = (null, null);
            await Task.Delay(Again, _ending.Token).ContinueWith(_ => { }, TaskScheduler.Default).ConfigureAwait(false);
        }
    }

    public void Dispose() => _ending.Cancel();
}

/// <summary>The app's end: it tells each agent that comes what there is, and again as it changes, until it is disposed.</summary>
internal sealed class NoticeVoice : IDisposable
{
    private readonly CancellationTokenSource _ending = new();
    private readonly NoticeBook _book;
    private readonly Action _settings;

    /// <param name="settings">Called when the agent asks for the page where the programs are switched on.</param>
    public NoticeVoice(NoticeBook book, Action settings, string? name = null)
    {
        (_book, _settings) = (book, settings);
        _ = Task.Run(() => TellAsync(name ?? LinkedNotices.Name));
    }

    private async Task TellAsync(string name)
    {
        using var changed = new SemaphoreSlim(0);
        void Changes() => changed.Release();
        _book.Changed += Changes;
        try
        {
            while (!_ending.IsCancellationRequested)
            {
                try
                {
                    await using var pipe = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                    await pipe.WaitForConnectionAsync(_ending.Token).ConfigureAwait(false);
                    using var there = CancellationTokenSource.CreateLinkedTokenSource(_ending.Token);
                    _ = GoneAsync(pipe, there);
                    while (true)
                    {
                        // Several changes at once are told once.
                        while (changed.Wait(0))
                        {
                        }

                        await pipe.WriteAsync(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(_book.Now(), NoticesJson.Default.NoticesTold) + "\n"), there.Token).ConfigureAwait(false);
                        await changed.WaitAsync(there.Token).ConfigureAwait(false);
                    }
                }
                catch (OperationCanceledException) when (!_ending.IsCancellationRequested)
                {
                    // That agent has ended, and the next one is waited for.
                }
                catch (OperationCanceledException)
                {
                    return;
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    await Task.Delay(200, _ending.Token).ContinueWith(_ => { }, TaskScheduler.Default).ConfigureAwait(false);
                }
            }
        }
        finally
        {
            _book.Changed -= Changes;
        }
    }

    // What the agent says is that the settings are to be shown. When it ends, so does this.
    private async Task GoneAsync(NamedPipeServerStream pipe, CancellationTokenSource there)
    {
        try
        {
            while (await pipe.ReadAsync(new byte[1], there.Token).ConfigureAwait(false) > 0)
                _settings();
            await there.CancelAsync().ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException)
        {
            // It is over here already.
        }
    }

    public void Dispose() => _ending.Cancel();
}
