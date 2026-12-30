namespace TheKrystalShip.Desktop.App;

/// <summary>A file the app gets by itself, named so that it can only be the one that was tried.</summary>
/// <param name="Folder">The folder of the shelf it stands in.</param>
/// <param name="Name">Its name there.</param>
/// <param name="Address">Where it is, at one fixed revision.</param>
public sealed record RemoteFile(string Folder, string Name, string Address, long Bytes, string Sha256)
{
    /// <summary>For an archive: what of it is taken, a file or a folder in it; null for all of it.</summary>
    public string? Take { get; init; }

    /// <summary>Where that stands in the folder the archive is unpacked to; null for the folder itself.</summary>
    public string? To { get; init; }
}

/// <summary>A language model with the files that belong to it: the one that reads pictures and the one that drafts.</summary>
/// <param name="Variant">The variant of Gemma 4 the harness knows it by.</param>
/// <param name="Card">The graphics memory a card has to have for it, in GB as cards are sold: what was measured, with the recogniser and Windows beside it.</param>
/// <param name="Memory">The free memory of the computer it needs, in GB, or none to speak of.</param>
/// <param name="Settings">What the model server needs for it alone.</param>
public sealed record ModelSet(
    string Id, string Name, string Variant, int Card, int Memory, RemoteFile Model, RemoteFile Pictures, RemoteFile Draft, IReadOnlyDictionary<string, string> Settings)
{
    public IReadOnlyList<RemoteFile> Files => [Model, Pictures, Draft];

    public long Bytes => Files.Sum(f => f.Bytes);
}

/// <summary>A model of the speech daemon's.</summary>
public sealed record SpeechModel(string Id, string Name, RemoteFile File);

/// <summary>
/// Another company's agent that answers in place of the language model, on the person's own account with it. Its program is installed by the person, from its maker, and keeps
/// itself up to date. The app looks for it, and gets only what joins it to the harness.
/// </summary>
/// <param name="Id">What the harness knows it by.</param>
/// <param name="Goes">Whom the person's words and pictures go to.</param>
/// <param name="Program">The maker's program; null for one that has none: the harness asks it directly, with a key the app gets as the person signs in (<see cref="RouterSignIn"/>).</param>
/// <param name="SignIn">What that is started with to sign the person in, in their browser. It ends with 0 once they are.</param>
/// <param name="SignedIn">The same to ask whether somebody is, which it ends with 0 for.</param>
/// <param name="Colour">The bubble's while it answers.</param>
public sealed record OnlineAgent(string Id, string Name, string Goes, MakersProgram? Program, string SignIn, string SignedIn, (byte R, byte G, byte B) Colour)
{
    /// <summary>What speaks the Agent Client Protocol for a program that does not speak it; null for one that does.</summary>
    public Adapter? Adapter { get; init; }

    /// <summary>
    /// The variables by which its program is told a folder of the app's for what it keeps, each with the place in that folder it is given, or nothing for the folder itself. None for one
    /// that is told what to leave alone in another way.
    /// </summary>
    public IReadOnlyDictionary<string, string> HomeVariables { get; init; } = new Dictionary<string, string>();

    /// <summary>What <see cref="SignedIn"/> writes when nobody is, for a program that ends with 0 all the same; null for one whose exit code says it.</summary>
    public string? Nobody { get; init; }

    /// <summary>How the address of its sign-in begins, for a program that writes it and leaves the browser to whoever started it; null for one that opens the browser itself.</summary>
    public string? SignInPage { get; init; }
}

/// <summary>A script and the Node that runs it, of the release that was tried.</summary>
/// <param name="Script">Within the folder they are unpacked to, as <see cref="Node"/> is.</param>
public sealed record Adapter(string Release, IReadOnlyList<RemoteFile> Files, string Script)
{
    public static string Node { get; } = OnThis.Program("node");
}

/// <summary>A program the person installs.</summary>
/// <param name="Name">Its file, without the ending.</param>
/// <param name="Page">Where its maker says how it is installed and updated; null where there is no installer to send the person to.</param>
/// <param name="Oldest">The oldest version that was tried, and none before the one its adapter asks for (<c>minimumClaudeCodeVersion</c>, <c>minimumCodexVersion</c> in the package.json). A newer one is taken as it is.</param>
/// <param name="Places">Where its installers put it, with variables of the system in them. It is looked for there first, and then in the search path.</param>
public sealed record MakersProgram(string Name, string? Page, Version Oldest, IReadOnlyList<string> Places);

