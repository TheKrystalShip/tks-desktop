using System.Net.Http.Json;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using TheKrystalShip.Desktop.App;
using TheKrystalShip.Desktop.Bubble;
using TheKrystalShip.Desktop.Screen;
using TheKrystalShip.Desktop.Stop;

namespace TheKrystalShip.Desktop.Windows.App;

/// <summary>
/// The app a person starts: it runs the assistant's programs, listens and answers aloud, and is seen as the bubble, the words beside it and a button on the taskbar.
/// Closing it ends everything it started.
/// </summary>
[SupportedOSPlatform("windows10.0.19041")]
internal sealed class DesktopApp : IDisposable
{
    private const string Title = "TKS Assistant";

    private static readonly string Kept = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "tks-assistant");
    private static readonly string RememberedFile = Path.Combine(Kept, "app.json");

    private static readonly Lock LogGate = new();
    private static StreamWriter? s_log;

    private readonly string _folder = AppContext.BaseDirectory;
    private readonly WindowsDesktop _desktop = new();
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(3) };
    private readonly CancellationTokenSource _ending = new();
    private readonly AppWindow _window = new(Title);
    private readonly BubbleThread _bubble;
    private readonly PageWindow _page = new();
    private readonly BubbleMouse _mouse;
    private readonly EmergencyStop _stop;
    private readonly KeyboardWatch _keyboard;
    private Stack? _stack;
    private WebView? _voice;
    private FromPage? _standing;
    private Remembered _remembered = Remembered.Read(RememberedFile);
    private volatile PointerPlaces _places = new(null, [], default);
    private FromPage? _shown;
    private bool _muted;
    private bool _toldOfMicrophone;

    /// <summary>Runs the app until the person closes it; a second one started beside it ends at once.</summary>
    public static int Run()
    {
        using var alone = new Mutex(initiallyOwned: true, "TKS Assistant", out var first);
        if (!first)
            return 0;

        var code = 0;
        var thread = new Thread(() =>
        {
            const uint singleThreaded = 2;
            AppNative.CoInitializeEx(0, singleThreaded);
            try
            {
                var logs = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "logs")).FullName;
                s_log = new StreamWriter(new FileStream(Path.Combine(logs, "app.log"), FileMode.Create, FileAccess.Write, FileShare.ReadWrite)) { AutoFlush = true };
                // What the app shares with the agent reports there, and nobody sees a console here.
                Console.SetError(new ErrorLog());
                using var app = new DesktopApp();
                app.Start(logs);
                AppWindow.Run();
            }
            catch (Exception ex)
            {
                Log(ex.ToString());
                Tell(ex.Message);
                code = 1;
            }
        }) { Name = "app" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        return code;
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

    private static void Tell(string problem)
    {
        const uint warning = 0x30, inFront = 0x10000;
        AppNative.MessageBoxW(0, problem, Title, warning | inFront);
    }

    private DesktopApp()
    {
        _bubble = new BubbleThread(new BubbleWindow(), Remembered.Colour(_remembered.Accent) ?? new DesktopSettings().Accent, BubblePlace.TopCentre);
        _mouse = new BubbleMouse(
            () => _places with { Bubble = _bubble.Spot },
            over => _window.Do(() => Say(ToPage.Point(over))),
            (on, right, x, y) => _window.Do(() => Pressed(on, right, x, y)));
        _window.Menu = Menu;
        // The agent hears the stop by itself and cuts what it does. Here the voice falls silent, and the bubble leaves for a moment: it was heard.
        _stop = new EmergencyStop(TimeProvider.System, () => { });
        _stop.Pulled += () => _window.Do(Hush);
        _keyboard = new KeyboardWatch(_stop);
    }

    private void Start(string logs)
    {
        Pose();
        _ = StandAsync(_ending.Token);

        var settingsFile = Path.Combine(_folder, SettingsFile.FileName);
        if (!File.Exists(settingsFile))
            throw new FileNotFoundException($"{SettingsFile.FileName} is missing beside the app: copy {SettingsFile.FileName}.example.");
        if (IsThereAsync(StackPlan.Front + "/health", AppJson.Default.FrontHealth, _ => true).GetAwaiter().GetResult())
            throw new InvalidOperationException("An assistant is already running on this computer, started some other way. Stop it first.");
        Directory.CreateDirectory(Path.Combine(_folder, "run"));
        var plan = StackPlan.For(
            _folder, Environment.ProcessPath!, SettingsFile.Read(File.ReadLines(settingsFile), _folder), Key(), Environment.GetEnvironmentVariable("PATH") ?? "");
        _stack = new Stack(plan, logs);
        _ = OpenWhenReadyAsync(plan.ModelServer, _ending.Token);
    }

    // The bubble stands on the first monitor, wherever that is by now.
    private async Task StandAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                if (!_away)
                {
                    var first = _desktop.Monitors()[0];
                    _bubble.Show(first);
                    _window.Do(() => Stand(first));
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
        if (!_page.Stand(monitor))
            return;
        _voice?.Fill((_page.Area.Width, _page.Area.Height));
        Place();
    }

    // Where the words are on the desktop, for the mouse.
    private void Place() => _places = new PointerPlaces(
        null, [.. (_shown?.Sides ?? []).Select(s => PointerPlaces.OnDesktop(s, _page.Area, _page.Scale))], PointerPlaces.OnDesktop(_shown?.Card, _page.Area, _page.Scale));

    private void Pressed(PointerOver on, bool right, int x, int y)
    {
        if (on == PointerOver.Card)
            Say(ToPage.Press((x - _page.Area.X) / _page.Scale, (y - _page.Area.Y) / _page.Scale));
        else if (right)
            Menu();
        else
            Mute(!_muted);
    }

    private volatile bool _away;

    private (string File, string Key) Key()
    {
        var file = Path.Combine(_folder, "model-server.key");
        if (!File.Exists(file))
            File.WriteAllText(file, Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32)));
        return (file, File.ReadAllText(file).Trim());
    }

    // The page opens once the model has loaded, the harness holds the agent and the speech daemon hears.
    private async Task OpenWhenReadyAsync(string modelServer, CancellationToken cancellationToken)
    {
        var patience = DateTime.UtcNow.AddMinutes(4);
        while (!cancellationToken.IsCancellationRequested)
        {
            if (await IsUpAsync(modelServer + "/health").ConfigureAwait(false)
                && await IsThereAsync(StackPlan.Front + "/health", AppJson.Default.FrontHealth, h => h.Registered).ConfigureAwait(false)
                && await IsThereAsync(StackPlan.Front + "/speech", AppJson.Default.SpeechHealth, s => s.Hear).ConfigureAwait(false))
            {
                Log("Everything is up");
                _window.Do(OpenVoice);
                return;
            }

            if (DateTime.UtcNow > patience)
            {
                _window.Do(() =>
                {
                    Tell($"The assistant has not come up in four minutes. What happened is in {Path.Combine(_folder, "logs")}.");
                    AppWindow.Quit();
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
        _voice = new WebView(_page.Handle, (_page.Area.Width, _page.Area.Height), Path.Combine(Kept, "webview"), new Uri(StackPlan.Front + "/"), Heard, why =>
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
                _bubble.Accent(accent);
                if (Remembered.Colour(_remembered.Accent) != accent)
                    (_remembered = _remembered with { Accent = told.Accent }).Write(RememberedFile);
                break;
            case "copy":
                _page.Copy(told.Text ?? "");
                break;
            case "log":
                Log("voice: " + told.Text);
                break;
            case "state":
                var first = _standing is null;
                if (told.State != _standing?.State)
                    Log("voice: " + told.State);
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
                    _window.Do(() => Tell("Windows does not let the assistant hear you. Under Settings, Privacy, Microphone, allow apps and desktop apps to use the microphone, then start the assistant again."));
                }

                break;
        }
    }

    private void Pose()
    {
        var standing = VoiceStanding.Of(_standing, _muted);
        _bubble.Pose(standing.Faded, standing.Mark, standing.Talking);
    }

    private void Mute(bool muted)
    {
        _muted = muted;
        Say(ToPage.Mute(muted));
        Pose();
    }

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
        switch (_window.Choose(_muted ? "Unmute microphone" : "Mute microphone", "Close " + Title))
        {
            case 0:
                Mute(!_muted);
                break;
            case 1:
                AppWindow.Quit();
                break;
        }
    }

    public void Dispose()
    {
        Log("Closing");
        _ending.Cancel();
        _away = true;
        _bubble.Hide();
        _mouse.Dispose();
        _voice?.Dispose();
        _page.Dispose();
        _stack?.Dispose();
        _keyboard.Dispose();
        _bubble.Dispose();
        _window.Dispose();
        _http.Dispose();
        _desktop.Dispose();
        Log("Closed");
    }
}
