using System.Text.RegularExpressions;
using System.ComponentModel;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using TheKrystalShip.Desktop.Bubble;

namespace TheKrystalShip.Desktop.App;

/// <summary>Another company's agent in place of the language model: how it is got, signed in to and shown, and what is said when it cannot answer.</summary>
internal sealed partial class DesktopApp
{
    // The harness may start the agent's program for its answer, and the program asks its maker.
    private static readonly HttpClient Asking = new() { Timeout = TimeSpan.FromSeconds(30) };

    private (string Id, bool Waits)? _entering;
    private Process? _signingIn;
    private OutsideTold? _outside;

    // ---- how it looks ---------------------------------------------------------------------------

    private (byte R, byte G, byte B) Accent => Remembered.Colour(_remembered.Accent) ?? new DesktopSettings().Accent;

    /// <summary>The bubble is the palette's while a language model answers, here or on another computer, and else the agent's own, with the one of <c>avatars\&lt;id&gt;.txt</c> in it where there is such a file.</summary>
    private void Look()
    {
        if (_selection.Agent is not { } agent)
        {
            _bubble.Look(Accent, null);
            return;
        }

        _bubble.Look(agent.Colour, AvatarOf(agent));
    }

    private readonly Dictionary<string, Avatar?> _avatars = [];

    private Avatar? AvatarOf(OnlineAgent agent)
    {
        if (_avatars.TryGetValue(agent.Id, out var known))
            return known;
        Avatar? avatar = null;
        try
        {
            avatar = Avatar.In(Path.Combine(Kept, "avatars", agent.Id + ".txt"));
        }
        catch (Exception ex) when (ex is FormatException or IOException or UnauthorizedAccessException)
        {
            Log($"The avatar of {agent.Name} is not shown: {ex.Message}");
        }

        return _avatars[agent.Id] = avatar;
    }

    private LookTold LookOf(OnlineAgent agent)
    {
        var (r, g, b) = agent.Colour;
        if (AvatarOf(agent) is not { } avatar)
            return new LookTold([r, g, b]);
        var ink = avatar.Ink;
        return new LookTold([r, g, b], [ink.R, ink.G, ink.B], avatar.At(AvatarPose.Rests, 0, still: true).Rows, avatar.Cell.Width, avatar.Cell.Height);
    }

    // ---- its maker's program ----------------------------------------------------------------------

    private readonly Lock _looking = new();
    private readonly Dictionary<string, (string? File, DateTime Written, Installed Found)> _found = [];

    // As it was found last, or looked for now when it never was.
    private Installed FoundOf(OnlineAgent agent)
    {
        lock (_looking)
            return _found.TryGetValue(agent.Id, out var known) ? known.Found : LookFor(agent);
    }

    // The person may install, update or remove one at any moment, so they are looked for as the settings open, as the person comes back to them and as a request fails.
    // Not on the app's own thread: a program is started for its version, once for each file that stands there.
    private Task LookForAllAsync() => Task.Run(() =>
    {
        lock (_looking)
            foreach (var agent in Catalog.Online)
                LookFor(agent);
        _window.Do(() =>
        {
            // The one that is to answer was installed, or stands somewhere else since: the harness is told.
            if (_up && _selection.Agent is { } answers && FoundOf(answers) is { File: { } file } found && file != _program && found.Problem(answers.Program) is null)
                Change(_selection, answers.Id, anew: true);
            TellSettings();
        });
    });

    private Installed LookFor(OnlineAgent agent)
    {
        if (agent.Program is null)
            return Installed.Needless;
        var file = Installed.Find(agent.Program, Environment.ExpandEnvironmentVariables, _parts.Person.SearchPath, File.Exists);
        var written = file is null ? default : File.GetLastWriteTimeUtc(file);
        if (_found.TryGetValue(agent.Id, out var known) && known.File == file && known.Written == written)
            return known.Found;
        var found = file is null ? Installed.Not : new Installed(file, VersionOf(file));
        Log($"{agent.Name}: {(file is null ? "not installed" : $"{found.Version?.ToString() ?? "a version it does not say"} at {file}")}");
        _found[agent.Id] = (file, written, found);
        return found;
    }

