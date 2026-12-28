namespace TheKrystalShip.Desktop.App;

/// <summary>A file the app gets by itself, named so that it can only be the one that was tried.</summary>
/// <param name="Folder">The folder of the shelf it stands in.</param>
/// <param name="Name">Its name there.</param>
/// <param name="Address">Where it is, at one fixed revision.</param>
public sealed record RemoteFile(string Folder, string Name, string Address, long Bytes, string Sha256);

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

/// <summary>Another company's agent that answers in place of the language model, on the person's own account with it.</summary>
/// <param name="Id">What the harness knows it by.</param>
/// <param name="Goes">Whom the person's words and pictures go to.</param>
/// <param name="Release">The release of it the app is tried with.</param>
/// <param name="Files">What it is made of. A <c>.zip</c> is unpacked into its folder, a <c>.tgz</c> into a folder of its own name there, and any other file stands there as it is.</param>
/// <param name="Program">What speaks the Agent Client Protocol for it, within its folder.</param>
/// <param name="Runtime">The vendor's own program, the same way.</param>
/// <param name="SignIn">What <paramref name="Runtime"/> is started with to sign the person in, in their browser. It ends with 0 once they are.</param>
/// <param name="SignedIn">The same to ask whether somebody is, which it ends with 0 for.</param>
/// <param name="Colour">The bubble's while it answers.</param>
public sealed record OnlineAgent(
    string Id, string Name, string Goes, string Release, IReadOnlyList<RemoteFile> Files, string Program, string Runtime, string SignIn, string SignedIn, (byte R, byte G, byte B) Colour)
{
    /// <summary>A script <see cref="Program"/> runs, within its folder; null for a program that needs none.</summary>
    public string? Script { get; init; }

    /// <summary>The variables by which its programs are told a folder of the app's for what they keep. None for one that is told what to leave alone in another way.</summary>
    public IReadOnlyList<string> HomeVariables { get; init; } = [];
}

/// <summary>Everything the app can get by itself. Each entry's place, size and digest are its publisher's.</summary>
public static class Catalog
{
    private const string Face = "https://huggingface.co/", Llama = "https://github.com/ggml-org/llama.cpp/releases/download/" + EngineRelease + "/";

    /// <summary>The release of llama.cpp the app is tried with.</summary>
    public const string EngineRelease = "b12359";

    /// <summary>The oldest NVIDIA driver that runs it.</summary>
    public const int EngineDriver = 580;

    /// <summary>llama.cpp's server for NVIDIA cards and the CUDA libraries beside it, which whisper loads too.</summary>
    public static IReadOnlyList<RemoteFile> Engine { get; } =
    [
        new("", "llama.cpp.zip", Llama + "llama-b12359-bin-win-cuda-13.5-x64.zip", 179_546_112, "1de9ca1ff408d6e348ea0007c6880ad2393311a02e7799bcde26dc16daef03dd"),
        new("", "cuda.zip", Llama + "cudart-llama-bin-win-cuda-13.5-x64.zip", 426_314_199, "c2bf4cc202bfbaaa7a0b75f5082457c3811326947bb216059b72839d844e9cba"),
    ];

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

    /// <summary>What tells that the person has finished, the one to recommend first.</summary>
    public static IReadOnlyList<SpeechModel> Turn { get; } =
    [
        new("smart-turn", "Smart Turn 3.2", new("voice-models", "smart-turn-v3.2-gpu.onnx",
            Face + "pipecat-ai/smart-turn-v3/resolve/f766f81d3cfdf7737ac64aad813d91bbfd56bf93/smart-turn-v3.2-gpu.onnx", 32_411_198, "ab8dc64b88713f90b571c15b714bd1330e6c883cad8763dacf65c9376dc539be")),
    ];

    /// <summary>What speaks.</summary>
    public static SpeechModel Voice { get; } = new("voice", "Voice", new("voice-models", "mesm-heart-v2g.onnx",
        Face + "mesmertech/mesm-tts/resolve/40a3b2aa25ac9f1eea64b7ecb1da39891590820e/onnx/heart/v2g.onnx", 2_320_277, "3194a5d447e4f34333f1764d3da4ffab546acee728d57539c887c5b6b4e8eb1a"));

    /// <summary>The agents that may answer in place of the language model.</summary>
    public static IReadOnlyList<OnlineAgent> Online { get; } =
    [
        new("claude-code", "Claude Code", "Anthropic", "0.120.1",
            [Outside("claude-code.zip", "https://github.com/agentclientprotocol/claude-agent-acp/releases/download/v0.120.1/claude-agent-acp-windows-x64.zip",
                253_990_082, "feb1396b8a1d9db2b535350752d8f5529fd6f2da94f3d5b719b9f4b9e2522f6f")],
            "claude-agent-acp.exe", "claude.exe", SignIn: "auth login", SignedIn: "auth status", (0xD7, 0x77, 0x57)),
        // Its adapter is a script, which comes with no program to run it.
        new("codex", "Codex", "OpenAI", "2.18.0, 0.180.0",
            [
                Outside("codex-acp.tgz", "https://registry.npmjs.org/@agentclientprotocol/codex-acp/-/codex-acp-2.18.0.tgz", 483_396, "f48fb195c509ddff3e9f881470bb96398f9decf449a87cb02f92567110aceb13"),
                Outside("node.exe", "https://nodejs.org/dist/v26.15.1/win-x64/node.exe", 100_523_336, "b1ace379282a421fdd144e7b4b6870bec23daba268f8919e3405b307d7c5500e"),
                Outside("codex.tgz", "https://registry.npmjs.org/@openai/codex/-/codex-0.180.0-win32-x64.tgz", 173_135_347, "a268036769577a16341c3adfa83671ad659d18e955f8293ef803ef8ada7774ed"),
            ],
            "node.exe", "codex/package/vendor/x86_64-pc-windows-msvc/bin/codex.exe", SignIn: "login", SignedIn: "login status", (0x7C, 0x6C, 0xF6))
        {
            Script = "codex-acp/package/dist/index.js",
            HomeVariables = ["CODEX_HOME"],
        },
        new("antigravity", "Antigravity", "Google", "1.6.2",
            [Outside("antigravity.exe", "https://storage.googleapis.com/antigravity-public/antigravity-cli/1.6.2-5702762789470208/windows-x64/cli_windows_x64.exe",
                332_987_400, "3f01a04dff7563f0d88090016de55a3efcbc30fce91b129b0e74565474eb1054")],
            "antigravity.exe", "antigravity.exe", SignIn: "login", SignedIn: "login --status", (0x31, 0x86, 0xFF))
        {
            HomeVariables = ["HOME", "USERPROFILE"],
        },
    ];

    /// <summary>The model to recommend for a card; null when the card is none the app runs on, or holds none of them.</summary>
    public static ModelSet? For(GraphicsCard? card) => card is { Problem: null } ? Models.FirstOrDefault(m => m.Memory == 0 && card.Holds(m)) : null;

    private static RemoteFile Outside(string name, string address, long bytes, string sha256) => new("outside", name, address, bytes, sha256);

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
