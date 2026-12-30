using System.Net.Http.Json;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using TheKrystalShip.Desktop.Bubble;
using TheKrystalShip.Desktop.Captures;
using TheKrystalShip.Desktop.Screen;
using TheKrystalShip.Desktop.Stop;
using TheKrystalShip.Desktop.Tools;

namespace TheKrystalShip.Desktop.App;

/// <summary>
/// The app a person starts: it runs the assistant's programs, listens and answers aloud, and is seen as the bubble, the words beside it and a button on the taskbar.
/// Closing it ends everything it started.
/// </summary>
internal sealed partial class DesktopApp : IDisposable
{
    private const string Title = Product.Name;

    private static readonly string Kept = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "tks-assistant");
    private static readonly string RememberedFile = Path.Combine(Kept, "app.json");
    private static readonly string Logs = Path.Combine(Kept, "logs");

    private static readonly Lock LogGate = new();
    private static StreamWriter? s_log;

    private readonly string _folder = AppContext.BaseDirectory;
    private readonly AppParts _parts;
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(3) };
    private readonly CancellationTokenSource _ending = new();
    private readonly IAppWindow _window;
    private readonly BubbleThread _bubble;
    private readonly IPageWindow _page;
    private readonly IDisposable _mouse;
    private readonly EmergencyStop _stop;
    private readonly IDisposable _keyboard;
    private readonly CaptureEar _captures;
    private string? _captured;
    private Stack? _stack;
    private IPageView? _voice;
    private ISettingsWindow? _settings;
    private string _modelServer = "";
    private IReadOnlyDictionary<string, string> _environment = new Dictionary<string, string>();
    private bool _up;
    private bool _restarting;
    private FromPage? _standing;
    private volatile Remembered _remembered = Remembered.Read(RememberedFile);
    private static readonly PointerPlaces Nowhere = new(null, [], default);
    private volatile PointerPlaces _places = Nowhere;
    private volatile bool _choosing;
    private FromPage? _shown;
    private bool _muted;
    private bool _toldOfMicrophone;

    /// <summary>Runs the app until the person closes it; a second one started beside it ends at once.</summary>
    public static int Run(AppStart start)
    {
        using var alone = start.Alone();
        if (alone is null)
            return 0;
        // What was got before the app was closed is installed before anything of it runs.
        if (start.Install is { } install && UpdatesIn(null) is var updates && updates.Begin(IsWhole) is not null && updates.Take() is { } setup)
        {
            alone.Dispose();
            install(setup);
            return 0;
        }

        var code = 0;
        var thread = new Thread(() =>
        {
            try
            {
                Directory.CreateDirectory(Logs);
                s_log = new StreamWriter(new FileStream(Path.Combine(Logs, "app.log"), FileMode.Create, FileAccess.Write, FileShare.ReadWrite)) { AutoFlush = true };
                // What the app shares with the agent reports there, and nobody sees a console here.
                Console.SetError(new ErrorLog());
                using var app = new DesktopApp(start.Make(Title, Kept), start.Install);
                app.Start();
                app._parts.Window.Run();
            }
            catch (Exception ex)
            {
                Log(ex.ToString());
                start.Tell(ex.Message);
                code = 1;
            }
        }) { Name = "app" };
        if (OperatingSystem.IsWindows())
            thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        return code;
    }

    /// <summary>Deletes the models the app got, for the uninstaller.</summary>
    public static int RemoveModels()
    {
        if (Remembered.Read(RememberedFile).Folder is { } folder)
            Selection.DeleteAll(folder);
        return 0;
    }

    public static void Log(string line)
    {
        lock (LogGate)
            s_log?.WriteLine($"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {line}");
    }

    private sealed class ErrorLog : TextWriter
    {
        public override Encoding Encoding => Encoding.UTF8;

        public override void WriteLine(string? value) => Log(value ?? "");
    }

    private void Tell(string problem) => _parts.Window.Tell(problem);

    private DesktopApp(AppParts parts, Action<string>? install)
    {
        (_parts, _window, _page) = (parts, parts.Window, parts.Page);
        _card = parts.Machine.Card();
        _bubble = new BubbleThread(parts.Bubble, Accent, BubblePlace.TopCentre);
        _mouse = parts.WatchMouse(
            // A menu may lie over the words, and has the press then.
            () => _choosing ? Nowhere : _places with { Bubble = _bubble.Spot },
            (over, cross) => _window.Do(() => Say(ToPage.Point(over, cross))),
            (on, right, x, y) => _window.Do(() => Pressed(on, right, x, y)));
        _window.Menu = Menu;
        _downloads = new Downloads(new Fetch(Remote), DownloadsChanged);
        _remembered = Standing(_remembered);
        _selection = Selection.Of(_remembered, _card, parts.Machine.ModelsFolder());
        Look();
        // The agent hears the stop by itself and cuts what it does. Here the voice falls silent, and the bubble leaves for a moment: it was heard.
        _stop = new EmergencyStop(TimeProvider.System, () => { });
        _stop.Pulled += () => _window.Do(Hush);
        _keyboard = parts.WatchKeys(_stop);
        _captures = new CaptureEar(() => Remembered.Colour(_remembered.Accent) ?? new DesktopSettings().Accent, told => _window.Do(() => Capturing(told)));
        HearNotices();
        if (install is not null)
        {
            _install = install;
            _updates = UpdatesIn(this);
            _updates.Begin(IsWhole);
        }
    }

    // The agent, a program of its own, captures the screen: here it is seen that it does, and what came of it.
    private void Capturing(CaptureTold told)
    {
        switch (told.Kind)
        {
            case CaptureTold.Records or CaptureTold.Ends:
                var on = told.Kind == CaptureTold.Records;
                _bubble.Records(on);
                Say(ToPage.Records(on));
                break;
            case CaptureTold.Saved:
                Log("Captured " + Path.GetFileName(told.Path));
                _captured = told.Path;
                Say(ToPage.Captured(told));
                break;
        }
    }

    private void Start()
    {
        var settingsFile = Path.Combine(Kept, SettingsFile.FileName);
        if (File.Exists(settingsFile))
            _settingsRead = SettingsFile.Read(File.ReadLines(settingsFile));
        if (IsUpAsync(StackPlan.Front + "/health").GetAwaiter().GetResult())
            throw new InvalidOperationException("An assistant is already running on this computer, started some other way. Stop it first.");
        Directory.CreateDirectory(Path.Combine(Kept, "run"));
        _key = Key();
        _stack = new Stack(Logs, _parts.Tether());
        try
        {
            // The version before got it for this one.
            _selection.TakeNext(Version);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Log("What this version was to find here is got again: " + ex.Message);
        }

        _first = !_selection.IsReady;
        Pose();
        _ = FollowUpdatesAsync(_ending.Token);
        _ = StandAsync(_ending.Token);
        if (_first)
        {
            _stack.Start(Plan(_selection), StackPlan.FrontName);
            _ = OpenFirstAsync(_ending.Token);
        }
        else
        {
            Begin();
        }
    }

    // Everything is there: the assistant's programs start.
    private void Begin()
    {
        var plan = Plan(_selection);
        _environment = plan.Environment;
        _modelServer = plan.ModelServer;
        _stack!.Start(plan with { Environment = Speech.In(_environment) });
        _ = OpenWhenReadyAsync(_ending.Token);
    }

    // The bubble stands on the monitor the person chose, wherever that is by now.
    private async Task StandAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                if (!_away && !_first)
                {
                    var on = _remembered.On(_parts.Screen.Monitors());
                    _bubble.Show(on);
                    _window.Do(() => Stand(on));
                }
            }
            catch (InvalidOperationException)
            {
                // No monitor just now: the person's screen is off or changing.
            }

            await Task.Delay(1000, cancellationToken).ContinueWith(_ => { }, TaskScheduler.Default).ConfigureAwait(false);
        }
    }

    private void Stand(MonitorInfo monitor)
    {
        if (_page.Stand(monitor))
            Place();
    }

    // Where the words are on the desktop, for the mouse.
    private void Place() => _places = new PointerPlaces(
        null, [.. (_shown?.Sides ?? []).Select(s => PointerPlaces.OnDesktop(s, _page.Area, _page.Scale))], PointerPlaces.OnDesktop(_shown?.Card, _page.Area, _page.Scale),
        PointerPlaces.OnDesktop(_shown?.Voice, _page.Area, _page.Scale), PointerPlaces.OnDesktop(_shown?.Stop, _page.Area, _page.Scale),
        [.. (_shown?.Crosses ?? []).Select(c => PointerPlaces.OnDesktop(c, _page.Area, _page.Scale))]);

    private void Pressed(PointerOver on, bool right, int x, int y)
    {
        if (on == PointerOver.Stop)
        {
            // The agent is another program: it cuts what it does and has the harness stop, as it does for the keys.
            _parts.GiveStop();
            _stop.Pull();
        }
        else if (on is PointerOver.Card or PointerOver.Voice)
            Say(ToPage.Press((x - _page.Area.X) / _page.Scale, (y - _page.Area.Y) / _page.Scale));
        else if (right)
            Menu();
        else if (!Deaf)
            Mute(!_muted);
    }

    private volatile bool _away;

    private static string Key()
    {
        var file = StackPlan.KeyFile(Kept);
        if (!File.Exists(file))
            File.WriteAllText(file, Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)));
        return File.ReadAllText(file).Trim();
    }

    // The page opens once the model has loaded, the harness holds the agent and the speech daemon hears.
    private async Task<bool> UpAsync() =>
        (!StackPlan.AsksHere(_environment) || await IsUpAsync(_modelServer + "/health").ConfigureAwait(false))
        && await IsThereAsync(StackPlan.Front + "/health", AppJson.Default.FrontHealth, h => h.Registered).ConfigureAwait(false)
        && await IsThereAsync(StackPlan.Front + "/speech", AppJson.Default.SpeechHealth, s => s.Hear).ConfigureAwait(false);

    private async Task OpenWhenReadyAsync(CancellationToken cancellationToken)
    {
        var patience = DateTime.UtcNow.AddMinutes(4);
        while (!cancellationToken.IsCancellationRequested)
        {
            if (await UpAsync().ConfigureAwait(false))
            {
                Log("Everything is up");
                _window.Do(() =>
                {
                    _up = true;
                    OpenVoice();
                    // It starts its program too, before the person says something.
                    _ = ReadOutsideAsync();
                });
                return;
            }

            if (DateTime.UtcNow > patience)
            {
                _window.Do(() =>
                {
                    Tell($"The assistant has not come up in four minutes. What happened is in {Logs}.");
                    _window.Quit();
                });
                return;
            }

            await Task.Delay(500, cancellationToken).ContinueWith(_ => { }, TaskScheduler.Default).ConfigureAwait(false);
        }
    }

    private async Task<bool> IsUpAsync(string address)
    {
        try
        {
            using var answer = await _http.GetAsync(address).ConfigureAwait(false);
            return answer.IsSuccessStatusCode;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return false;
        }
    }

    private async Task<bool> IsThereAsync<T>(string address, JsonTypeInfo<T> type, Predicate<T> good)
    {
        try
        {
            return await _http.GetFromJsonAsync(address, type).ConfigureAwait(false) is { } answer && good(answer);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException)
        {
            return false;
        }
    }

    private void OpenVoice()
    {
        _voice = _page.Open(new Uri(StackPlan.Front + "/"), Heard, why =>
        {
            Log(why);
            (_standing, _shown) = (null, null);
            Place();
            Pose();
            // From within the view's own call, which has to return before it is let go of.
            _ = Task.Delay(3000, _ending.Token).ContinueWith(_ => _window.Do(ReopenVoice), _ending.Token, TaskContinuationOptions.NotOnCanceled, TaskScheduler.Default);
        });
    }

    private void ReopenVoice()
    {
        _voice?.Dispose();
        OpenVoice();
    }

    private void Heard(string json)
    {
        if (JsonSerializer.Deserialize(json, AppJson.Default.FromPage) is not { } told)
            return;
        switch (told.Kind)
        {
            case "level":
                _bubble.Level(told.Level);
                break;
            case "shown":
                _shown = told;
                Place();
                break;
            case "theme" when Remembered.Colour(told.Accent) is { } accent:
                if (Remembered.Colour(_remembered.Accent) != accent)
                    Remember(_remembered with { Accent = told.Accent });
                Look();
                break;
            case "copy":
                _page.Copy(told.Text ?? "");
                break;
            case "log":
                Log("voice: " + told.Text);
                break;
            case "failed":
                _ = SayWhyAsync();
                break;
            case "act":
                _window.Do(() => Act(told.Text, told.Place));
                break;
            case "waits":
                _waits = told.Count;
                break;
            case "over":
                Say(ToPage.Away(_parts.Person.Still() > Gone));
                break;
            case "state":
                var first = _standing is null;
                if (told.State != _standing?.State)
                    Log("voice: " + told.State);
                // A request that is over has used something of the account.
                if (_standing is { Working: true } && !told.Working && _settings is not null)
                    _ = ReadOutsideAsync();
                _standing = told;
                // A page just opened knows nothing of a press made while it was loading; from then on it is the one that knows,
                // since the person can also end the listening by saying so.
                if (first && _muted != told.Muted)
                    Say(ToPage.Mute(_muted));
                else
                    _muted = told.Muted;
                Pose();
                if (told.State == "denied" && !_toldOfMicrophone)
                {
                    _toldOfMicrophone = true;
                    _window.Do(() => Tell(_parts.Person.MicrophoneBlocked));
                }

                break;
        }
    }

    private void Pose()
    {
        var standing = VoiceStanding.Of(_standing, _muted || Deaf);
        _bubble.Pose(standing.Faded, standing.Mark && !Deaf, standing.Talking, standing.Avatar);
    }

    private void Mute(bool muted)
    {
        _muted = muted;
        Say(ToPage.Mute(muted));
        Pose();
    }

    // How many things are waited for, as the page tells.
    private int _waits;

    private string Ends => _waits == 0 ? "" : $" (ends {_waits} {(_waits == 1 ? "wait" : "waits")})";

    /// <summary>Somebody who has touched nothing for so long is taken to be away from the computer.</summary>
    private static readonly TimeSpan Gone = TimeSpan.FromMinutes(1);

    private void Hush()
    {
        Log("The person pulled the emergency stop");
        Say(ToPage.Hush);
        _away = true;
        _bubble.Hide();
        _ = Task.Delay(700).ContinueWith(_ => _away = false, TaskScheduler.Default);
    }

    private void Say(ToPage message) => _voice?.Tell(JsonSerializer.Serialize(message, AppJson.Default.ToPage));

    private void Menu()
    {
        // The settings are a page of the front's, which is there once everything is up.
        _choosing = true;
        // The words are over every other window, the menu too.
        Say(ToPage.Point(PointerOver.Nothing));
        var items = new List<(string Text, bool Usable, Action? Does)>
        {
            (_muted ? "Unmute microphone" : "Mute microphone", true, () => Mute(!_muted)),
            ("Settings", _up || _first, () => OpenSettings()),
            ("", true, null),
            // A conversation ends with the app, and what it waits for with it.
            ("Close " + Title + Ends, true, _window.Quit),
        };
        if (_waits > 0)
            items.InsertRange(0, [($"Waiting for {_waits}", _up, () => OpenSettings("waiting")), ("", true, null)]);
        if (UpdateItem() is { } update)
            items.InsertRange(0, [update, ("", true, null)]);
        var chosen = _window.Choose([.. items.Select(i => (i.Text, i.Usable))]);
        _choosing = false;
        if (chosen >= 0)
            items[chosen].Does?.Invoke();
    }

    // ---- the settings -------------------------------------------------------------------------

    private static string ChoicesFile => OffLimitsChoices.PathIn(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData));

    /// <param name="tab">The part to open them at, by its name in the page's address; null for the first.</param>
    private void OpenSettings(string? tab = null)
    {
        if (_settings is { } open)
        {
            open.Front();
            return;
        }

        _settings = _parts.OpenSettings(new SettingsAsked(
            _first ? Title : Title + " settings", _remembered.On(_parts.Screen.Monitors()), new Uri(StackPlan.Front + "/settings.html" + (tab is null ? "" : "#" + tab)),
            json => _window.Do(() => Asked(json)), () => _ = LookForAllAsync(), () => _window.Do(_first ? _window.Quit : CloseSettings)));
    }

    private void CloseSettings()
    {
        _settings?.Dispose();
        _settings = null;
    }

    // What the settings page asks for. Each answer is what holds now, read anew.
    private void Asked(string json)
    {
        if (_settings is not { } window || JsonSerializer.Deserialize(json, SettingsJson.Default.FromSettings) is not { } asked)
            return;
        if (AskedOfModels(asked, window) || AskedOfFiles(asked, window) || AskedOfNotices(asked) || AskedOfUpdates(asked))
        {
            TellSettings();
            return;
        }

        switch (asked.Kind)
        {
            case "open":
                _ = LookForAllAsync();
                _ = ReadOutsideAsync();
                _ = LookAtRemoteAsync();
                _ = FollowFilesAsync();
                _ = RefreshNoticesAsync();
                break;
            case "dark":
                window.Dark(asked.On);
                return;
            case "monitor":
                Remember(_remembered with { Monitor = asked.Number });
                break;
            case "speechMemory":
                Tune(_remembered with { SpeechMemory = asked.On });
                break;
            case "speechThreads":
                Tune(_remembered with { SpeechThreads = asked.Number });
                break;
            case "speechRate":
                Tune(_remembered with { SpeechRate = asked.Number });
                break;
            case "startAtSignIn":
                _parts.Person.StartsAtSignIn = asked.On;
                break;
            case "terminals":
                (Choices() with { Terminals = asked.On }).Write(ChoicesFile);
                break;
            case "addProgram":
                if (Meant(asked.Program, window) is { } program)
                    Choices().With(program).Write(ChoicesFile);
                break;
            case "removeProgram":
                Choices().Without(asked.Program ?? "").Write(ChoicesFile);
                break;
            case "showFile" or "playGame" when asked.Value is { } place:
                OpenWaited(place);
                return;
            case "openLogs":
                _parts.Person.Open(Logs);
                return;
            case "openMicrophone":
                _parts.Person.OpenMicrophoneSettings();
                return;
            case "restart":
                Restart();
                break;
            case "log":
                Log("settings: " + asked.Program);
                return;
        }

        TellSettings();
    }

    // A program that is open, or one the person picks when none is named.
    private ChosenProgram? Meant(string? open, ISettingsWindow window)
    {
        if (open is not null)
            return OpenPrograms().FirstOrDefault(p => p.Program == open);
        return _parts.Person.PickProgram(window) is { } file ? new ChosenProgram(_parts.Person.NameOf(file), Path.GetFileNameWithoutExtension(file).ToLowerInvariant()) : null;
    }

    private IEnumerable<ChosenProgram> OpenPrograms() => _parts.Windows.All()
        .Where(w => !w.Shell && w.Program is not ("unknown" or "applicationframehost")).DistinctBy(w => w.Program).Select(w => new ChosenProgram(_parts.Person.NameOf(w), w.Program))
        .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase);

    private static OffLimitsChoices Choices()
    {
        try
        {
            return OffLimitsChoices.Read(ChoicesFile);
        }
        catch (FormatException ex)
        {
            Log(ex.Message);
            return new();
        }
    }

    private void TellSettings()
    {
        if (_settings is not { } window)
            return;
        var chosen = Choices();
        var monitors = _parts.Screen.Monitors();
        var told = new ToSettings(
            Version.ToString(), _selection.Agent?.Name ?? _selection.Remote?.Model ?? _selection.ModelName,
            [.. monitors.Select(m => new MonitorChoice(m.Number, m.Bounds.Width, m.Bounds.Height))], _remembered.On(monitors).Number,
            _parts.System, _parts.Person.StartsAtSignIn, HasTerminals() ? chosen.Terminals : null, chosen.Programs,
            [.. OpenPrograms().Where(p => chosen.Programs.All(c => c.Program != p.Program))], Speech, _restarting, Models(), Files(), Notices(), Newer());
        window.Tell(JsonSerializer.Serialize(told, SettingsJson.Default.ToSettings));
    }

    private bool HasTerminals()
    {
        try
        {
            return OffLimits.Read(_folder, Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)).HasTerminals;
        }
        catch (FormatException ex)
        {
            Log(ex.Message);
            return false;
        }
    }

    private void Remember(Remembered now)
    {
        _remembered = now;
        now.Write(RememberedFile);
    }

    private SpeechTuning Speech => SpeechTuning.Of(_remembered, _environment);

    // The speech daemon alone starts again, and loads its models before the person needs them.
    private void Tune(Remembered chosen)
    {
        var before = Speech;
        Remember(chosen);
        if (Speech == before || _stack is not { } stack)
            return;
        Log($"The speech daemon starts again: {Speech}");
        stack.Restart(Speech.In(_environment), StackPlan.VoiceName);
        _ = LoadedAsync();
    }

    // The daemon loads its models before the person needs them. It is asked until it has, unless something was changed again meanwhile.
    private async Task LoadedAsync()
    {
        var (tuned, patience) = (Speech, DateTime.UtcNow.AddMinutes(1));
        while (tuned == Speech && DateTime.UtcNow < patience && !await IsLoadedAsync().ConfigureAwait(false))
            await Task.Delay(500, _ending.Token).ConfigureAwait(false);
    }

    private async Task<bool> IsLoadedAsync()
    {
        try
        {
            using var asked = await _http.PostAsync(StackPlan.Front + "/speech/wake", null, _ending.Token).ConfigureAwait(false);
        }
        catch (HttpRequestException)
        {
            // The front is not there either, and whoever listens next wakes the daemon.
        }

        return await IsThereAsync(StackPlan.Front + "/speech", AppJson.Default.SpeechHealth, s => s is { Loaded: true, Hear: true }).ConfigureAwait(false);
    }

    // The page stays and finds the assistant again by itself, as after any end of the harness.
    private void Restart()
    {
        if (_restarting || _indexing.Running || _stack is not { } stack)
            return;
        Log("The person starts the assistant again");
        _restarting = true;
        stack.Restart();
        _ = BackAsync();

        async Task BackAsync()
        {
            // The programs that were ended still answer for a moment.
            await Task.Delay(2000, _ending.Token).ConfigureAwait(false);
            while (!await UpAsync().ConfigureAwait(false))
                await Task.Delay(500, _ending.Token).ConfigureAwait(false);
            _window.Do(() =>
            {
                _restarting = false;
                TellSettings();
            });
        }
    }

    public void Dispose()
    {
        Log("Closing");
        _ending.Cancel();
        _captures.Dispose();
        _noticesTold?.Dispose();
        _notices?.Dispose();
        _downloads.Pause();
        StopSigningIn();
        _away = true;
        _bubble.Hide();
        _mouse.Dispose();
        _settings?.Dispose();
        _voice?.Dispose();
        _stack?.Dispose();
        _keyboard.Dispose();
        _bubble.Dispose();
        _updates?.Stop();
        _http.Dispose();
        _parts.Dispose();
        Log("Closed");
    }
}