    private static Version? VersionOf(string file)
    {
        try
        {
            using var asked = Process.Start(new ProcessStartInfo(file, "--version") { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardInput = true })!;
            asked.StandardInput.Close();
            var said = asked.StandardOutput.ReadToEndAsync();
            if (said.Wait(TimeSpan.FromSeconds(10)))
                return Installed.VersionIn(said.Result);
            asked.Kill(entireProcessTree: true);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
        {
            Log($"{file} does not say its version: {ex.Message}");
        }

        return null;
    }

    // ---- how it stands --------------------------------------------------------------------------

    // Null when nothing says so: the language model answers, or the harness does not.
    private async Task<OutsideTold?> StandsAsync()
    {
        try
        {
            using var answer = await Asking.GetAsync(StackPlan.Front + "/outside", _ending.Token).ConfigureAwait(false);
            return answer.StatusCode == HttpStatusCode.OK ? await answer.Content.ReadFromJsonAsync(AppJson.Default.OutsideTold, _ending.Token).ConfigureAwait(false) : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException || ex is TaskCanceledException && !_ending.IsCancellationRequested)
        {
            Log("How the agent stands is not known: " + ex.Message);
            return null;
        }
    }

    // What it lets be set is kept, to be chosen from while it does not answer.
    private void Stands(OutsideTold? told)
    {
        _outside = told ?? _outside;
        if (_selection.Agent is { } agent && told?.Options is { Count: > 0 } options)
            Remember(_remembered.With(agent.Id, _remembered.Agent(agent.Id) with { Options = options }));
    }

    // It starts anew with it when it answers, and else begins with it.
    private void SetOption(OnlineAgent agent, string option, string value)
    {
        if (_next is not null)
            return;
        var kept = _remembered.Agent(agent.Id);
        var set = new Dictionary<string, string>(kept.Set ?? new Dictionary<string, string>()) { [option] = value };
        Remember(_remembered.With(agent.Id, kept with { Set = set }));
        if (_selection.Agent == agent)
            Change(_selection with { Set = set }, agent.Id);
    }

    private async Task ReadOutsideAsync()
    {
        if (_selection.Agent is not { } agent || !_up)
            return;
        var told = await StandsAsync().ConfigureAwait(false);
        _window.Do(() =>
        {
            if (_selection.Agent != agent)
                return;
            Stands(told);
            TellSettings();
        });
    }

    /// <summary>A request failed: the page is told why, when that is how the agent stands and not the request's own fault.</summary>
    private async Task SayWhyAsync()
    {
        if (_selection.Remote is not null)
        {
            var found = await LookAtRemoteAsync().ConfigureAwait(false);
            _window.Do(() => SayCannot(found is null ? null : Cannot.Of(_selection, found)));
            return;
        }

        var told = _selection.Agent is null ? null : await StandsAsync().ConfigureAwait(false);
        if (_selection.Agent is not null)
            await LookForAllAsync().ConfigureAwait(false);
        _window.Do(() =>
        {
            Stands(told);
            var why = _selection.Agent is { } agent ? Cannot.Of(_selection, FoundOf(agent), told, DateTimeOffset.Now) : null;
            SayCannot(why);
        });
    }

    private void SayCannot(Cannot? why)
    {
        if (why is not null)
            Log("voice: " + why.Words);
        Say(ToPage.Cannot(why));
        TellSettings();
    }

    // What the person pressed under why it cannot answer.
    private void Act(string? id, string? place = null)
    {
        switch (id)
        {
            case PageAct.SignIn when _selection.Agent is { } agent:
                SignIn(agent);
                break;
            case PageAct.Install when _selection.Agent?.Program?.Page is { } page:
                _parts.Person.Open(page);
                break;
            case PageAct.Local:
                AnswerHere();
                break;
            case PageAct.OpenCapture when _captured is { } file && File.Exists(file):
                _parts.Person.Open(file);
                break;
            case PageAct.ShowCapture when _captured is { } file && File.Exists(file):
                _parts.Person.Show(file);
                break;
            case PageAct.StopIndexing:
                _ = AskHarnessAsync(HttpMethod.Delete, "/knowledge/index");
                break;
            case PageAct.ShowFile or PageAct.PlayGame when place is not null:
                OpenWaited(place);
                break;
            case PageAct.StopGetting when place is not null:
                GiveUp(place);
                break;
            case PageAct.Waiting:
                OpenSettings("waiting");
                break;
            case PageAct.Models:
                OpenSettings("model");
                break;
            case PageAct.Settings:
                OpenSettings();
                break;
        }

        TellSettings();
    }

    // What came of something that was waited for. The page names it, so it is only shown in its folder, of addresses only Steam's own of a game is opened, and of programs one the system lists.
    private void OpenWaited(string place)
    {
        if (SteamGame().IsMatch(place))
            _parts.Person.Open(place);
        else if (File.Exists(place))
            _parts.Person.Show(place);
        else if (Path.IsPathFullyQualified(place) && Directory.Exists(place))
            _parts.Person.Open(place);
        else if (place.StartsWith("program:", StringComparison.Ordinal) && _notices?.Programs.FirstOrDefault(p => p.Id == place[8..]) is { } program)
            _parts.Notices!.Open(program.Id);
        else
            Log("What was waited for is not there any more");
    }

    [GeneratedRegex(@"^steam://rungameid/\d+$")]
    private static partial Regex SteamGame();

    // ---- picked ---------------------------------------------------------------------------------

    // One press gets it, signs the person in where nobody is, and has it answer.
    private void Enter(OnlineAgent agent)
    {
        if (_first || _entering is not null || _next is not null || _selection.Agent == agent || FoundOf(agent).Problem(agent.Program) is not null)
            return;
        _failed = null;
        if (!_selection.Has(agent) && Part.Of(agent) is { } adapter)
        {
            Get(adapter, () => Enter(agent));
            return;
        }

        if (agent.Program is null)
        {
            if (_parts.Secrets.Read(KeyOf(agent)) is not null)
                SignedIn(agent);
            else
                SignIn(agent);
            return;
        }

        _entering = (agent.Id, false);
        _ = CheckAsync();

        async Task CheckAsync()
        {
            var signedIn = false;
            try
            {
                using var asked = Start(agent, agent.SignedIn, read: agent.Nobody is not null);
                var said = agent.Nobody is null ? Task.FromResult("") : asked.StandardOutput.ReadToEndAsync(_ending.Token);
                await asked.WaitForExitAsync(_ending.Token).WaitAsync(TimeSpan.FromSeconds(30)).ConfigureAwait(false);
                signedIn = asked.ExitCode == 0 && (agent.Nobody is not { } nobody || !(await said.ConfigureAwait(false)).Contains(nobody, StringComparison.Ordinal));
            }
            catch (Exception ex) when (ex is Win32Exception or TimeoutException)
            {
                // The sign-in, which starts the same program, says what is wrong with it.
                Log($"{agent.Name} did not say whether somebody is signed in: {ex.Message}");
            }

            _window.Do(() =>
            {
                if (signedIn)
                    SignedIn(agent);
                else
                    SignIn(agent);
                TellSettings();
            });
        }
    }

    // The vendor's own program opens the person's browser at its maker's page and waits. No name or password of theirs passes through here.
    private void SignIn(OnlineAgent agent)
    {
        StopSigningIn();
        _entering = (agent.Id, true);
        Log($"The person signs in to {agent.Name} in their browser");
        if (agent.Program is null)
        {
            _ = SignInHereAsync(agent);
            return;
        }

        try
        {
            var asked = _signingIn = Start(agent, agent.SignIn, read: agent.SignInPage is not null);
            _ = WaitAsync(asked);
            if (agent.SignInPage is { } begins)
                _ = OpenPageAsync(asked, begins);
        }
        catch (Win32Exception ex)
        {
            Log(ex.Message);
            _entering = null;
            _failed = (agent.Id, "Did not start: its program does not start");
        }

        // It writes where the sign-in is and waits. Nothing else of what it writes is kept: the address holds the code of this sign-in.
        async Task OpenPageAsync(Process asked, string begins)
        {
            var opened = false;
            try
            {
                while (await asked.StandardOutput.ReadLineAsync().ConfigureAwait(false) is { } line)
                    if (!opened && Installed.PageIn(line, begins) is { } page)
                        opened = _parts.Person.Open(page);
            }
            catch (Exception ex) when (ex is IOException or InvalidOperationException or ObjectDisposedException)
            {
                // It was given up.
            }
        }

        async Task WaitAsync(Process asked)
        {
            await asked.WaitForExitAsync().ConfigureAwait(false);
            _window.Do(() =>
            {
                // Another one was started, or the person gave it up.
                if (_signingIn != asked)
                    return;
                var done = asked.ExitCode == 0;
                Log($"The sign-in ended with code {asked.ExitCode}");
                asked.Dispose();
                (_signingIn, _entering) = (null, null);
                if (done)
                    SignedIn(agent);
                else
                    _failed = (agent.Id, "The sign-in did not work");
                TellSettings();
            });
        }
    }

    // Where the key of the person's account with an agent without a program is kept.
    private static string KeyOf(OnlineAgent agent) => Path.Combine(StackPlan.HomeOf(Kept, agent), "key");

    private CancellationTokenSource? _browser;

    // An agent without a program gives the app a key of the account.
    private async Task SignInHereAsync(OnlineAgent agent)
    {
        var waiting = _browser = CancellationTokenSource.CreateLinkedTokenSource(_ending.Token);
        string? why = null;
        try
        {
            using var asked = new RouterSignIn();
            _parts.Person.Open(asked.Page);
            if (await asked.KeyAsync(Asking, waiting.Token).ConfigureAwait(false) is { } key)
                _parts.Secrets.Write(KeyOf(agent), key);
            else
                why = "it was refused";
        }
        catch (OperationCanceledException) when (waiting.IsCancellationRequested)
        {
            return;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException or IOException or UnauthorizedAccessException or System.Net.Sockets.SocketException or Win32Exception)
        {
            why = ex.Message;
        }

        _window.Do(() =>
        {
            // Another one was started, or the person gave it up.
            if (_browser != waiting)
                return;
            (_browser, _entering) = (null, null);
            Log(why is null ? "The sign-in brought a key" : "The sign-in did not work: " + why);
            if (why is null)
                SignedIn(agent);
            else
                _failed = (agent.Id, "The sign-in did not work");
            TellSettings();
        });
    }

    // A program that runs already holds what it knew of the account, so it starts again.
    private void SignedIn(OnlineAgent agent)
    {
        _entering = null;
        Change(_selection with { Online = agent.Id, Set = _remembered.Agent(agent.Id).Set }, agent.Id, anew: true);
    }

    private void StopSigningIn()
    {
        _entering = null;
        _browser?.Cancel();
        _browser = null;
        if (_signingIn is not { } asked)
            return;
        _signingIn = null;
        try
        {
            asked.Kill(entireProcessTree: true);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            // It has ended already.
        }

        asked.Dispose();
    }

    private Process Start(OnlineAgent agent, string arguments, bool read)
    {
        var start = new ProcessStartInfo(FoundOf(agent).File ?? throw new Win32Exception($"{agent.Name} is not installed."), arguments) { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Kept };
        // The harness starts it with the same folder, and finds the sign-in there.
        foreach (var (variable, place) in agent.HomeVariables)
            start.Environment[variable] = Directory.CreateDirectory(Path.Combine(StackPlan.HomeOf(Kept, agent), place)).FullName;
        if (!read)
            return Process.Start(start) ?? throw new Win32Exception("It did not start.");
        (start.RedirectStandardOutput, start.RedirectStandardInput) = (true, true);
        var started = Process.Start(start) ?? throw new Win32Exception("It did not start.");
        started.StandardInput.Close();
        return started;
    }
}
