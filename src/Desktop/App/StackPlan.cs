using System.Globalization;

namespace TheKrystalShip.Desktop.App;

/// <summary>A program the app runs: its file, what it is started with, and the name its log goes by.</summary>
public sealed record StackProgram(string Name, string File, string Arguments = "")
{
    /// <summary>What of the shared environment it is not given: every variable that begins so. Null for nothing.</summary>
    public string? Without { get; init; }

    /// <summary>Variables of its own.</summary>
    public IReadOnlyDictionary<string, string> Own { get; init; } = new Dictionary<string, string>();

    /// <summary>It runs only when it is named, and not with the others.</summary>
    public bool OnlyNamed { get; init; }
}

/// <summary>Everything the app starts, which is no model server while another company's agent or another computer answers, and the environment they share. The programs stand in the app's own folder, llama.cpp and on Windows what hears and speaks in the one of the <see cref="Selection"/>.</summary>
public sealed record StackPlan(IReadOnlyList<StackProgram> Programs, IReadOnlyDictionary<string, string> Environment)
{
    /// <summary>Where the front answers, which is the voice page's own address.</summary>
    public const string Front = "http://127.0.0.1:8083";

    /// <summary>The programs' names.</summary>
    public const string ModelServerName = "model-server", HarnessName = "harness", FrontName = "front", VoiceName = "voice";

    /// <summary>The two that hold the model a person's files are found with: on the processor for as long as the app runs, and on the card while everything is indexed.</summary>
    public const string FilesName = "files", FilesCardName = "files-card";

    // Both answer there, one after the other, so the harness need not know which it is.
    private const int FilesPort = 8084;

    /// <summary>Where the harness answers to this computer.</summary>
    public const string HarnessAddress = "http://127.0.0.1:8082";

    private const string PortVariable = "LLAMA_ARG_PORT";

    /// <summary>Where the model server answers, on the port the settings give it.</summary>
    public string ModelServer => Here(Environment);

    private static string Here(IReadOnlyDictionary<string, string> environment) => "http://127.0.0.1:" + environment[PortVariable];

    /// <summary>Whether the programs of an environment wait for the model server of this computer.</summary>
    public static bool AsksHere(IReadOnlyDictionary<string, string> environment) => !environment.ContainsKey("Harness__Outside__Vendor") && environment["Llm__Endpoint"] == Here(environment);

    /// <summary>The argument that makes this program the agent the harness starts, and not the app.</summary>
    public const string AgentRole = "agent";

    /// <summary>The argument with which the app deletes what it got into the folder of the models, and ends: its uninstaller's, when the person wants them gone.</summary>
    public const string RemoveRole = "remove-models";

    /// <summary>The argument with which the app writes into a file what a release says of itself, of the setup program that is named, and ends: the build's.</summary>
    public const string ReleaseRole = "release";

    /// <summary>Where the model server's key is kept.</summary>
    public static string KeyFile(string kept) => Path.Combine(kept, "model-server.key");

    /// <summary>Where the key of the other computer is kept.</summary>
    public static string RemoteKeyFile(string kept) => Path.Combine(kept, "homes", OtherComputer.Id, "key");

    /// <summary>Where an agent's programs keep what is theirs, the sign-in too: apart from what the person has of the same vendor elsewhere on this computer.</summary>
    public static string HomeOf(string kept, OnlineAgent agent) => Path.Combine(kept, "homes", agent.Id);

    // The model server's flags that are no setting: those of tks-assistant's deploy/model-server/tks-model-server.service.
    private const string ModelFlags =
        "--jinja -r \"</s>\" -ngl 999 --cache-type-k q8_0 --cache-type-v q8_0 --flash-attn on -b 2048 -ub 1280 "
        + "--spec-draft-n-ubatch 512 --cache-ram 0 --ctx-checkpoints 0 --context-shift --keep 4 --no-ui";

