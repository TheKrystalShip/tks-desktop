namespace TheKrystalShip.Desktop.App;

/// <summary>A program the app runs: its file, what it is started with, and the name its log goes by.</summary>
public sealed record StackProgram(string Name, string File, string Arguments = "");

/// <summary>Everything the app starts, and the environment they share. All of it stands in the app's own folder.</summary>
public sealed record StackPlan(IReadOnlyList<StackProgram> Programs, IReadOnlyDictionary<string, string> Environment)
{
    /// <summary>Where the front answers, which is the voice page's own address.</summary>
    public const string Front = "http://127.0.0.1:8083";

    private const string PortVariable = "LLAMA_ARG_PORT";

    /// <summary>Where the model server answers, on the port the settings give it.</summary>
    public string ModelServer => "http://127.0.0.1:" + Environment[PortVariable];

    /// <summary>The argument that makes this program the agent the harness starts, and not the app.</summary>
    public const string AgentRole = "agent";

    // The model server's flags that are no setting: those of tks-assistant's deploy/model-server/tks-model-server.service.
    private const string ModelFlags =
        "--jinja -r \"</s>\" -ngl 999 --cache-type-k q8_0 --cache-type-v q8_0 --flash-attn on -b 2048 -ub 1280 "
        + "--spec-draft-n-ubatch 512 --cache-ram 0 --ctx-checkpoints 0 --context-shift --keep 4 --no-ui";

    /// <param name="folder">The app's folder.</param>
    /// <param name="self">The app's own file, which is the agent's too.</param>
    /// <param name="settings">What <see cref="SettingsFile"/> read.</param>
    /// <param name="keyFile">The file of the model server's key, and the key: any page open in a browser on this computer could use a server without one.</param>
    /// <param name="path">The search path this process has.</param>
    public static StackPlan For(string folder, string self, IReadOnlyDictionary<string, string> settings, (string File, string Key) keyFile, string path)
    {
        string At(params string[] parts) => Path.Combine([folder, .. parts]);
        var environment = new Dictionary<string, string>(settings, StringComparer.Ordinal)
        {
            // Whisper's CUDA build loads the libraries that stand beside llama.cpp's server.
            ["PATH"] = At("llama.cpp") + Path.PathSeparator + path,
            ["LLAMA_ARG_API_KEY_FILE"] = keyFile.File,
            ["Llm__LlamaCpp__ApiKey"] = keyFile.Key,
            ["Assistant__Agents__desktop__Name"] = "This computer",
            ["Assistant__Agents__desktop__Command"] = self,
            ["Assistant__Agents__desktop__Arguments__0"] = AgentRole,
            // The app's bubble is there all the time, so the agent draws none of its own.
            ["Assistant__Agents__desktop__Environment__" + DesktopSettings.BubbleVariable] = "off",
            // The agent refuses a turn nobody started, so it goes without the tool that starts them.
            ["Harness__Tools__Defaults__monitor"] = "false",
            ["Front__PageDirectory"] = At("voice-page"),
            ["Front__Agents__desktop__Origin"] = Front,
        };
        // One setting says where the model server is, to it and to the harness.
        environment.TryAdd(PortVariable, "8081");
        environment["Llm__Endpoint"] = "http://127.0.0.1:" + environment[PortVariable];
        return new StackPlan(
            [
                new("model-server", At("llama.cpp", "llama-server.exe"), ModelFlags),
                new("harness", At("harness", "tks-assistant.exe")),
                new("front", At("front", "tks-assistant-front.exe")),
                new("voice", At("voice", "tks-voice.exe")),
            ],
            environment);
    }
}
