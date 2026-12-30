namespace TheKrystalShip.Desktop.App;

/// <summary>The models the app runs with: what it gets on the first start, and what the person changes in the settings.</summary>
internal sealed partial class DesktopApp
{
    private static readonly HttpClient Remote = new() { Timeout = Timeout.InfiniteTimeSpan };

    private readonly Downloads _downloads;
    private readonly GraphicsCard? _card;
    // What is done once a part is there, by the part's id.
    private readonly Dictionary<string, Action> _once = [];
    private IReadOnlyDictionary<string, string> _settingsRead = SettingsFile.Defaults;
    private string _key = "";
    private Selection _selection;
    private Selection? _next;
    private (string Id, string Why)? _failed;
    // Not all that is needed is there: nothing but the front runs, and the bubble stays away.
    private volatile bool _first;
    private int _telling;

    private StackPlan Plan(Selection models)
    {
        _program = models.Agent is { } agent ? FoundOf(agent).File : null;
        var plan = StackPlan.For(_folder, Kept, Environment.ProcessPath!, _settingsRead, models, _key, Environment.GetEnvironmentVariable(OnThis.Libraries) ?? "", _program, models.Remote is not null ? _parts.Secrets.Read(StackPlan.RemoteKeyFile(Kept)) : models.Agent is { Program: null } asked ? _parts.Secrets.Read(KeyOf(asked)) : null);
        return plan with { Programs = [.. plan.Programs, .. _parts.Beside] };
    }

    // The maker's program the harness was started with; null for none, and for one that was not there.
    private string? _program;

    // A file of the person's own that has gone is not looked for again.
    private static Remembered Standing(Remembered remembered)
    {
        static string? There(string? id) => id is not null && Path.IsPathRooted(id) && !File.Exists(id) ? null : id;
        return remembered with { Model = There(remembered.Model), Hearing = There(remembered.Hearing), Turn = There(remembered.Turn), Finding = There(remembered.Finding) };
    }

    // ---- the first start ------------------------------------------------------------------------

    private async Task OpenFirstAsync(CancellationToken cancellationToken)
    {
        while (!await IsUpAsync(StackPlan.Front + "/settings.html").ConfigureAwait(false))
            await Task.Delay(200, cancellationToken).ConfigureAwait(false);
        _window.Do(() =>
        {
            Log($"First start: {_card?.Name ?? "no graphics card"}, {_card?.Gigabytes ?? 0} GB, driver {_card?.Driver ?? 0}");
            // The person has pressed Download before, and it goes on by itself. So it does when a newer version needs something more, whether or not the other computer is on just now.
            if (_remembered.Folder is not null && _selection.CanAnswer)
                _downloads.Get(_selection.Missing(), _selection);
            OpenSettings();
        });
    }

    // Somebody is there to answer once everything is got.
    private bool CanBegin => _selection.CanAnswer && (_selection.Remote is null || _reached is { Asking: false, Found: null or { Computer: not null } });

    private void Download()
    {
        // Everything was in the folder the person picked.
        if (_selection.Missing() is not { Count: > 0 } missing)
        {
            FirstDone();
            return;
        }

        Remember(_selection.In(_remembered));
        _downloads.Get(missing, _selection);
    }

    private void FirstDone()
    {
        Remember(_selection.In(_remembered));
        _first = false;
        CloseSettings();
        Begin();
    }

    // ---- the downloads --------------------------------------------------------------------------

    // They tell of each piece that comes. The page is told a few times a second, and of the last change always.
    private void DownloadsChanged()
    {
        if (Interlocked.Exchange(ref _telling, 1) == 1)
            return;
        _ = Task.Delay(250).ContinueWith(_ =>
        {
            Volatile.Write(ref _telling, 0);
            _window.Do(DownloadsStand);
        }, TaskScheduler.Default);
    }

    private void DownloadsStand()
    {
        var standing = _downloads.Standing;
        if (standing.Problem is { } problem)
            Log("The download stopped: " + problem);
        Say(ToPage.Gets(standing));
        if (_first)
        {
            if (standing is { Running: false, Problem: null, Parts.Count: > 0 } && standing.Parts.All(p => p.Done))
            {
                FirstDone();
                return;
            }
        }
        else
        {
            foreach (var part in standing.Parts.Where(p => p.Done))
                if (_once.Remove(part.Id, out var then))
                    then();
        }

        TellSettings();
    }

    private void Get(Part part, Action? then = null)
    {
        if (then is not null)
            _once[part.Id] = then;
        _downloads.Get([part], _selection);
    }

    private void GiveUp(string id)
    {
        _once.Remove(id);
        _ = _downloads.GiveUpAsync(id);
    }

    // ---- another model --------------------------------------------------------------------------

