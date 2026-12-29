using System.Net.Http.Json;
using System.Text.Json;

using TheKrystalShip.Desktop.App;

namespace TheKrystalShip.Desktop.Windows.App;

/// <summary>The folders the assistant searches, and the run that indexes them, which makes room on the card before it begins and puts everything back after.</summary>
internal sealed partial class DesktopApp
{
    private const string AgentId = "desktop";

    private FoldersStanding? _folders;
    private Indexing _indexing = new();
    private bool _following;

    // The assistant is off while Gemma and the voice make room. While somebody else answers nothing makes room.
    private bool Deaf => _indexing.Running && _selection.Local;

    private FilesTold Files()
    {
        var part = _downloads.Standing.Parts.FirstOrDefault(p => (p.Id == _selection.Finding || p.Id == Part.EngineId) && !p.Done);
        return FilesTold.Of(
            _folders, PersonChoices.KnownFolders(), _indexing, _selection.FindingBytes, _selection.MissingToFind().Sum(p => p.Bytes),
            part is null ? null : (int)(part.Got / 1_000_000), _remembered.IndexSpeed ?? (_selection.Cardless ? FilesTold.FirstSpeedWithoutCard(_selection.FindingBytes) : null), _selection.Local, _selection.Match);
    }

    /// <summary>Takes what the page asks of the folders; false when it is nothing of theirs.</summary>
    private bool AskedOfFiles(FromSettings asked, nint window)
    {
        switch (asked.Kind)
        {
            case "addFolder":
                if ((asked.Id is { } named ? PersonChoices.KnownFolders().FirstOrDefault(k => k.Name == named).Path : PersonChoices.PickFolder(window, "A folder the assistant searches")) is { } folder)
                    _ = GiveAsync(folder);
                return true;
            case "removeFolder" when asked.Id is { } source:
                _ = AskHarnessAsync(HttpMethod.Delete, "/knowledge/sources/" + Uri.EscapeDataString(source));
                return true;
            case "finding" when asked.Id is { } id:
                FindWith(id);
                return true;
            case "ownFinding":
                if (PersonChoices.Pick(window, "Use an embedding model of your own", "Models", "*.gguf") is { } own)
                {
                    if (Selection.RefusedFinding(own) is { } refused)
                        Tell(refused + ".");
                    else
                        FindWith(own);
                }

                return true;
            case "filesMatch":
                Match(asked.Number / 100.0);
                return true;
            case "index":
                Index();
                return true;
            case "stopIndexing":
                _ = AskHarnessAsync(HttpMethod.Delete, "/knowledge/index");
                return true;
            default:
                return false;
        }
    }

    // Another model finds the files from now on. What the one before made of them says nothing to it, so the harness starts anew with it, and all of it waits.
    private void FindWith(string id)
    {
        if (id == _selection.Finding || _indexing.Running || _next is not null || _stack is not { } stack)
            return;
        Log("The files are found with " + id);
        _selection = _selection with { Finding = id, Match = _remembered.MatchOf(id) };
        _indexing = new Indexing();
        Remember(_selection.In(_remembered) with { IndexSpeed = null });
        var plan = Plan(_selection);
        _environment = plan.Environment;
        var with = plan with { Environment = Speech.In(_environment) };
        stack.Stop(StackPlan.FilesName);
        if (_selection.HasFinding)
            stack.Start(with, StackPlan.FilesName);
        stack.Restart(with.Environment, StackPlan.HarnessName);
    }

    // It holds from the next message on. The harness that starts next is told as it starts.
    private void Match(double match)
    {
        if (match is < 0 or > 1)
            return;
        _selection = _selection with { Match = match };
        Remember(_remembered.WithMatch(_selection.Finding, match));
        _environment = Plan(_selection).Environment;
        _ = AskHarnessAsync(HttpMethod.Put, "/knowledge/match", new FolderAsked(Floor: match));
    }

