namespace TheKrystalShip.Desktop.App;

/// <summary>A newer version of the app: asked for by itself, got and installed when the person says so.</summary>
internal sealed partial class DesktopApp
{
    private static readonly TimeSpan CheckEvery = TimeSpan.FromHours(1), CheckAgain = TimeSpan.FromMinutes(5);

    private static readonly string UpdateFolder = Path.Combine(Kept, "update");

    /// <summary>The version that runs.</summary>
    public static Version Version { get; } = new(typeof(DesktopApp).Assembly.GetName().Version!.ToString(3));

    // None on a system where something else keeps the app up to date.
    private readonly Updates? _updates;

    private readonly Action<string>? _install;

    // Without an app it only says what an earlier run left.
    private static Updates UpdatesIn(DesktopApp? app) => new(Remote, UpdateFolder, Version,
        release => app is null ? ([], new Selection(UpdateFolder, "", "", Selection.None)) : (app._selection.Wants(release.Parts), app._selection.Next(release.Version)),
        TimeProvider.System, () => app?.UpdateChanged());

    private static bool IsWhole => File.Exists(Path.Combine(AppContext.BaseDirectory, Updates.Whole));

    private int _tellingUpdate;

    // Told of each piece that comes, as the downloads are (DownloadsChanged).
    private void UpdateChanged()
    {
        if (Interlocked.Exchange(ref _tellingUpdate, 1) == 1)
            return;
        _ = Task.Delay(250).ContinueWith(_ =>
        {
            Volatile.Write(ref _tellingUpdate, 0);
            _window.Do(TellSettings);
        }, TaskScheduler.Default);
    }

    private bool ChecksUpdates => _remembered.ChecksUpdates ?? true;

    // It is asked before anything of the assistant is started, and needs none of it.
    private async Task FollowUpdatesAsync(CancellationToken cancellationToken)
    {
        while (_updates is { } updates)
        {
            // An hour after an answer. Right after the person signed in there may be no network yet.
            var answered = !ChecksUpdates || await updates.CheckAsync(pressed: false, cancellationToken).ConfigureAwait(false);
            await Task.Delay(answered ? CheckEvery : CheckAgain, cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Takes what the page asks of the app's versions; false when it is nothing of theirs.</summary>
    private bool AskedOfUpdates(FromSettings asked)
    {
        if (_updates is not { } updates)
            return false;
        switch (asked.Kind)
        {
            case "checkUpdate":
                _ = updates.CheckAsync(pressed: true, _ending.Token);
                return true;
            case "update":
                updates.Get();
                return true;
            case "stopUpdate":
                updates.Stop();
                return true;
            case "restartUpdate":
                Update();
                return true;
            case "whatsNew":
                if (updates.Page is { } page)
                    _parts.Person.Open(page);
                return true;
            case "checksUpdates":
                Remember(_remembered with { ChecksUpdates = asked.On });
                return true;
            default:
                return false;
        }
    }

    // The setup program takes the app's place and starts it again.
    private void Update()
    {
        if (_updates?.Take() is not { } setup)
            return;
        Log("The app is updated to " + _updates.Standing.Version);
        _install!(setup);
        _window.Quit();
    }

    // The settings are where it is looked at. Where they cannot be opened the menu does it itself.
    private (string Text, bool Usable, Action? Does)? UpdateItem() => _updates?.Standing switch
    {
        { State: Updates.Ready } => ("Restart to update" + Ends, true, Update),
        { State: Updates.Available, Version: { } version } => ("Update to " + version, true, _up ? () => OpenSettings("about") : _updates.Get),
        _ => null,
    };

    private UpdateTold? Newer() => _updates?.Standing is { } standing ? new(standing.State, standing.Version, standing.Bytes, standing.Got, standing.Checked, standing.Problem, _waits, ChecksUpdates) : null;
}