    /// <param name="folder">The app's folder.</param>
    /// <param name="kept">The folder of what the app writes.</param>
    /// <param name="self">The app's own file, which is the agent's too.</param>
    /// <param name="settings">What <see cref="SettingsFile"/> read.</param>
    /// <param name="models">The models, which win over the settings.</param>
    /// <param name="key">The model server's key, which <see cref="KeyFile"/> holds: any page open in a browser on this computer could use a server without one.</param>
    /// <param name="path">What this process has in the variable by which libraries are found (<see cref="OnThis.Libraries"/>).</param>
    /// <param name="program">Where the program of the agent that answers was found.</param>
    /// <param name="account">The key of the person's account with an agent that has no program, or of the other computer.</param>
    public static StackPlan For(string folder, string kept, string self, IReadOnlyDictionary<string, string> settings, Selection models, string key, string path, string? program = null, string? account = null)
    {
        string At(params string[] parts) => Path.Combine([folder, .. parts]);
        var engine = Path.Combine(models.Folder, Selection.EngineFolder);
        var environment = new Dictionary<string, string>(models.In(settings, program, account), StringComparer.Ordinal)
        {
            // Whisper's CUDA build loads the libraries that stand beside llama.cpp's server.
            [OnThis.Libraries] = engine + Path.PathSeparator + path,
            ["LLAMA_ARG_API_KEY_FILE"] = KeyFile(kept),
            ["Llm__LlamaCpp__ApiKey"] = key,
            ["Speech__SocketPath"] = Path.Combine(kept, "run", "voice.sock"),
            ["Assistant__Agents__desktop__Name"] = "This computer",
            ["Assistant__Agents__desktop__Command"] = self,
            ["Assistant__Agents__desktop__Arguments__0"] = AgentRole,
            // The app's bubble is there all the time, so the agent draws none of its own.
            ["Assistant__Agents__desktop__Environment__" + DesktopSettings.BubbleVariable] = "off",
            // What the person asked to be done at a time or once something is over is done then. A look at what is waited for costs no model, so it is had often.
            ["Harness__Monitor__Acts"] = "true",
            ["Harness__Monitor__MaximumPoll"] = "00:00:15",
            // Nobody sees its list here, and it costs two rounds of the model where a task has one step.
            ["Harness__Tools__Defaults__todowrite"] = "false",
            // One model and one screen: a second assistant would only wait for the first.
            ["Harness__Tools__Defaults__subagent"] = "false",
            // A line that was saved changes what the next request begins with: it is read before the person speaks again.
            ["Llm__Scheduler__WarmConversations"] = "true",
            // The folders given to it are the person's own (App/PersonFolders.cs).
            ["Harness__PersonFiles"] = "true",
            ["Harness__PersonFilesAtOnce"] = FilesTold.AtOnce(models.FindingBytes).ToString(CultureInfo.InvariantCulture),
            ["Harness__KnowledgeMatchFloor"] = models.Match.ToString(CultureInfo.InvariantCulture),
            ["Front__PageDirectory"] = At("voice-page"),
            ["Front__Agents__desktop__Origin"] = Front,
        };
        if (models.Agent is { HomeVariables.Count: > 0 } agent)
            environment["Harness__Outside__Home"] = HomeOf(kept, agent);
        // One setting says where the model server is, to it and to the harness.
        environment["Llm__Endpoint"] = Here(environment);
        if (models.Remote is { } remote)
            (environment["Llm__Endpoint"], environment["Llm__LlamaCpp__ApiKey"]) = (remote.Address, account ?? "");
        IReadOnlyList<StackProgram> files = [];
        if (models.HasFinding)
        {
            // The harness knows a model by the name of its file, and one it does not know by the width of its vectors.
            var name = Path.GetFileNameWithoutExtension(models.FindingFile);
            environment["Llm__Embedding__Endpoint"] = $"http://127.0.0.1:{FilesPort}";
            environment["Llm__Embedding__Model"] = name;
            environment["Llm__Embedding__Width"] = (Gguf.Embeds(models.FindingFile) ?? 0).ToString(CultureInfo.InvariantCulture);
            environment["Llm__Embedding__ApiKey"] = key;
            environment["Llm__Embedding__TimeoutSeconds"] = "60";
            // A step holds the longest passage there is whole.
            var flags = $"--embeddings --host 127.0.0.1 --port {FilesPort} --alias \"{name}\" -m \"{models.FindingFile}\" --api-key-file \"{KeyFile(kept)}\" -c 8192 -b 8192 -ub 8192 --no-ui";
            var threads = Math.Clamp(System.Environment.ProcessorCount / 2, 1, 8);
            var server = Path.Combine(engine, OnThis.Program("llama-server"));
            files =
            [
                new(FilesName, server, $"{flags} -ngl 0 --device none -t {threads}") { Without = "LLAMA_ARG_", Own = new Dictionary<string, string> { ["CUDA_VISIBLE_DEVICES"] = "-1" } },
                new(FilesCardName, server, $"{flags} -ngl 999") { Without = "LLAMA_ARG_", OnlyNamed = true },
            ];
        }

        return new StackPlan(
            [
                .. models.Local ? [new StackProgram(ModelServerName, Path.Combine(engine, OnThis.Program("llama-server")), ModelFlags)] : Array.Empty<StackProgram>(),
                new(HarnessName, At("harness", OnThis.Program("tks-assistant"))),
                new(FrontName, At("front", OnThis.Program("tks-assistant-front"))),
                new(VoiceName, Path.Combine(models.SpeechFolder ?? At("voice"), OnThis.Program("tks-voice"))),
                .. files,
            ],
            environment);
    }
}