/// <summary>Everything the app can get by itself. Each entry's place, size and digest are its publisher's.</summary>
public static class Catalog
{
    private const string Face = "https://huggingface.co/", Llama = "https://github.com/ggml-org/llama.cpp/releases/download/" + EngineRelease + "/";

    /// <summary>The release of llama.cpp the app is tried with.</summary>
    public const string EngineRelease = "b12359";

    /// <summary>The oldest NVIDIA driver that runs it.</summary>
    public const int EngineDriver = 580;

    /// <summary>llama.cpp's server for NVIDIA cards and the CUDA libraries beside it, which whisper loads too.</summary>
    public static IReadOnlyList<RemoteFile> Engine { get; } = OnThis.Windows ?
    [
        new("", "llama.cpp.zip", Llama + "llama-b12359-bin-win-cuda-13.5-x64.zip", 179_546_112, "1de9ca1ff408d6e348ea0007c6880ad2393311a02e7799bcde26dc16daef03dd"),
        new("", "cuda.zip", Llama + "cudart-llama-bin-win-cuda-13.5-x64.zip", 426_314_199, "c2bf4cc202bfbaaa7a0b75f5082457c3811326947bb216059b72839d844e9cba"),
    ] :
    [
        new("", "llama.cpp.tar.gz", Llama + "llama-b12359-bin-ubuntu-cuda-13.5-x64.tar.gz", 178_419_847, "9440f417615bed0e191acef03bff0249117d2be74335358265a6d28475a9baf0") { Take = LlamaFolder },
        new("", "cuda.tar.gz", Llama + "cudart-llama-b12359-bin-ubuntu-cuda-13.5-x64.tar.gz", 444_078_822, "976a9146bb8a487a6ea701224d7fb14b05e494ab3c8f5c1799ffc4e5805d640c") { Take = "cudart-llama-b12359-bin-ubuntu-cuda-13.5-x64" },
    ];

    /// <summary>The same server for a computer without a card, where it only finds files.</summary>
    public static IReadOnlyList<RemoteFile> PlainEngine { get; } =
    [
        OnThis.Windows
            ? new("", "llama.cpp.zip", Llama + "llama-b12359-bin-win-cpu-x64.zip", 25_097_509, "837c1655e87df3b66989f4be33a792a1399c785bf259038dc75c900096683e69")
            : new("", "llama.cpp.tar.gz", Llama + "llama-b12359-bin-ubuntu-x64.tar.gz", 23_311_084, "0bc1f091e8916102b6d8f2cf944233a620e90a0f856c72d0ce41150c65c2e72e") { Take = LlamaFolder },
    ];

    /// <summary>The release of the speech program the app is tried with, which <c>scripts/release-speech.sh</c> writes here with its size and digest.</summary>
    public const string SpeechRelease = "3.3.0";

    /// <summary>The program that hears and speaks, with what it needs but for a card. None on Linux, where it stands in the app's own folder.</summary>
    public static IReadOnlyList<RemoteFile> Speech { get; } = OnThis.Windows ?
    [
        new("", "speech.zip", $"https://github.com/TheKrystalShip/tks-desktop/releases/download/speech-v{SpeechRelease}/tks-speech-{SpeechRelease}-win-x64.zip", 121084335, "5a1548feced0fe82865c46bf070000802dd8d19970946c8e6c9ff9cb0974c34f"),
    ] : [];

    /// <summary>The release of Whisper.net the speech program is built with: its libraries are of the same one.</summary>
    public const string WhisperRelease = "1.9.6";

    /// <summary>What has whisper hear on an NVIDIA card, from the package it is published in. None on Linux, where it stands beside the program.</summary>
    public static IReadOnlyList<RemoteFile> SpeechCard { get; } = OnThis.Windows ?
    [
        new("", "whisper-cuda.zip", $"https://api.nuget.org/v3-flatcontainer/whisper.net.runtime.cuda.windows/{WhisperRelease}/whisper.net.runtime.cuda.windows.{WhisperRelease}.nupkg",
            153_525_238, "1d46cd378627820af12b3c702e6f1cf9064cfa83b10ef900fd39e639c1651fe0") { Take = "build/win-x64", To = "runtimes/cuda/win-x64" },
    ] : [];

    // The one folder in its archives for Linux.
    private const string LlamaFolder = "llama-" + EngineRelease;