    /// <summary>Takes what the page asks of the models; false when it is nothing of theirs.</summary>
    private bool AskedOfModels(FromSettings asked, ISettingsWindow window)
    {
        if (AskedOfRemote(asked))
            return true;
        var id = asked.Id ?? "";
        switch (asked.Kind)
        {
            case "answers" when Catalog.Online.FirstOrDefault(a => a.Id == id) is { } agent:
                Enter(agent);
                return true;
            case "signIn" when Catalog.Online.FirstOrDefault(a => a.Id == id) is { } agent:
                SignIn(agent);
                return true;
            case "install" when Catalog.Online.FirstOrDefault(a => a.Id == id) is { } agent:
                if (agent.Program?.Page is { } page)
                    _parts.Person.Open(page);
                return true;
            case "option" when Catalog.Online.FirstOrDefault(a => a.Id == id) is { } agent && asked is { Option: { } option, Value: { } value }:
                SetOption(agent, option, value);
                return true;
            case "local":
                AnswerHere();
                return true;
            case "stopGetting" when _entering?.Id == id:
                StopSigningIn();
                return true;
            case "model" when _first:
                _selection = id == OtherComputer.Id ? _selection with { Online = id } : _selection.Cardless ? _selection : _selection with { Online = null, Model = id };
                return true;
            case "model":
                ChooseModel(id);
                return true;
            case "stopGetting":
                GiveUp(id);
                return true;
            case "delete" when Catalog.Online.FirstOrDefault(a => a.Id == id) is { } agent && _selection.Agent != agent && _next?.Agent != agent && _entering is null:
                Try(() => _selection.Delete(agent));
                return true;
            case "delete" when Catalog.Models.FirstOrDefault(m => m.Id == id) is { } model && (id != _selection.Model || !_selection.Local) && id != _next?.Model:
                Try(() =>
                {
                    foreach (var file in model.Files)
                        File.Delete(_selection.At(file));
                });
                return true;
            case "ownModel":
                if (_parts.Person.Pick(window, "Use a model of your own", "Models", "*.gguf") is { } own)
                {
                    if (Selection.Refused(own) is { } refused)
                        Tell(refused + ".");
                    else
                        ChooseModel(own);
                }

                return true;
            case "hearing":
                ChooseSpeech(Catalog.Hearing, id, chosen => _selection with { Hearing = chosen });
                return true;
            case "ownHearing":
                if (_parts.Person.Pick(window, "Use a Whisper model of your own", "Whisper models", "*.bin") is { } hearing)
                    ChooseSpeech(Catalog.Hearing, hearing, chosen => _selection with { Hearing = chosen });
                return true;
            case "turn":
                ChooseSpeech(Catalog.Turn, id, chosen => _selection with { Turn = chosen });
                return true;
            case "ownTurn":
                if (_parts.Person.Pick(window, "Use a Smart Turn model of your own", "Smart Turn models", "*.onnx") is { } turn)
                    ChooseSpeech(Catalog.Turn, turn, chosen => _selection with { Turn = chosen });
                return true;
            case "folder" when _first:
                if (_parts.Person.PickFolder(window, "Where to keep the models") is { } folder)
                    _selection = _selection with { Folder = Disks.ModelsFolderIn(folder) };
                return true;
            case "download" when _first && CanBegin:
                Download();
                return true;
            case "pause":
                _downloads.Pause();
                return true;
            case "resume":
                _downloads.Resume();
                return true;
            default:
                return false;
        }
    }

    // A file that is held open by something else stays, and the page shows that it does.
    private static void Try(Action delete)
    {
        try
        {
            delete();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log("Not deleted: " + ex.Message);
        }
    }

    // The model of this computer: got where it is not there. While somebody else answers it is only noted, and loaded once it is gone back to.
    private void ChooseModel(string id)
    {
        if (_next is not null)
            return;
        if (Catalog.Models.FirstOrDefault(m => m.Id == id) is { } known && !_selection.Has(known))
        {
            Get(Part.Of(known), () => ChooseModel(id));
            return;
        }

        if (_selection.Local)
        {
            Change(_selection with { Model = id }, id);
            return;
        }

        _selection = _selection with { Model = id };
        Remember(_selection.In(_remembered));
    }

    // This computer answers again, with the model that was chosen for it.
    private void AnswerHere()
    {
        if (_selection.Cardless)
            return;
        if (_selection.Known is { } known && !_selection.Has(known))
            Get(Part.Of(known), AnswerHere);
        else
            Change(_selection with { Online = null, Set = null }, _selection.Model);
    }

    private void ChooseSpeech(IReadOnlyList<SpeechModel> list, string id, Func<string, Selection> chosen)
    {
        if (_first)
            _selection = chosen(id);
        else if (Selection.Find(list, id) is { } known && !_selection.Has(known.File))
            Get(Part.Of(known), () => Change(chosen(id), id));
        else
            Change(chosen(id), id);
    }

