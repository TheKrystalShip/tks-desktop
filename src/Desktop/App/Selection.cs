namespace TheKrystalShip.Desktop.App;

/// <summary>The models the app runs with, and the folder that holds what it gets by itself.</summary>
/// <param name="Folder">It has llama.cpp, <c>models</c>, <c>voice-models</c> and, on Windows, what hears and speaks in it.</param>
/// <param name="Model">One of <see cref="Catalog.Models"/> by its id, or the path of a file of the person's own.</param>
/// <param name="Hearing">The same of <see cref="Catalog.Hearing"/>.</param>
/// <param name="Turn">The same of <see cref="Catalog.Turn"/>, or <see cref="None"/>.</param>
/// <param name="Online">Who answers in place of <paramref name="Model"/>: one of <see cref="Catalog.Online"/> by its id, or <see cref="OtherComputer.Id"/>; null while the model does.</param>
/// <param name="Set">What was chosen of what that one lets be set, by its own ids; null for what it takes by itself.</param>
public sealed record Selection(string Folder, string Model, string Hearing, string Turn, string? Online = null, IReadOnlyDictionary<string, string>? Set = null)
{
    /// <summary>What a person's files are found with: one of <see cref="Catalog.Finding"/> by its id, or the path of a file of the person's own.</summary>
    public string Finding { get; init; } = Catalog.Finding[0].Id;

    /// <summary>How near in meaning a passage has to come to a message to stand beside it, from 0 to 1. Each model has a measure of its own.</summary>
    public double Match { get; init; } = MatchAtFirst;

    /// <summary>The computer that answers while <see cref="Online"/> says so, and the one to go back to while it does not; null where none was found.</summary>
    public OtherComputer? Other { get; init; }

    /// <summary>There is no card here that a model could run on: what hears runs on the processor too.</summary>
    public bool Cardless { get; init; }

    /// <summary>The model of this computer answers.</summary>
    public bool Local => Online is null;

    /// <summary>The computer that answers in place of this one; null while it does not, and while none was found.</summary>
    public OtherComputer? Remote => Online == OtherComputer.Id ? Other : null;

    /// <summary>What holds until the person sets it. It was measured with the model that is recommended: 13 of 16 requests get their file, and none of 30 messages about something else gets one.</summary>
    public const double MatchAtFirst = 0.72;

    /// <summary>No model tells that the person has finished: their pause alone does.</summary>
    public const string None = "none";

    /// <summary>The folder of llama.cpp, within <see cref="Folder"/>.</summary>
    public const string EngineFolder = "llama.cpp";

    /// <summary>The release of what the app unpacked there itself. A folder without this file is the person's own, and stays as it is.</summary>
    private const string ReleaseFile = "tks-release.txt";

    /// <summary>What was chosen, and what is recommended where nothing was.</summary>
    public static Selection Of(Remembered chosen, GraphicsCard? card, string folder) => new(
        chosen.Folder ?? folder, chosen.Model ?? (Catalog.For(card) ?? Catalog.Models[0]).Id, chosen.Hearing ?? Catalog.HearingFor(card).Id, chosen.Turn ?? Catalog.Turn[0].Id,
        // Without a card nobody but another computer, or another company's agent, can answer.
        Catalog.Online.FirstOrDefault(a => a.Id == chosen.Online)?.Id ?? (card is not { Problem: null } || chosen is { Online: OtherComputer.Id, Other: not null } ? OtherComputer.Id : null),
        chosen.Online is { } online ? chosen.Agent(online).Set : null)
    {
        Finding = chosen.Finding ?? Catalog.Finding[0].Id,
        Match = chosen.MatchOf(chosen.Finding ?? Catalog.Finding[0].Id),
        Other = chosen.Other,
        Cardless = card is not { Problem: null },
    };

    public Remembered In(Remembered remembered) => remembered with { Folder = Folder, Model = Model, Hearing = Hearing, Turn = Turn, Online = Online, Finding = Finding, Other = Other };

    public string At(RemoteFile file) => Path.Combine(Folder, file.Folder, file.Name);

    /// <summary>Whether a file is there whole. It was held against its digest as it was got, and its size says that it was.</summary>
    public bool Has(RemoteFile file) => new FileInfo(At(file)) is { Exists: true } there && there.Length == file.Bytes;

    public bool Has(ModelSet model) => model.Files.All(Has);