    /// <summary>The language models, the one to recommend first.</summary>
    public static IReadOnlyList<ModelSet> Models { get; } =
    [
        new("gemma-4-12b", "Gemma 4 12B", "12b", Card: 12, Memory: 0,
            Google("12B", "29d097773436b69ff9feafd636ab4cf873786537", "gemma-4-12b-it-qat-q4_0.gguf", "gemma-4-12b-it-qat-q4_0.gguf", 6_975_879_296, "93567e57a8fe10b23569b9d9ec38cd005deedf71e29477c421a4b83f418a538b"),
            Google("12B", "29d097773436b69ff9feafd636ab4cf873786537", "mmproj-gemma-4-12b-it-qat-q4_0.gguf", "gemma-4-12b-it-qat-mmproj.gguf", 175_115_616, "cb018338a7538a9814d994bfe54644c71eb7ed54e31eae2f721e45fd3c260da7"),
            Draft("12B", "980b060c40a8539ac159e0501a3e0f66a6365af3", "mtp-gemma-4-12b-q8_0.gguf", 465_127_936, "f58dff98ecf17079c364b1205954ba85763a00ad076c5595040db0a828eaec1b"),
            new Dictionary<string, string>()),
        new("gemma-4-e4b", "Gemma 4 E4B", "e4b", Card: 8, Memory: 0,
            Google("E4B", "4b4a2c1d584be7264f87aac328a1bc739ce81b6c", "gemma-4-E4B_q4_0-it.gguf", "gemma-4-e4b-it-qat-q4_0.gguf", 5_154_941_280, "676c35070db6dbe52f93e9c864ee0fba4eddea94b9c875d9cb10daff453fbaee"),
            Google("E4B", "4b4a2c1d584be7264f87aac328a1bc739ce81b6c", "gemma-4-E4B-it-mmproj.gguf", "gemma-4-e4b-it-qat-mmproj.gguf", 991_552_256, "7498a37cb619e55f2fcf87eb931f56e99389ed6d432e4c5c66110694c0d65578"),
            Draft("E4B", "8c5a9e4fd5482e2be20fe0bf013b4c262a8f4265", "mtp-gemma-4-e4b-q8_0.gguf", 98_671_936, "c566f6885963c83a0d868f9656287ed5d4f12a2b8f0c86a20524f89a96169ed2"),
            new Dictionary<string, string>()),
        new("gemma-4-e2b", "Gemma 4 E2B", "e2b", Card: 6, Memory: 0,
            Google("E2B", "675cff42a74c774d6cb76f76d8eacb49b48c9b93", "gemma-4-E2B_q4_0-it.gguf", "gemma-4-e2b-it-qat-q4_0.gguf", 3_349_516_256, "fa401b55b07ee70a54c6dae3903c783a6e65064312529ea57175cb5f8dec6634"),
            Google("E2B", "675cff42a74c774d6cb76f76d8eacb49b48c9b93", "gemma-4-E2B-it-mmproj.gguf", "gemma-4-e2b-it-qat-mmproj.gguf", 986_833_664, "021059cce659fe7f9170d5599761d7bbaf644b798dab9503aca30dc43e6beb14"),
            Draft("E2B", "66a399f68ddd113b06dff02fca9523e55465d11d", "mtp-gemma-4-e2b-q8_0.gguf", 97_836_352, "6d1d359ac7a5411a046236a1a687f207ebad50475d484235b95946ef329360cc"),
            new Dictionary<string, string>()),
        // A mixture of experts: they stay in the computer's memory, with a cache of the most used on the card. The cache's size is measured for a card of 12 GB.
        new("gemma-4-26b", "Gemma 4 26B", "26b", Card: 12, Memory: 15,
            Google("26B-A4B", "d1c082be9cf3c8a514acf63b8761f4b41935842e", "gemma-4-26B_q4_0-it.gguf", "gemma-4-26b-it-qat-q4_0.gguf", 14_439_363_584, "3eca3b8f6d7baf218a7dd6bba5fb59a56ee25fe2d567b6f5f589b4f697eca51d"),
            Google("26B-A4B", "d1c082be9cf3c8a514acf63b8761f4b41935842e", "gemma-4-26B-it-mmproj.gguf", "gemma-4-26b-it-qat-mmproj.gguf", 1_194_828_160, "a359953a076b877db30c31dbbb4c6d93b4a6e017ee5db5784247e4d4c0dd4f3b"),
            Draft("26B-A4B", "7b92b5b28818151e8669af2e45e88d6086f490dd", "mtp-gemma-4-26b-q8_0.gguf", 461_785_600, "75f58e20c32281d1adc086c0569d53f147e8d81a7b8493cf4a73a028415f67af"),
            new Dictionary<string, string> { ["LLAMA_ARG_CPU_MOE"] = "1", ["LLAMA_ARG_MOE_CACHE_MIB"] = "3850", ["LLAMA_ARG_MOE_CACHE_CPU_SHARE"] = "0.95" }),
    ];