    // The programs that read the models start again with the next ones. When they do not come up, those before come back. The model server runs until
    // somebody else answers, and is started before that one is given up, so that what was there is there again at once.
    private void Change(Selection next, string id, bool anew = false)
    {
        if (_next is not null || _indexing.Running || (next == _selection && !anew) || _stack is not { } stack)
            return;
        Log($"The models change: {(next.Remote is { } remote ? $"{remote.Model} on {remote.Host}" : next.Online ?? next.Model)}, {next.Hearing}, {next.Turn}");
        (_next, _failed) = (next, null);
        var before = _selection;
        var language = anew || next.Online != before.Online || next.Set != before.Set || (next.Local ? next.Model != before.Model : next.Remote != before.Remote);
        string[] programs = !language ? [StackPlan.VoiceName]
            : before.Local && next.Local ? [StackPlan.ModelServerName, StackPlan.HarnessName] : [StackPlan.HarnessName];
        string[] watched = language && next.Local ? [StackPlan.ModelServerName, StackPlan.HarnessName] : programs;
        string? ended = null;
        stack.Ended += Note;
        Run(next);
        _ = WaitAsync();

        void Note(string name)
        {
            if (watched.Contains(name))
                Volatile.Write(ref ended, name);
        }

        void Run(Selection models)
        {
            var plan = Plan(models);
            _environment = plan.Environment;
            var environment = Speech.In(_environment);
            // It has its own model in its environment already when it runs.
            if (language && models.Local)
                stack.Start(plan with { Environment = environment }, StackPlan.ModelServerName);
            stack.Restart(environment, programs);
        }

        async Task WaitAsync()
        {
            // The programs that were ended still answer for a moment.
            await Task.Delay(1500, _ending.Token).ConfigureAwait(false);
            var patience = DateTime.UtcNow.AddMinutes(language ? 4 : 2);
            var up = false;
            while (!up && Volatile.Read(ref ended) is null && DateTime.UtcNow < patience)
            {
                await Task.Delay(300, _ending.Token).ConfigureAwait(false);
                // A file that does not read leaves the daemon there, without that model.
                if (!language && SpeechProblem() is not null)
                    break;
                up = language ? await UpAsync().ConfigureAwait(false) : await IsLoadedAsync().ConfigureAwait(false);
            }

            var why = up ? language ? null : SpeechProblem() : !language ? SpeechProblem() ?? "it did not load" : next.Local ? ModelProblem() : "the logs say more";
            var outside = why is null && next.Agent is not null ? await StandsAsync().ConfigureAwait(false) : null;
            if (why is null && next.Agent is not null && outside is null or { State: OutsideTold.Down })
                why = "its program does not start";
            if (why is null && outside is { State: OutsideTold.Refused })
                why = "the logs say more";
            // Signing in again would not help, so whoever answered before goes on.
            if (why is null && outside is { State: OutsideTold.NoModels })
                why = "your account has no models";
            stack.Ended -= Note;
            _window.Do(() =>
            {
                _next = null;
                if (why is null)
                {
                    _selection = next;
                    Stands(outside);
                    Remember(next.In(_remembered));
                    Log("The models changed");
                    if (language)
                        Say(ToPage.Can);
                }
                else
                {
                    Log("They did not start: " + why);
                    _failed = (id, "Did not start: " + why);
                    Run(_selection);
                    if (!language)
                        _ = LoadedAsync();
                }

                // What does not answer gives the graphics card its memory back.
                if (!_selection.Local)
                    stack.Stop(StackPlan.ModelServerName);
                Look();
                TellSettings();
            });
        }
    }

    private static string ModelProblem() =>
        Says(StackPlan.ModelServerName, "out of memory") ? "not enough graphics memory" : Says(StackPlan.ModelServerName, "failed to load model") ? "the file cannot be read" : "the logs say more";

    // A speech daemon answers without a model that does not load, and its log alone says so.
    private static string? SpeechProblem() =>
        Says(StackPlan.VoiceName, "could not load the end-of-turn model") || Says(StackPlan.VoiceName, "could not load the recognition model") ? "the file cannot be read" : null;

    // The log is the one of the last run: a program that has ended is not started again at once.
    private static bool Says(string program, string words)
    {
        try
        {
            using var log = new StreamReader(new FileStream(Path.Combine(Logs, program + ".log"), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
            return log.ReadToEnd().Contains(words, StringComparison.OrdinalIgnoreCase);
        }
        catch (IOException)
        {
            // It is not there, or being put aside.
            return false;
        }
    }

    private ModelsTold Models() => ModelsTold.Of(
        _first, _card, _selection, _next, _failed, _downloads.Standing, Disks.Free(_selection.Folder), _parts.Machine.FreeMemory(), _entering, _outside, _remembered.Agent, LookOf, FoundOf, _reached, HasRemoteKey);
}