    // One that stands in a folder that is there is searched already. One that holds others takes their place.
    private async Task GiveAsync(string folder)
    {
        var there = _folders?.Folders ?? [];
        if (there.Any(f => FilesTold.Within(folder, f.Path)))
            return;
        foreach (var inside in there.Where(f => FilesTold.Within(f.Path, folder)))
            await AskHarnessAsync(HttpMethod.Delete, "/knowledge/sources/" + Uri.EscapeDataString(inside.Source)).ConfigureAwait(false);
        await AskHarnessAsync(HttpMethod.Post, "/knowledge/directories", new FolderAsked(folder)).ConfigureAwait(false);
    }

    // ---- the harness ----------------------------------------------------------------------------

    // Asks it for something, and then how the folders stand.
    private async Task AskHarnessAsync(HttpMethod method, string path, FolderAsked? body = null)
    {
        try
        {
            using var answer = await SendAsync(method, path, body).ConfigureAwait(false);
            if (!answer.IsSuccessStatusCode)
                Log($"The harness answered {method} {path} with {(int)answer.StatusCode}: {await answer.Content.ReadAsStringAsync(_ending.Token).ConfigureAwait(false)}");
        }
        catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException && !_ending.IsCancellationRequested)
        {
            Log($"The harness did not answer {method} {path}: {ex.Message}");
        }