    /// <summary>What hears, the one to recommend first.</summary>
    public static IReadOnlyList<SpeechModel> Hearing { get; } =
    [
        new("whisper-small", "Whisper small", Whisper("ggml-small.en.bin", 487_614_201, "c6138d6d58ecc8322097e0f987c32f1be8bb0a18532a3f88f734d1bbf9c41e5d")),
        new("whisper-base", "Whisper base", Whisper("ggml-base.en.bin", 147_964_211, "a03779c86df3323075f5e796cb2ce5029f00ec8869eee3fdfb897afe36c6d002")),
        new("whisper-turbo", "Whisper large turbo", Whisper("ggml-large-v3-turbo-q5_0.bin", 574_041_195, "394221709cd5ad1f40c46e6031ca61bce88931e6e088c188294c6d5a55ffa7e2")),
    ];

    /// <summary>What to recommend for what hears. The small one takes four seconds for a sentence on a laptop's processor, and the base one a second.</summary>
    public static SpeechModel HearingFor(GraphicsCard? card) => Hearing[card is { Problem: null } ? 0 : 1];

    /// <summary>What tells that the person has finished, the one to recommend first.</summary>
    public static IReadOnlyList<SpeechModel> Turn { get; } =
    [
        new("smart-turn", "Smart Turn 3.2", new("voice-models", "smart-turn-v3.2-gpu.onnx",
            Face + "pipecat-ai/smart-turn-v3/resolve/f766f81d3cfdf7737ac64aad813d91bbfd56bf93/smart-turn-v3.2-gpu.onnx", 32_411_198, "ab8dc64b88713f90b571c15b714bd1330e6c883cad8763dacf65c9376dc539be")),
    ];

    /// <summary>What speaks.</summary>
    public static SpeechModel Voice { get; } = new("voice", "Voice", new("voice-models", "mesm-heart-v2g.onnx",
        Face + "mesmertech/mesm-tts/resolve/40a3b2aa25ac9f1eea64b7ecb1da39891590820e/onnx/heart/v2g.onnx", 2_320_277, "3194a5d447e4f34333f1764d3da4ffab546acee728d57539c887c5b6b4e8eb1a"));

    /// <summary>
    /// What a person's files are found with, by their meaning, the one to recommend first. The chosen one is got as the person indexes the first time.
    /// </summary>
    public static IReadOnlyList<SpeechModel> Finding { get; } =
    [
        new("embeddinggemma-2", "EmbeddingGemma 2", new("models", "embeddinggemma-2-Q8_0.gguf",
            Face + "ggml-org/embeddinggemma-2-GGUF/resolve/6ea3e3a309d12a4779cfda98b8c19800d2d5da71/embeddinggemma-2-Q8_0.gguf", 309_855_456, "2188ac1deca4b77dffefd603c2776a9d76d9d74ec01841392982ebb840b09135")),
        new("qwen3-embedding-0.6b", "Qwen3 Embedding 0.6B", new("models", "Qwen3-Embedding-0.6B-Q8_0.gguf",
            Face + "Qwen/Qwen3-Embedding-0.6B-GGUF/resolve/370f27d7550e0def9b39c1f16d3fbaa13aa67728/Qwen3-Embedding-0.6B-Q8_0.gguf", 639_150_592, "06507c7b42688469c4e7298b0a1e16deff06caf291cf0a5b278c308249c3e439")),
        new("bge-m3", "BGE-M3", new("models", "bge-m3-q8_0.gguf",
            Face + "ggml-org/bge-m3-Q8_0-GGUF/resolve/9eba04c5d75ba5a1595e45de734d36bef4e5cb98/bge-m3-q8_0.gguf", 634_553_760, "aa473d51f451a22f0fcf39ba3330c14bed38a385712b1113440f69df4047a173")),
        new("qwen3-embedding-4b", "Qwen3 Embedding 4B", new("models", "Qwen3-Embedding-4B-Q4_K_M.gguf",
            Face + "Qwen/Qwen3-Embedding-4B-GGUF/resolve/f4602530db1d980e16da9d7d3a70294cf5c190be/Qwen3-Embedding-4B-Q4_K_M.gguf", 2_496_703_776, "2b0cf8f17b4c723c27303015383c27ec4bf2d8314bb677d05e920dd70bb0f16b")),
    ];

