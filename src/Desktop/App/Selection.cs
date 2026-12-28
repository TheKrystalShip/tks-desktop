namespace TheKrystalShip.Desktop.App;

/// <summary>The models the app runs with, and the folder that holds what it gets by itself.</summary>
/// <param name="Folder">It has llama.cpp, <c>models</c> and <c>voice-models</c> in it.</param>
/// <param name="Model">One of <see cref="Catalog.Models"/> by its id, or the path of a file of the person's own.</param>
/// <param name="Hearing">The same of <see cref="Catalog.Hearing"/>.</param>
/// <param name="Turn">The same of <see cref="Catalog.Turn"/>, or <see cref="None"/>.</param>
public sealed record Selection(string Folder, string Model, string Hearing, string Turn)
{
    /// <summary>No model tells that the person has finished: their pause alone does.</summary>
    public const string None = "none";

    /// <summary>The folder of llama.cpp, within <see cref="Folder"/>.</summary>
    public const string EngineFolder = "llama.cpp";

    /// <summary>The release of llama.cpp the app put there itself. A folder without this file is the person's own, and stays as it is.</summary>
    private const string ReleaseFile = "tks-release.txt";

    /// <summary>What was chosen, and what is recommended where nothing was.</summary>
    public static Selection Of(Remembered chosen, GraphicsCard? card, string folder) => new(
        chosen.Folder ?? folder, chosen.Model ?? (Catalog.For(card) ?? Catalog.Models[0]).Id, chosen.Hearing ?? Catalog.Hearing[0].Id, chosen.Turn ?? Catalog.Turn[0].Id);

    public Remembered In(Remembered remembered) => remembered with { Folder = Folder, Model = Model, Hearing = Hearing, Turn = Turn };

    public string At(RemoteFile file) => Path.Combine(Folder, file.Folder, file.Name);

    /// <summary>Whether a file is there whole. It was held against its digest as it was got, and its size says that it was.</summary>
    public bool Has(RemoteFile file) => new FileInfo(At(file)) is { Exists: true } there && there.Length == file.Bytes;

    public bool Has(ModelSet model) => model.Files.All(Has);

    /// <summary>llama.cpp's server, as the app is tried with it or as the person put it there.</summary>
    public bool HasEngine
    {
        get
        {
            var at = Path.Combine(Folder, EngineFolder);
            if (!File.Exists(Path.Combine(at, "llama-server.exe")))
                return false;
            var release = Path.Combine(at, ReleaseFile);
            return !File.Exists(release) || File.ReadAllText(release).Trim() == Catalog.EngineRelease;
        }
    }

    /// <summary>Says of a folder of llama.cpp which release the app put in it.</summary>
    public static void Name(string engine) => File.WriteAllText(Path.Combine(engine, ReleaseFile), Catalog.EngineRelease);

    /// <summary>Whether the folder of llama.cpp is one the app made.</summary>
    public static bool Made(string engine) => File.Exists(Path.Combine(engine, ReleaseFile));

    /// <summary>What is still to be got before this can run, the small parts first.</summary>
    public IReadOnlyList<Part> Missing()
    {
        var parts = new List<Part>();
        foreach (var speech in new[] { Catalog.Voice, Known(Catalog.Turn, Turn), Known(Catalog.Hearing, Hearing) })
            if (speech is not null && !Has(speech.File))
                parts.Add(Part.Of(speech));
        if (!HasEngine)
            parts.Add(Part.Engine);
        if (Set is { } set && !Has(set))
            parts.Add(Part.Of(set));
        return parts;
    }

    /// <summary>The language model as the app knows it; null for a file of the person's own.</summary>
    public ModelSet? Set => Catalog.Models.FirstOrDefault(m => m.Id == Model);

    /// <summary>A model of a list, by its id; null for a file of the person's own and for none.</summary>
    public static SpeechModel? Known(IReadOnlyList<SpeechModel> list, string id) => list.FirstOrDefault(m => m.Id == id);

    /// <summary>The settings with these models in them.</summary>
    public IReadOnlyDictionary<string, string> In(IReadOnlyDictionary<string, string> settings)
    {
        var with = new Dictionary<string, string>(settings, StringComparer.Ordinal)
        {
            ["Speech__ModelPath"] = Known(Catalog.Hearing, Hearing) is { } hearing ? At(hearing.File) : Hearing,
            ["Speech__TurnModelPath"] = Turn == None ? "" : Known(Catalog.Turn, Turn) is { } turn ? At(turn.File) : Turn,
            ["Speech__SpeechModelPath"] = At(Catalog.Voice.File),
        };
        if (Set is { } set)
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
    /// Deletes what the app got into the folder: its own files by their names, and llama.cpp where the app put it. Anything else in the folder is the person's and stays.
    /// </summary>
    public static void DeleteAll(string folder)
    {
        var here = new Selection(folder, "", "", None);
        RemoteFile[] files = [.. Catalog.Models.SelectMany(m => m.Files), .. Catalog.Hearing.Select(h => h.File), .. Catalog.Turn.Select(t => t.File), Catalog.Voice.File, .. Catalog.Engine];
        foreach (var file in files)
            Fetch.Delete(here.At(file));
        foreach (var engine in new[] { Path.Combine(folder, EngineFolder), Path.Combine(folder, EngineFolder + Fetch.Unfinished) })
            if (Directory.Exists(engine) && (Made(engine) || engine.EndsWith(Fetch.Unfinished, StringComparison.Ordinal)))
                Directory.Delete(engine, recursive: true);
        foreach (var emptied in new[] { Path.Combine(folder, "models"), Path.Combine(folder, "voice-models"), folder })
            if (Directory.Exists(emptied) && !Directory.EnumerateFileSystemEntries(emptied).Any())
                Directory.Delete(emptied);
    }
}

/// <summary>One thing to get, as the person sees it: a model with all its files, or llama.cpp.</summary>
public sealed record Part(string Id, string Name, IReadOnlyList<RemoteFile> Files)
{
    public const string EngineId = "engine";

    public static Part Engine { get; } = new(EngineId, "NVIDIA support", Catalog.Engine);

    public static Part Of(ModelSet model) => new(model.Id, model.Name, model.Files);

    public static Part Of(SpeechModel model) => new(model.Id, model.Name, [model.File]);

    public long Bytes => Files.Sum(f => f.Bytes);
}