    /// <summary>llama.cpp for this computer.</summary>
    public Part Engine => Cardless ? Part.PlainEngine : Part.Engine;

    /// <summary>llama.cpp's server, as the app is tried with it or as the person put it there.</summary>
    public bool HasEngine => Has(Engine);

    /// <summary>What hears and speaks, for this computer.</summary>
    public IReadOnlyList<Part> SpeechParts => [.. new[] { Part.Speech, Cardless ? null : Part.SpeechCard }.OfType<Part>()];

    /// <summary>The folder of the speech program; null where it stands in the app's own.</summary>
    public string? SpeechFolder => Part.Speech is { } part ? Path.Combine(Folder, part.Into!.Folder) : null;

    /// <summary>Whether what joins an agent to the harness is there. One that needs nothing has it.</summary>
    public bool Has(OnlineAgent agent) => Part.Of(agent) is not { } part || Has(part);

    /// <summary>Whether what the app unpacks is there, of the release that is wanted.</summary>
    public bool Has(Part part)
    {
        var unpacked = part.Into!;
        var at = Path.Combine(Folder, unpacked.Folder);
        if (!File.Exists(Path.Combine([at, .. unpacked.Holds.Split('/')])))
            return false;
        var release = Path.Combine(at, ReleaseFile);
        return !File.Exists(release) || File.ReadAllText(release).Trim() == unpacked.Release;
    }

    /// <summary>Where the model stands that finds a person's files.</summary>
    public string FindingFile => Find(Catalog.Finding, Finding) is { } known ? At(known.File) : Finding;

    /// <summary>Its bytes, whether it is there or still to be got.</summary>
    public long FindingBytes => Find(Catalog.Finding, Finding)?.File.Bytes ?? (new FileInfo(Finding) is { Exists: true } own ? own.Length : 0);

    /// <summary>Whether it is there, with what runs it.</summary>
    public bool HasFinding => HasEngine && (Find(Catalog.Finding, Finding) is { } known ? Has(known.File) : File.Exists(Finding));

    /// <summary>What is still to be got before their files can be found.</summary>
    public IReadOnlyList<Part> MissingToFind() =>
        [.. HasEngine ? [] : new[] { Engine }, .. Find(Catalog.Finding, Finding) is { } known && !Has(known.File) ? [Part.Of(known)] : Array.Empty<Part>()];

    /// <summary>Why a file the person picked cannot find their files; null when it can.</summary>
    public static string? RefusedFinding(string model) => Gguf.Embeds(model) switch
    {
        null => "This is not a GGUF model",
        0 => "This is no embedding model",
        _ => null,
    };

    /// <summary>What the app got for an agent takes of the disk; 0 while there is nothing.</summary>
    public long Size(OnlineAgent agent) =>
        Part.Of(agent) is { } part && new DirectoryInfo(Path.Combine(Folder, part.Into!.Folder)) is { Exists: true } at ? at.EnumerateFiles("*", SearchOption.AllDirectories).Sum(f => f.Length) : 0;

    /// <summary>Deletes what the app got for an agent. The maker's program is the person's and stays.</summary>
    public void Delete(OnlineAgent agent)
    {
        if (Part.Of(agent) is not { } part)
            return;
        var at = Path.Combine(Folder, part.Into!.Folder);
        if (Directory.Exists(at) && Made(at))
            Directory.Delete(at, recursive: true);
    }

    /// <summary>Says of a folder which release the app put in it.</summary>
    public static void Name(string folder, string release) => File.WriteAllText(Path.Combine(folder, ReleaseFile), release);

    /// <summary>Whether a folder is one the app made.</summary>
    public static bool Made(string folder) => File.Exists(Path.Combine(folder, ReleaseFile));

    /// <summary>Everything is there, and somebody who answers.</summary>
    public bool IsReady => Missing().Count == 0 && (Online != OtherComputer.Id || Other is not null);

    /// <summary>Somebody can answer once everything is got.</summary>
    public bool CanAnswer => Local ? !Cardless : Agent is not null || Remote is not null;