    /// <summary>The agents that may answer in place of the language model.</summary>
    public static IReadOnlyList<OnlineAgent> Online { get; } =
    [
        new("claude-code", "Claude Code", "Anthropic",
            new("claude", "https://code.claude.com/docs/en/setup", new(2, 1, 327),
            OnThis.Windows ?
            [
                @"%USERPROFILE%\.local\bin\claude.exe", @"%APPDATA%\npm\node_modules\@anthropic-ai\claude-code\bin\claude.exe", @"%LOCALAPPDATA%\Microsoft\WinGet\Links\claude.exe",
            ] : ["%HOME%/.local/bin/claude"]),
            SignIn: "auth login", SignedIn: "auth status", (0xD7, 0x77, 0x57))
        {
            Adapter = new("0.120.1 on Node 26.15.1",
            [
                Node,
                Npm("@agentclientprotocol/claude-agent-acp", "0.120.1", 1_027_691, "5d583e2cb1828d1a3dc4d7790634fa5a32848d3935efb8fcd61c0624eda591fd"),
                Npm("@anthropic-ai/claude-agent-sdk", "0.3.355", 1_716_941, "0419b3880b0f8d21e85c49b691326581dd4aa95a19034843dc7fb2cde44f9fdd"),
                Npm("@agentclientprotocol/sdk", "2.16.0", 794_694, "650bbdc04ff4c335d41af64cd7110d41b975986ee171b0f2273634533ebef856"),
                Npm("zod", "4.6.7", 1_141_941, "84efd155bed93270286e793fc951be270b536cbd5b0eeb111f0fa3967201d698"),
                Npm("diff", "9.0.0", 152_500, "b898bf23c95594607576e25ddd4013f1d51ed0e862aaf0732815830c87b3b58f"),
            ],
            "node_modules/@agentclientprotocol/claude-agent-acp/dist/index.js"),
        },
        new("codex", "Codex", "OpenAI",
            new("codex", "https://learn.chatgpt.com/docs/codex/cli", new(0, 180, 0),
            OnThis.Windows ?
            [
                @"%LOCALAPPDATA%\Programs\OpenAI\Codex\bin\codex.exe",
                @"%APPDATA%\npm\node_modules\@openai\codex\node_modules\@openai\codex-win32-x64\vendor\x86_64-pc-windows-msvc\bin\codex.exe",
                @"%LOCALAPPDATA%\Microsoft\WinGet\Links\codex.exe",
            ] : ["%HOME%/.local/bin/codex"]),
            SignIn: "login", SignedIn: "login status", (0x7C, 0x6C, 0xF6))
        {
            Adapter = new("2.18.0 on Node 26.15.1",
                [Node, Npm("@agentclientprotocol/codex-acp", "2.18.0", 483_396, "f48fb195c509ddff3e9f881470bb96398f9decf449a87cb02f92567110aceb13")],
                "node_modules/@agentclientprotocol/codex-acp/dist/index.js"),
            HomeVariables = new Dictionary<string, string> { ["CODEX_HOME"] = "" },
        },
        new("antigravity", "Antigravity", "Google",
            new("agy", "https://antigravity.google/docs/getting-started/?tab=cli", new(1, 6, 2), OnThis.Windows ? [@"%LOCALAPPDATA%\agy\bin\agy.exe"] : ["%HOME%/.local/bin/agy"]),
            SignIn: "login", SignedIn: "login --status", (0x31, 0x86, 0xFF))
        {
            HomeVariables = new Dictionary<string, string> { ["HOME"] = "", ["USERPROFILE"] = "" },
        },
        new("opencode", "OpenCode", "OpenCode and the model's maker",
            new("opencode", null, new(2, 4, 4), OnThis.Windows ? [@"%USERPROFILE%\.opencode\bin\opencode.exe", @"%APPDATA%\npm\node_modules\@opencode\cli\bin\opencode.exe"] : ["%HOME%/.opencode/bin/opencode"]),
            SignIn: "auth login opencode --method device --standalone", SignedIn: "auth list --standalone", (0x4B, 0x4B, 0x4B))
        {
            Nobody = "No authenticated integrations",
            SignInPage = "https://opencode.ai/",
            // As the harness gives them (Vendors/OpenCode.cs there). Its data stays the person's own: what they connected to it is there.
            HomeVariables = new Dictionary<string, string>
            {
                ["XDG_CONFIG_HOME"] = ".config", ["XDG_STATE_HOME"] = @".local\state", ["XDG_CACHE_HOME"] = ".cache",
            },
        },
        new("openrouter", "OpenRouter", "OpenRouter and the model's maker", Program: null, SignIn: "", SignedIn: "", (0xC8, 0xFF, 0x00)),
    ];