        await ReadFoldersAsync().ConfigureAwait(false);
    }

    // The person at this computer manages what it searches: nobody else reaches the harness's address.
    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, FolderAsked? body = null)
    {
        using var request = new HttpRequestMessage(method, StackPlan.HarnessAddress + path);
        request.Headers.Add("X-Assistant-Agent", AgentId);
        request.Headers.Add("X-Assistant-Operator", "local");
        if (body is not null)
            request.Content = JsonContent.Create(body, FoldersJson.Default.FolderAsked);
        return await Asking.SendAsync(request, _ending.Token).ConfigureAwait(false);
    }

    private async Task<FoldersStanding?> ReadFoldersAsync()
    {
        FoldersStanding? standing = null;
        try
        {
            using var answer = await SendAsync(HttpMethod.Get, "/knowledge/files").ConfigureAwait(false);
            if (answer.IsSuccessStatusCode)
                standing = await answer.Content.ReadFromJsonAsync(FoldersJson.Default.FoldersStanding, _ending.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException || ex is TaskCanceledException && !_ending.IsCancellationRequested)
        {
            // It is starting, or starting again: what was known stays until it says otherwise.
        }

        if (standing is not null)
            _window.Do(() =>
            {
                _folders = standing;
                SayBusy();
                TellSettings();
            });
        return standing;
    }

    // How they stand changes by itself, so it is asked for while somebody looks.
    private async Task FollowFilesAsync()
    {
        if (_following)
            return;
        _following = true;
        while (_settings is not null && !_ending.IsCancellationRequested)
        {
            await ReadFoldersAsync().ConfigureAwait(false);
            await Task.Delay(1000, _ending.Token).ContinueWith(_ => { }, TaskScheduler.Default).ConfigureAwait(false);
        }

        _following = false;
    }

    // ---- the run --------------------------------------------------------------------------------

    private void Index()
    {
        if (_indexing.Running || _next is not null || _restarting || !_up || _stack is not { } stack)
            return;
        if (!_selection.HasFinding)
        {
            if (_selection.MissingToFind() is [var missing, ..])
                Get(missing, Index);
            else
                Tell("The model is not there any more: " + _selection.Finding);
            return;
        }

        Log("The person has everything indexed");
        _indexing = new Indexing(Running: true, Files: _folders?.Waiting ?? 0);
        // The page does not listen while nobody could hear, and afterwards as it did before.
        var muted = _muted;
        if (Deaf)
            Say(ToPage.Mute(true));
        Pose();
        SayBusy();
        _ = RunAsync();

        async Task RunAsync()
        {
            string? problem;
            IndexStanding? ran = null;
            var gemma = _selection.Local;
            string? ended = null;
            void Note(string name)
            {
                if (name == StackPlan.FilesCardName)
                    Volatile.Write(ref ended, name);
            }

            stack.Ended += Note;
            try
            {
                // A plan made now names the model, which the harness did not know when it started if it was got just now.
                var plan = Plan(_selection);
                var knew = _environment.ContainsKey("Llm__Embedding__Endpoint");
                _environment = plan.Environment;
                var with = plan with { Environment = Speech.In(_environment) };
                if (gemma)
                {
                    stack.Stop(StackPlan.ModelServerName);
                    stack.Stop(StackPlan.VoiceName);
                }

                stack.Stop(StackPlan.FilesName);
                stack.Start(with, StackPlan.FilesCardName);
                if (!knew)
                    stack.Restart(with.Environment, StackPlan.HarnessName);
                (problem, ran) = await FollowRunAsync(() => Volatile.Read(ref ended) is not null).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex)
            {
                Log("Indexing failed: " + ex);
                problem = "Did not start: the logs say more";
            }
            finally
            {
                stack.Ended -= Note;
            }

            if (problem is not null)
                Log("Indexing ended: " + problem);
            // Everything comes back, whatever became of it.
            stack.Stop(StackPlan.FilesCardName);
            var back = Plan(_selection);
            stack.Start(back with { Environment = Speech.In(back.Environment) });
            while (!_ending.IsCancellationRequested && !await UpAsync().ConfigureAwait(false))
                await Task.Delay(500, _ending.Token).ContinueWith(_ => { }, TaskScheduler.Default).ConfigureAwait(false);
            _window.Do(() =>
            {
                Log("Indexing is over");
                if (gemma)
                    Mute(muted);
                _indexing = new Indexing(Problem: problem);
                // A short run says more of how long the model took to load than of the card.
                if (ran is { Done: >= 500, Seconds: > 5 })
                    Remember(_remembered with { IndexSpeed = ran.Done / ran.Seconds });
                Pose();
                Say(ToPage.Busy(null));
                _ = ReadFoldersAsync();
            });
        }
    }

    // Begins it once the harness is there, and stays with it to its end. Answers what went wrong, in words.
    private async Task<(string? Problem, IndexStanding? Ran)> FollowRunAsync(Func<bool> died)
    {
        var patience = DateTime.UtcNow.AddMinutes(2);
        while (true)
        {
            try
            {
                using var begun = await SendAsync(HttpMethod.Post, "/knowledge/index").ConfigureAwait(false);
                if (begun.IsSuccessStatusCode)
                    break;
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException && !_ending.IsCancellationRequested)
            {
                // It starts again with the model it has to know.
            }

            if (DateTime.UtcNow > patience)
                return ("Did not start: the logs say more", null);
            await Task.Delay(500, _ending.Token).ConfigureAwait(false);
        }

        while (true)
        {
            await Task.Delay(1000, _ending.Token).ConfigureAwait(false);
            var standing = await ReadFoldersAsync().ConfigureAwait(false);
            if (died())
            {
                using var stopped = await SendAsync(HttpMethod.Delete, "/knowledge/index").ConfigureAwait(false);
                return (Says(StackPlan.FilesCardName, "out of memory") || Says(StackPlan.FilesCardName, "failed to allocate")
                    ? "Not enough graphics memory. Close a game or a video program" : "Did not start: the logs say more", null);
            }

            if (standing?.Index is { Running: false } over)
                return (over.Problem is null ? null : "Did not end: the logs say more", over);
        }
    }

    // What the page beside the bubble says of it to whoever points there.
    private void SayBusy()
    {
        if (Deaf && Files().Index is { State: "running" } index)
            Say(ToPage.Busy($"Indexing your files, about {index.Minutes} min left"));
    }
}