    /// <summary>What is still to be got before this can run, the small parts first.</summary>
    public IReadOnlyList<Part> Missing()
    {
        var parts = new List<Part>();
        foreach (var speech in new[] { Catalog.Voice, Find(Catalog.Turn, Turn), Find(Catalog.Hearing, Hearing) })
            if (speech is not null && !Has(speech.File))
                parts.Add(Part.Of(speech));
        parts.AddRange(SpeechParts.Where(p => !Has(p)));
        // What hears on the card needs what llama.cpp needs there. Without one, only the search of files runs it, and gets it.
        if (!HasEngine && !Cardless)
            parts.Add(Engine);
        if (Agent is { } agent)
        {
            if (!Has(agent) && Part.Of(agent) is { } part)
                parts.Add(part);
        }
        else if (Local && Known is { } set && !Has(set))
        {
            parts.Add(Part.Of(set));
        }

        return parts;
    }

    // What a newer version is to find here, by its version.
    private const string NextFolder = "tks-next";

    /// <summary>The place in <see cref="Folder"/> where what a newer version needs waits for it.</summary>
    public Selection Next(string version) => this with { Folder = Path.Combine(Folder, NextFolder, version) };

    /// <summary>What of another version's parts this computer uses and has not.</summary>
    public IReadOnlyList<Part> Wants(IReadOnlyList<Part> parts)
    {
        string?[] chosen = [Hearing, Turn, Catalog.Voice.Id, Online, Local ? Model : null, HasFinding ? Finding : null, !Cardless || HasEngine ? Part.EngineId : null];
        return [.. parts.Where(p => (p.Needed || chosen.Contains(p.Id)) && (p.Card ?? !Cardless) == !Cardless && !(p.Into is null ? p.Files.All(Has) : Has(p)))];
    }

    /// <summary>Puts what the version before got for this one where it belongs, and deletes what is left of it.</summary>
    public void TakeNext(Version version)
    {
        var all = Path.Combine(Folder, NextFolder);
        if (!Directory.Exists(all))
            return;
        var next = Next(version.ToString());
        foreach (var part in Missing().Concat(MissingToFind()).DistinctBy(p => p.Id))
        {
            foreach (var file in part.Files.Where(f => next.Has(f)))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(At(file))!);
                File.Move(next.At(file), At(file), overwrite: true);
            }

