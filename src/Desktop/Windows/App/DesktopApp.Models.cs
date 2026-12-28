using TheKrystalShip.Desktop.App;

namespace TheKrystalShip.Desktop.Windows.App;

/// <summary>The models the app runs with: what it gets on the first start, and what the person changes in the settings.</summary>
internal sealed partial class DesktopApp
{
    private static readonly HttpClient Remote = new() { Timeout = Timeout.InfiniteTimeSpan };

    private readonly Downloads _downloads;
    private readonly GraphicsCard? _card = Hardware.Card();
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

    private StackPlan Plan(Selection models) =>
        StackPlan.For(_folder, Kept, Environment.ProcessPath!, _settingsRead, models, _key, Environment.GetEnvironmentVariable("PATH") ?? "");

    // A file of the person's own that has gone is not looked for again.
    private static Remembered Standing(Remembered remembered)
    {
        static string? There(string? id) => id is not null && Path.IsPathRooted(id) && !File.Exists(id) ? null : id;
        return remembered with { Model = There(remembered.Model), Hearing = There(remembered.Hearing), Turn = There(remembered.Turn) };
    }

    // ---- the first start ------------------------------------------------------------------------

    private async Task OpenFirstAsync(CancellationToken cancellationToken)
    {
        while (!await IsUpAsync(StackPlan.Front + "/settings.html").ConfigureAwait(false))
            await Task.Delay(200, cancellationToken).ConfigureAwait(false);
        _window.Do(() =>
        {
            Log($"First start: {_card?.Name ?? "no graphics card"}, {_card?.Gigabytes ?? 0} GB, driver {_card?.Driver ?? 0}");
            // The person has pressed Download before, and it goes on by itself.
            if (_remembered.Folder is not null && _card is { Problem: null })
                _downloads.Get(_selection.Missing(), _selection);
            OpenSettings();
        });
    }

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
    private bool AskedOfModels(FromSettings asked, nint window)
    {
        var id = asked.Id ?? "";
        switch (asked.Kind)
        {
            case "model" when _first:
                _selection = _selection with { Model = id };
                return true;
            case "model":
                if (Catalog.Models.All(m => m.Id != id) || _selection.Has(Catalog.Models.First(m => m.Id == id)))
                    Change(_selection with { Model = id }, id);
                return true;
            case "getModel" when Catalog.Models.FirstOrDefault(m => m.Id == id) is { } model:
                Get(Part.Of(model));
                return true;
            case "stopGetting":
                GiveUp(id);
                return true;
            case "deleteModel" when Catalog.Models.FirstOrDefault(m => m.Id == id) is { } model && id != _selection.Model && id != _next?.Model:
                foreach (var file in model.Files)
                    File.Delete(_selection.At(file));
                return true;
            case "ownModel":
                if (PersonChoices.Pick(window, "Use a model of your own", "Models", "*.gguf") is { } own)
                {
                    if (Selection.Refused(own) is { } refused)
                        Tell(refused + ".");
                    else
                        Change(_selection with { Model = own }, own);
                }

                return true;
            case "hearing":
                ChooseSpeech(Catalog.Hearing, id, chosen => _selection with { Hearing = chosen });
                return true;
            case "ownHearing":
                if (PersonChoices.Pick(window, "Use a Whisper model of your own", "Whisper models", "*.bin") is { } hearing)
                    ChooseSpeech(Catalog.Hearing, hearing, chosen => _selection with { Hearing = chosen });
                return true;
            case "turn":
                ChooseSpeech(Catalog.Turn, id, chosen => _selection with { Turn = chosen });
                return true;
            case "ownTurn":
                if (PersonChoices.Pick(window, "Use a Smart Turn model of your own", "Smart Turn models", "*.onnx") is { } turn)
                    ChooseSpeech(Catalog.Turn, turn, chosen => _selection with { Turn = chosen });
                return true;
            case "folder" when _first:
                if (PersonChoices.PickFolder(window, "Where to keep the models") is { } folder)
                    _selection = _selection with { Folder = Hardware.ModelsFolderIn(folder) };
                return true;
            case "download" when _first && _card is { Problem: null }:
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

    private void ChooseSpeech(IReadOnlyList<SpeechModel> list, string id, Func<string, Selection> chosen)
    {
        if (_first)
            _selection = chosen(id);
        else if (Selection.Known(list, id) is { } known && !_selection.Has(known.File))
            Get(Part.Of(known), () => Change(chosen(id), id));
        else
            Change(chosen(id), id);
    }

    // The programs that read the models start again with the next ones. When they do not come up, those before come back.
    private void Change(Selection next, string id)
    {
        if (_next is not null || next == _selection || _stack is not { } stack)
            return;
        Log($"The models change: {next.Model}, {next.Hearing}, {next.Turn}");
        (_next, _failed) = (next, null);
        var language = next.Model != _selection.Model;
        string[] programs = language ? [StackPlan.ModelServerName, StackPlan.HarnessName] : [StackPlan.VoiceName];
        string? ended = null;
        stack.Ended += Note;
        Run(next);
        _ = WaitAsync();

        void Note(string name)
        {
            if (programs.Contains(name))
                Volatile.Write(ref ended, name);
        }

        void Run(Selection models)
        {
            _environment = Plan(models).Environment;
            stack.Restart(Speech.In(_environment), programs);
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

            var why = up ? language ? null : SpeechProblem() : language ? ModelProblem() : SpeechProblem() ?? "it did not load";
            stack.Ended -= Note;
            _window.Do(() =>
            {
                _next = null;
                if (why is null)
                {
                    _selection = next;
                    Remember(next.In(_remembered));
                    Log("The models changed");
                }
                else
                {
                    Log("They did not start: " + why);
                    _failed = (id, "Did not start: " + why);
                    Run(_selection);
                    if (!language)
                        _ = LoadedAsync();
                }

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
        _first, _card, _selection, _next, _failed, _downloads.Standing, Hardware.FreeDisk(_selection.Folder), Hardware.FreeMemory());
}