    /// <summary>The model to recommend for a card; null when the card is none the app runs on, or holds none of them.</summary>
    public static ModelSet? For(GraphicsCard? card) => card is { Problem: null } ? Models.FirstOrDefault(m => m.Memory == 0 && card.Holds(m)) : null;

    // What runs the adapters: of its archive the program alone.
    private static RemoteFile Node => OnThis.Windows
        ? new("outside", "node.zip", "https://nodejs.org/dist/v26.15.1/node-v26.15.1-win-x64.zip", 41_382_715, "d2547f11d5f9b9d227c73ae32ce7c47ea9acfdf1fe77421268909c5e0c37de1e")
        {
            Take = "node-v26.15.1-win-x64/node.exe",
            To = Adapter.Node,
        }
        : new("outside", "node.tar.gz", "https://nodejs.org/dist/v26.15.1/node-v26.15.1-linux-x64.tar.gz", 64_168_271, "1866b4e5a0116e006cdffd40c32980429760613406df18fa5e8900efd0a662cd")
        {
            Take = "node-v26.15.1-linux-x64/bin/node",
            To = Adapter.Node,
        };

    private static RemoteFile Npm(string package, string version, long bytes, string sha256)
    {
        var file = package[(package.IndexOf('/') + 1)..];
        return new("outside", $"{file}-{version}.tgz", $"https://registry.npmjs.org/{package}/-/{file}-{version}.tgz", bytes, sha256) { Take = "package", To = "node_modules/" + package };
    }

    private static RemoteFile Google(string size, string revision, string there, string name, long bytes, string sha256) =>
        new("models", name, $"{Face}google/gemma-4-{size}-it-qat-q4_0-gguf/resolve/{revision}/{there}", bytes, sha256);

    // Google publishes no draft head for llama.cpp; this one is a conversion of its own.
    private static RemoteFile Draft(string size, string revision, string name, long bytes, string sha256) =>
        new("models", name, $"{Face}unsloth/gemma-4-{size}-it-qat-GGUF/resolve/{revision}/MTP/mtp-gemma-4-{size}-it-Q8_0.gguf", bytes, sha256);

    private static RemoteFile Whisper(string name, long bytes, string sha256) =>
        new("voice-models", name, $"{Face}ggerganov/whisper.cpp/resolve/5359861c739e955e79d9a303bcbc70fb988958b1/{name}", bytes, sha256);
}

/// <summary>The computer's graphics card.</summary>
/// <param name="Bytes">Its own memory.</param>
/// <param name="Nvidia">Whether it is one of NVIDIA's.</param>
/// <param name="Driver">The version of NVIDIA's driver, its first part; 0 when it is not known.</param>
public sealed record GraphicsCard(string Name, long Bytes, bool Nvidia, int Driver)
{
    /// <summary>Its memory in GB, as cards are sold.</summary>
    public int Gigabytes => (int)Math.Round(Bytes / (double)(1L << 30));

    /// <summary>Why the app cannot run on it; null when it can.</summary>
    public string? Problem =>
        !Nvidia ? "An NVIDIA card is needed"
        : Driver is > 0 and < Catalog.EngineDriver ? $"NVIDIA driver {Catalog.EngineDriver} or newer is needed, this is {Driver}"
        : Gigabytes < Catalog.Models.Min(m => m.Card) ? $"{Catalog.Models.Min(m => m.Card)} GB of graphics memory are needed"
        : null;

    public bool Holds(ModelSet model) => Gigabytes >= model.Card;
}