            if (part.Into is not null && part.Files.All(Has))
                Downloads.Unpack(part, this);
        }

        // A version that is still to come keeps its own.
        foreach (var over in Directory.GetDirectories(all).Where(d => Version.TryParse(Path.GetFileName(d), out var of) && of <= version))
            Directory.Delete(over, recursive: true);
        if (!Directory.EnumerateFileSystemEntries(all).Any())
            Directory.Delete(all);
    }

    /// <summary>Who answers in place of the language model; null while it does.</summary>
    public OnlineAgent? Agent => Catalog.Online.FirstOrDefault(a => a.Id == Online);

    /// <summary>Whether the language model is there to be gone back to.</summary>
    public bool HasModel => !Cardless && (Known is { } set ? Has(set) : File.Exists(Model));

    /// <summary>What people call the language model.</summary>
    public string ModelName => Known?.Name ?? Path.GetFileNameWithoutExtension(Model);

    /// <summary>The language model as the app knows it; null for a file of the person's own.</summary>
    public ModelSet? Known => Catalog.Models.FirstOrDefault(m => m.Id == Model);

    /// <summary>A model of a list, by its id; null for a file of the person's own and for none.</summary>
    public static SpeechModel? Find(IReadOnlyList<SpeechModel> list, string id) => list.FirstOrDefault(m => m.Id == id);

    /// <summary>The settings with these models in them.</summary>
    /// <param name="program">Where the program of the agent that answers was found; null where none does, or it was not.</param>
    /// <param name="account">The key of the person's account with an agent that has no program, or of the other computer.</param>
    public IReadOnlyDictionary<string, string> In(IReadOnlyDictionary<string, string> settings, string? program = null, string? account = null)
    {
        var with = new Dictionary<string, string>(settings, StringComparer.Ordinal)
        {
            ["Speech__ModelPath"] = Find(Catalog.Hearing, Hearing) is { } hearing ? At(hearing.File) : Hearing,
            ["Speech__TurnModelPath"] = Turn == None ? "" : Find(Catalog.Turn, Turn) is { } turn ? At(turn.File) : Turn,
            ["Speech__SpeechModelPath"] = At(Catalog.Voice.File),
        };
        if (!Cardless && Part.SpeechCard is { } card)
            with["Speech__RuntimesFolder"] = Path.Combine(Folder, card.Into!.Folder);
        if (Cardless)
            with["Speech__UseGpu"] = "false";
        if (Remote is { } remote)
        {
            (with["Llm__Model"], with["Llm__Family"], with["Llm__Variant"]) = (remote.Model, remote.Family, remote.Variant);
            // Somebody else may talk to that server too.
            with["Llm__Scheduler__LastSlotAlone"] = "true";
            return with;
        }

        if (Agent is { } agent)
        {
            with["Harness__Outside__Vendor"] = agent.Id;
            if (agent.Program is null)
            {
                with["Harness__Outside__Key"] = account ?? "";
            }
            else if (program is null)
            {
                // No file has that name, so the harness says at once that it does not start. An adapter would look for the program for a while.
                with["Harness__Outside__Program"] = agent.Program.Name + " is not installed";
            }
            else if (agent.Adapter is { } adapter)
            {
                string At(string file) => Path.Combine([Folder, Part.Of(agent)!.Into!.Folder, .. file.Split('/')]);
                with["Harness__Outside__Program"] = At(Adapter.Node);
                with["Harness__Outside__Arguments__0"] = At(adapter.Script);
                with["Harness__Outside__Runtime"] = program;
            }
            else
            {
                with["Harness__Outside__Program"] = program;
            }

            foreach (var (id, value) in Set ?? new Dictionary<string, string>())
                with["Harness__Outside__Options__" + id] = value;
        }

        if (Known is { } set)
        {
            with["LLAMA_ARG_MODEL"] = At(set.Model);
            with["LLAMA_ARG_MMPROJ"] = At(set.Pictures);
            with["LLAMA_ARG_SPEC_TYPE"] = "draft-mtp";
            with["LLAMA_ARG_SPEC_DRAFT_MODEL"] = At(set.Draft);
            with["LLAMA_ARG_SPEC_DRAFT_CACHE_TYPE_K"] = with["LLAMA_ARG_SPEC_DRAFT_CACHE_TYPE_V"] = "q8_0";
            (with["Llm__Family"], with["Llm__Variant"]) = ("gemma4", set.Variant);
            foreach (var (key, value) in set.Settings)
                with[key] = value;
        }
        else
        {
            with["LLAMA_ARG_MODEL"] = Model;
            with["LLAMA_ARG_MMPROJ"] = PicturesOf(Model) ?? "";
            foreach (var draft in with.Keys.Where(k => k.StartsWith("LLAMA_ARG_SPEC_", StringComparison.Ordinal)).ToArray())
                with.Remove(draft);
            // A family has a prompt of its own for each size, and the file does not say which it is. An unknown one runs the harness's generic profile.
            (with["Llm__Family"], with["Llm__Variant"]) = Gguf.Architecture(Model) switch
            {
                "gemma4" => ("gemma4", "12b"),
                "qwen35" => ("qwen3.5", "9b"),
                _ => ("", ""),
            };
        }

        return with;
    }

    /// <summary>The file that reads pictures for a model of the person's own: it stands beside the model, which is how both are published.</summary>
    public static string? PicturesOf(string model) => Path.GetDirectoryName(model) is { } folder && Directory.Exists(folder)
        ? Directory.EnumerateFiles(folder, "*mmproj*.gguf").Order(StringComparer.OrdinalIgnoreCase).FirstOrDefault() : null;

    /// <summary>Why a file the person picked cannot be their language model; null when it can.</summary>
    public static string? Refused(string model) => Gguf.Architecture(model) switch
    {
        null => "This is not a GGUF model",
        Gguf.Pictures => "This file reads pictures for a model. Pick the model itself",
        var name when name.EndsWith("-assistant", StringComparison.Ordinal) => "This file drafts for a model. Pick the model itself",
        _ => PicturesOf(model) is null ? "Its picture reader (mmproj) has to stand beside it" : null,
    };

    /// <summary>
    /// Deletes what the app got into the folder: its own files by their names, and what it unpacked. Anything else in the folder is the person's and stays.
    /// </summary>
    public static void DeleteAll(string folder)
    {
        var here = new Selection(folder, "", "", None);
        RemoteFile[] files =
        [
            .. Catalog.Models.SelectMany(m => m.Files), .. Catalog.Hearing.Select(h => h.File), .. Catalog.Turn.Select(t => t.File), Catalog.Voice.File, .. Catalog.Finding.Select(f => f.File), .. Catalog.Engine, .. Catalog.PlainEngine, .. Catalog.Speech, .. Catalog.SpeechCard,
            .. Catalog.Online.SelectMany(a => a.Adapter?.Files ?? []),
        ];
        foreach (var file in files)
            Fetch.Delete(here.At(file));
        foreach (var unpacked in Catalog.Online.Select(Part.Of).Concat([Part.Engine, Part.Speech, Part.SpeechCard]).OfType<Part>().Select(p => Path.Combine(folder, p.Into!.Folder)).SelectMany(at => new[] { at, at + Fetch.Unfinished }))
            if (Directory.Exists(unpacked) && (Made(unpacked) || unpacked.EndsWith(Fetch.Unfinished, StringComparison.Ordinal)))
                Directory.Delete(unpacked, recursive: true);
        if (Directory.Exists(Path.Combine(folder, NextFolder)))
            Directory.Delete(Path.Combine(folder, NextFolder), recursive: true);
        foreach (var emptied in new[] { Path.Combine(folder, "models"), Path.Combine(folder, "voice-models"), Path.Combine(folder, "outside"), folder })
            if (Directory.Exists(emptied) && !Directory.EnumerateFileSystemEntries(emptied).Any())
                Directory.Delete(emptied);
    }
}

/// <summary>Where the archives of a part are unpacked to.</summary>
/// <param name="Folder">Within the folder of the <see cref="Selection"/>.</param>
/// <param name="Release">Which release they are of.</param>
/// <param name="Holds">A file in there by which it is known to be there.</param>
public sealed record Unpacked(string Folder, string Release, string Holds);

/// <summary>One thing to get, as the person sees it: a model with all its files, llama.cpp, what hears and speaks, or another company's agent.</summary>
/// <param name="Into">Set when its files are archives.</param>
public sealed record Part(string Id, string Name, IReadOnlyList<RemoteFile> Files, Unpacked? Into = null)
{
    public const string EngineId = "engine";

    /// <summary>Nothing runs without it, whatever is chosen.</summary>
    public bool Needed { get; init; }

    /// <summary>It is for a computer with a card a model can run on, or for one without; null for every one.</summary>
    public bool? Card { get; init; }

    public static Part Engine { get; } = new(EngineId, "NVIDIA support", Catalog.Engine, new(Selection.EngineFolder, Catalog.EngineRelease, OnThis.Program("llama-server"))) { Card = true };

    public static Part PlainEngine { get; } = new(EngineId, "llama.cpp", Catalog.PlainEngine, new(Selection.EngineFolder, Catalog.EngineRelease + " without a card", OnThis.Program("llama-server"))) { Card = false };

    /// <summary>The program that hears and speaks; null where it stands in the app's own folder.</summary>
    public static Part? Speech { get; } = Catalog.Speech is { Count: > 0 } files ? new("speech", "Speech", files, new("speech", Catalog.SpeechRelease, OnThis.Program("tks-voice"))) { Needed = true } : null;

    /// <summary>What has it hear on an NVIDIA card. It changes with Whisper alone, so it is a part of its own.</summary>
    public static Part? SpeechCard { get; } = Catalog.SpeechCard is { Count: > 0 } files ? new("speech-card", "NVIDIA support for speech", files, new("speech-card", Catalog.WhisperRelease, "runtimes/cuda/win-x64/whisper.dll")) { Needed = true, Card = true } : null;

    public static Part Of(ModelSet model) => new(model.Id, model.Name, model.Files);

    public static Part Of(SpeechModel model) => new(model.Id, model.Name, [model.File]);

    /// <summary>What joins an agent to the harness; null for one that needs nothing.</summary>
    public static Part? Of(OnlineAgent agent) => agent.Adapter is { } adapter ? new(agent.Id, agent.Name, adapter.Files, new(Path.Combine("outside", agent.Id), adapter.Release, Adapter.Node)) : null;

    /// <summary>Everything there is to get on this system.</summary>
    public static IReadOnlyList<Part> All { get; } =
    [
        .. new[] { Speech, SpeechCard, Engine, PlainEngine }.OfType<Part>(), .. Catalog.Hearing.Concat(Catalog.Turn).Append(Catalog.Voice).Concat(Catalog.Finding).Select(Of), .. Catalog.Models.Select(Of), .. Catalog.Online.Select(Of).OfType<Part>(),
    ];

    public long Bytes => Files.Sum(f => f.Bytes);
}
