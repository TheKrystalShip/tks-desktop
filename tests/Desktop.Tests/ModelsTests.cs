using System.Formats.Tar;
using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;

using TheKrystalShip.Desktop.App;

namespace Desktop.Tests;

/// <summary>What the app gets by itself, and what it runs with.</summary>
public sealed class ModelsTests : IDisposable
{
    private static readonly GraphicsCard Card = new("NVIDIA GeForce RTX 3060", 12L << 30, Nvidia: true, Driver: 581);

    private readonly string _folder = Directory.CreateTempSubdirectory("tks-desktop-models-").FullName;
    private readonly Remote _remote = new();

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    /// <summary>The other end: files by their address, a range where one is asked for, and an end of the connection where a test wants it.</summary>
    private sealed class Remote : HttpMessageHandler
    {
        public Dictionary<string, byte[]> Files { get; } = [];
        public List<long?> AskedFrom { get; } = [];
        public int? CutAfter { get; set; }
        public bool GoesOn { get; set; } = true;
        /// <summary>While it is there, an answer waits for it.</summary>
        public TaskCompletionSource? Held { get; set; }
        public TaskCompletionSource Asked { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var from = request.Headers.Range?.Ranges.Single().From;
            AskedFrom.Add(from);
            Asked.TrySetResult();
            if (Held is { } held)
                await held.Task.WaitAsync(cancellationToken);
            var whole = Files[request.RequestUri!.ToString()];
            var rest = from is { } at && GoesOn ? whole[(int)at..] : whole;
            var cut = CutAfter is { } most ? rest[..Math.Min(most, rest.Length)] : rest;
            return new HttpResponseMessage(from is not null && GoesOn ? HttpStatusCode.PartialContent : HttpStatusCode.OK) { Content = new StreamContent(new MemoryStream(cut)) };
        }
    }

    private RemoteFile Offer(string name, byte[] bytes, string? digest = null)
    {
        var file = new RemoteFile("models", name, "https://files.test/" + name, bytes.Length, digest ?? Convert.ToHexStringLower(SHA256.HashData(bytes)));
        _remote.Files[file.Address] = bytes;
        return file;
    }

    private static byte[] Some(int length) => [.. Enumerable.Range(0, length).Select(i => (byte)(i * 31))];

    // On Windows what hears and speaks is got as well.
    private static readonly string[] Speech = OnThis.Windows ? ["speech", "speech-card"] : [];

    private Selection Here => new(_folder, "gemma-4-12b", "whisper-small", "smart-turn");

    private Task GetAsync(RemoteFile file) => new Fetch(new HttpClient(_remote)).GetAsync(file, Here.At(file), _ => { }, CancellationToken.None);

    [Fact]
    public async Task A_file_that_was_cut_off_goes_on_from_where_it_was()
    {
        var file = Offer("a.gguf", Some(5000));
        _remote.CutAfter = 1200;
        await FluentActions.Awaiting(() => GetAsync(file)).Should().ThrowAsync<HttpRequestException>();
        Here.Has(file).Should().BeFalse();

        _remote.CutAfter = null;
        await GetAsync(file);

        Here.Has(file).Should().BeTrue();
        File.ReadAllBytes(Here.At(file)).Should().Equal(Some(5000));
        _remote.AskedFrom.Should().Equal(null, 1200);
    }

    [Fact]
    public async Task A_server_that_does_not_go_on_sends_the_file_again()
    {
        var file = Offer("a.gguf", Some(3000));
        _remote.CutAfter = 700;
        await FluentActions.Awaiting(() => GetAsync(file)).Should().ThrowAsync<HttpRequestException>();

        (_remote.CutAfter, _remote.GoesOn) = (null, false);
        await GetAsync(file);

        File.ReadAllBytes(Here.At(file)).Should().Equal(Some(3000));
    }

    [Fact]
    public async Task Another_file_than_the_one_that_was_meant_is_not_kept()
    {
        var file = Offer("a.gguf", Some(10), digest: new string('0', 64));

        await FluentActions.Awaiting(() => GetAsync(file)).Should().ThrowAsync<InvalidDataException>();

        Directory.GetFiles(_folder, "*", SearchOption.AllDirectories).Should().BeEmpty();
    }

    // Waits for the downloads to stand as the test wants, by their own telling.
    private sealed class Watched
    {
        private readonly Lock _gate = new();
        private readonly List<(Predicate<DownloadStanding> Is, TaskCompletionSource Then)> _waiting = [];

        public Watched(Remote remote) => Downloads = new Downloads(new Fetch(new HttpClient(remote)), Changed);

        public Downloads Downloads { get; }

        private void Changed()
        {
            lock (_gate)
                foreach (var one in _waiting.Where(w => w.Is(Downloads.Standing)).ToArray())
                {
                    _waiting.Remove(one);
                    one.Then.SetResult();
                }
        }

        public Task Until(Predicate<DownloadStanding> stands)
        {
            var then = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            lock (_gate)
                _waiting.Add((stands, then));
            Changed();
            return then.Task;
        }
    }

    [Fact]
    public async Task Parts_are_got_one_after_the_other_and_go_on_after_a_lost_connection()
    {
        Part first = new("one", "One", [Offer("1", Some(10))]), second = new("two", "Two", [Offer("2", Some(4000)), Offer("3", Some(20))]);
        var watched = new Watched(_remote);
        _remote.CutAfter = 1000;

        watched.Downloads.Get([first, second], Here);
        await watched.Until(s => s.Problem is not null);
        watched.Downloads.Standing.Should().BeEquivalentTo(new DownloadStanding([new("one", "One", 10, 10), new("two", "Two", 4020, 1000)], false, "No connection"));

        _remote.CutAfter = null;
        watched.Downloads.Resume();
        await watched.Until(s => !s.Running);

        watched.Downloads.Standing.Problem.Should().BeNull();
        watched.Downloads.Standing.Parts.Should().OnlyContain(p => p.Done);
        second.Files.Should().OnlyContain(f => Here.Has(f));
    }

    [Fact]
    public async Task A_part_that_is_given_up_leaves_nothing_behind_and_the_others_go_on()
    {
        Part first = new("one", "One", [Offer("1", Some(3000))]), second = new("two", "Two", [Offer("2", Some(50))]);
        var watched = new Watched(_remote);
        _remote.Held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        watched.Downloads.Get([first, second], Here);
        await _remote.Asked.Task;

        var given = watched.Downloads.GiveUpAsync("one");
        _remote.Held.SetResult();
        await given;
        await watched.Until(s => !s.Running);

        watched.Downloads.Standing.Parts.Should().Equal(new PartStanding("two", "Two", 50, 50));
        Directory.GetFiles(Path.Combine(_folder, "models")).Should().Equal(Here.At(second.Files[0]));
    }

    [Fact]
    public async Task Llama_cpp_stands_whole_in_its_folder_with_the_release_it_is()
    {
        var part = Part.Engine with { Files = [Offer("server.zip", Zip(OnThis.Program("llama-server"))), Offer("cuda.zip", Zip("cublas64_13.dll"))] };
        var watched = new Watched(_remote);
        Here.HasEngine.Should().BeFalse();

        watched.Downloads.Get([part], Here);
        await watched.Until(s => s is { Running: false, Parts.Count: 1 });

        watched.Downloads.Standing.Problem.Should().BeNull();
        Here.HasEngine.Should().BeTrue();
        Directory.GetFiles(Path.Combine(_folder, "llama.cpp")).Select(Path.GetFileName).Should().BeEquivalentTo(OnThis.Program("llama-server"), "cublas64_13.dll", "tks-release.txt");
        Here.Missing().Select(p => p.Id).Should().Equal(["voice", "smart-turn", "whisper-small", .. Speech, "gemma-4-12b"]);

        // One the person put there is theirs, whatever release it is.
        File.Delete(Path.Combine(_folder, "llama.cpp", "tks-release.txt"));
        Here.HasEngine.Should().BeTrue();
    }

    [Fact]
    public async Task What_is_taken_of_a_package_stands_where_it_is_looked_for_and_is_got_anew_with_another_release()
    {
        var card = new Part("card", "Card", [Offer("card.zip", Zip("build/win-x64/whisper.dll", "build/x.targets", "readme.md")) with { Take = "build/win-x64", To = "runtimes/cuda/win-x64" }],
            new("card", "1", "runtimes/cuda/win-x64/whisper.dll"));
        var watched = new Watched(_remote);
        Here.Has(card).Should().BeFalse();

        watched.Downloads.Get([card], Here);
        await watched.Until(s => s is { Running: false, Parts.Count: 1 });

        Here.Has(card).Should().BeTrue();
        Directory.GetFiles(Path.Combine(_folder, "card"), "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(_folder, f).Replace('\\', '/'))
            .Should().BeEquivalentTo("card/runtimes/cuda/win-x64/whisper.dll", "card/tks-release.txt");
        Here.Has(card with { Into = card.Into! with { Release = "2" } }).Should().BeFalse();
    }

    private static byte[] Zip(params string[] names)
    {
        var bytes = new MemoryStream();
        using (var zip = new ZipArchive(bytes, ZipArchiveMode.Create))
            foreach (var name in names)
                using (var entry = zip.CreateEntry(name).Open())
                    entry.Write("x"u8);
        return bytes.ToArray();
    }

    [Theory]
    [InlineData(24, "gemma-4-12b")]
    [InlineData(12, "gemma-4-12b")]
    [InlineData(8, "gemma-4-e4b")]
    [InlineData(6, "gemma-4-e2b")]
    [InlineData(4, null)]
    public void The_model_that_is_recommended_is_the_largest_the_card_holds(int gigabytes, string? model) =>
        Catalog.For(Card with { Bytes = (long)gigabytes << 30 })?.Id.Should().Be(model);

    [Fact]
    public void A_card_the_app_does_not_run_on_says_why()
    {
        Card.Problem.Should().BeNull();
        (Card with { Nvidia = false }).Problem.Should().Be("An NVIDIA card is needed");
        (Card with { Driver = 566 }).Problem.Should().Contain("580").And.Contain("566");
        (Card with { Bytes = 4L << 30 }).Problem.Should().Contain("6 GB");
        Catalog.For(Card with { Nvidia = false }).Should().BeNull();
    }

    [Fact]
    public void The_programs_run_with_the_files_of_what_was_chosen_over_the_settings()
    {
        var settings = SettingsFile.Read(["LLAMA_ARG_MODEL=other.gguf", "LLAMA_ARG_CTX_SIZE=65536"]);

        var with = (Here with { Model = "gemma-4-26b", Turn = Selection.None }).In(settings);

        with["LLAMA_ARG_MODEL"].Should().Be(Path.Combine(_folder, "models", "gemma-4-26b-it-qat-q4_0.gguf"));
        with["LLAMA_ARG_SPEC_DRAFT_MODEL"].Should().Be(Path.Combine(_folder, "models", "mtp-gemma-4-26b-q8_0.gguf"));
        (with["Llm__Family"], with["Llm__Variant"], with["LLAMA_ARG_CPU_MOE"], with["LLAMA_ARG_CTX_SIZE"], with["Speech__TurnModelPath"]).Should().Be(("gemma4", "26b", "1", "65536", ""));
        Here.In(settings).Should().NotContainKey("LLAMA_ARG_CPU_MOE");
    }

    [Fact]
    public void A_model_of_the_person_s_own_runs_with_the_picture_reader_beside_it_and_nothing_that_drafts()
    {
        var (model, pictures) = (Own("mine.gguf", "gemma4"), Own("mmproj-mine.gguf", "clip"));

        Selection.Refused(model).Should().BeNull();
        var with = (Here with { Model = model }).In(SettingsFile.Defaults);

        (with["LLAMA_ARG_MODEL"], with["LLAMA_ARG_MMPROJ"], with["Llm__Family"]).Should().Be((model, pictures, "gemma4"));
        with.Keys.Should().NotContain(k => k.StartsWith("LLAMA_ARG_SPEC_"));
        (Here with { Model = Own("strange.gguf", "llama") }).In(SettingsFile.Defaults)["Llm__Family"].Should().BeEmpty();
        Selection.Refused(pictures).Should().Contain("reads pictures");
        Selection.Refused(Own("draft.gguf", "gemma4-assistant")).Should().Contain("drafts");

        File.Delete(pictures);
        Selection.Refused(model).Should().Contain("mmproj");
        File.WriteAllText(pictures, "not one");
        Selection.Refused(pictures).Should().Contain("not a GGUF");
    }

    private string Own(string name, string architecture)
    {
        var at = Path.Combine(_folder, name);
        using var file = new BinaryWriter(File.Create(at), Encoding.UTF8);
        file.Write("GGUF"u8);
        file.Write(3u);
        file.Write(0ul);
        file.Write(1ul);
        Word("general.architecture");
        file.Write(8u);
        Word(architecture);
        return at;

        void Word(string text)
        {
            file.Write((ulong)text.Length);
            file.Write(Encoding.UTF8.GetBytes(text));
        }
    }

    [Fact]
    public void What_is_chosen_is_kept_and_what_is_not_is_recommended()
    {
        var file = Path.Combine(_folder, "app.json");
        Selection.Of(new Remembered(), Card with { Bytes = 8L << 30 }, _folder).Should().Be(Here with { Model = "gemma-4-e4b" });

        (Here with { Model = "gemma-4-e2b" }).In(new Remembered(SpeechRate: 90)).Write(file);

        Selection.Of(Remembered.Read(file), Card, "elsewhere").Should().Be(Here with { Model = "gemma-4-e2b" });
        Remembered.Read(file).SpeechRate.Should().Be(90);
    }

    [Fact]
    public void The_page_is_told_what_each_model_is_at()
    {
        var download = new DownloadStanding([new PartStanding("gemma-4-e4b", "Gemma 4 E4B", 100, 40)], true, null);

        var told = ModelsTold.Of(false, Card, Here, null, ("gemma-4-e2b", "Did not start"), download, 5, 8_000_000_000);

        told.List.Select(m => (m.Id, m.State, m.Got)).Should().Equal(("gemma-4-12b", "used", 0), ("gemma-4-e4b", "getting", 40), ("gemma-4-e2b", "absent", 0), ("gemma-4-26b", "absent", 0));
        told.List[0].Recommended.Should().BeTrue();
        told.List[2].Failed.Should().Be("Did not start");
        told.List[3].Unfit.Should().Be("Needs 15 GB of free memory");
        told.Turn.Select(m => m.Id).Should().Equal("smart-turn", "none");

        var changing = ModelsTold.Of(false, Card, Here, Here with { Model = "gemma-4-e2b" }, null, DownloadStanding.None, 5, 0);
        changing.List.Select(m => m.State).Should().Equal("absent", "absent", "loading", "absent");
        changing.Hearing[0].State.Should().Be("used");
    }

    [Fact]
    public async Task Another_company_s_agent_answers_with_its_maker_s_program_and_what_joins_it_and_no_language_model_is_needed()
    {
        var claude = Catalog.Online[0];
        var here = Here with { Online = claude.Id, Set = new Dictionary<string, string> { ["model"] = "opus", ["effort"] = "high" } };
        here.Missing().Select(p => p.Id).Should().Equal(["voice", "smart-turn", "whisper-small", .. Speech, "engine", "claude-code"]);

        var watched = new Watched(_remote);
        var (node, script) = (Offer("node.zip", Zip("node-v1/node.exe", "node-v1/npm.cmd")) with { Take = "node-v1/node.exe", To = Adapter.Node },
            Offer("acp.tgz", Tgz("package/dist/index.js")) with { Take = "package", To = "node_modules/@agentclientprotocol/claude-agent-acp" });
        watched.Downloads.Get([Part.Of(claude)! with { Files = [node, script] }], here);
        await watched.Until(s => s is { Running: false, Parts.Count: 1 });
        watched.Downloads.Standing.Problem.Should().BeNull();
        here.Has(claude).Should().BeTrue();
        here.Size(claude).Should().BeGreaterThan(0);
        Directory.GetFiles(_folder, "npm.cmd", SearchOption.AllDirectories).Should().BeEmpty("of Node its program alone is taken");

        var plan = StackPlan.For("app", "kept", "self", SettingsFile.Defaults, here, "key", "", @"C:\claude.exe");
        plan.Programs.Select(p => p.Name).Should().Equal("harness", "front", "voice");
        File.Exists(plan.Environment["Harness__Outside__Program"]).Should().BeTrue();
        File.Exists(plan.Environment["Harness__Outside__Arguments__0"]).Should().BeTrue();
        (plan.Environment["Harness__Outside__Vendor"], plan.Environment["Harness__Outside__Runtime"], plan.Environment["Harness__Outside__Options__model"], plan.Environment["Harness__Outside__Options__effort"])
            .Should().Be(("claude-code", @"C:\claude.exe", "opus", "high"));
        plan.Environment.Should().NotContainKey("Harness__Outside__Home");
        StackPlan.For("app", "kept", "self", SettingsFile.Defaults, Here, "key", "").Environment.Keys.Should().NotContain(k => k.StartsWith("Harness__Outside"));
        File.WriteAllText(Path.Combine(_folder, "outside", claude.Id, "tks-release.txt"), "0.1");
        here.Has(claude).Should().BeFalse("an earlier release is got anew");

        var file = Path.Combine(_folder, "app.json");
        here.In(new Remembered()).With(claude.Id, new AgentKept(here.Set)).Write(file);
        Selection.Of(Remembered.Read(file), Card, "elsewhere").Should().BeEquivalentTo(here);
        Selection.DeleteAll(_folder);
        Directory.Exists(Path.Combine(_folder, "outside")).Should().BeFalse();
    }

    [Fact]
    public void An_agent_whose_program_speaks_for_itself_needs_nothing_of_the_app_s_but_a_folder()
    {
        var agent = Catalog.Online.Single(a => a.Id == "antigravity");
        var here = Here with { Online = agent.Id };

        here.Has(agent).Should().BeTrue();
        here.Missing().Select(p => p.Id).Should().Equal(["voice", "smart-turn", "whisper-small", .. Speech, "engine"]);
        var environment = StackPlan.For("app", "kept", "self", SettingsFile.Defaults, here, "key", "", @"C:\agy.exe").Environment;
        (environment["Harness__Outside__Program"], environment["Harness__Outside__Home"]).Should().Be((@"C:\agy.exe", Path.Combine("kept", "homes", "antigravity")));
        environment.Should().NotContainKey("Harness__Outside__Arguments__0");
        StackPlan.For("app", "kept", "self", SettingsFile.Defaults, Here with { Online = "codex" }, "key", "").Environment["Harness__Outside__Program"].Should().Be("codex is not installed", "nothing is started, and it is said at once");
    }

    [Fact]
    public void The_address_of_a_sign_in_is_taken_from_what_the_program_writes_and_from_its_maker_s_own_site_alone()
    {
        var begins = Catalog.Online.Single(a => a.Id == "opencode").SignInPage!;

        Installed.PageIn("●  https://opencode.ai/console/device?user_code=AB-1&client_id=opencode-cli\u001b[0m", begins).Should().Be("https://opencode.ai/console/device?user_code=AB-1&client_id=opencode-cli");
        Installed.PageIn("https://opencode.ai.example.com/device", begins).Should().BeNull();
        Installed.PageIn("Waiting for authorization...", begins).Should().BeNull();
    }

    [Fact]
    public void One_without_a_program_is_asked_with_the_key_of_the_account()
    {
        var here = Here with { Online = "openrouter", Set = new Dictionary<string, string> { ["model"] = "a/b:free" } };
        var agent = here.Agent!;

        (here.Has(agent), Installed.Needless.Problem(agent.Program)).Should().Be((true, null));
        var environment = StackPlan.For("app", "kept", "self", SettingsFile.Defaults, here, "key", "", account: "sk-1").Environment;
        (environment["Harness__Outside__Vendor"], environment["Harness__Outside__Key"], environment["Harness__Outside__Options__model"]).Should().Be(("openrouter", "sk-1", "a/b:free"));
        environment.Keys.Should().NotContain("Harness__Outside__Program").And.NotContain("Harness__Outside__Home");
        StackPlan.For("app", "kept", "self", SettingsFile.Defaults, Here with { Online = "opencode" }, "key", "", @"C:\opencode.exe").Environment["Harness__Outside__Home"].Should().Be(Path.Combine("kept", "homes", "opencode"));
    }

    [Fact]
    public void A_maker_s_program_is_looked_for_where_its_installers_put_it_and_then_in_the_search_path()
    {
        var codex = Catalog.Online.Single(a => a.Id == "codex").Program! with { Places = [@"%LOCALAPPDATA%\Programs\OpenAI\Codex\bin\codex.exe"] };
        string? Find(string path, params string[] there) => Installed.Find(codex, p => p.Replace("%LOCALAPPDATA%", @"C:\local"), path, there.Contains, windows: true);

        Find(@"D:\tools", @"C:\local\Programs\OpenAI\Codex\bin\codex.exe", @"D:\tools\codex.exe").Should().Be(@"C:\local\Programs\OpenAI\Codex\bin\codex.exe");
        Find(@"E:\none;D:\tools\;", @"D:\tools\codex.exe").Should().Be(@"D:\tools\codex.exe");
        Find(@"E:\none").Should().BeNull();
        Installed.Find(codex with { Places = ["%HOME%/.local/bin/codex"] }, p => p.Replace("%HOME%", "/home/m"), "/usr/local/bin/:/usr/bin", new[] { "/usr/bin/codex" }.Contains, windows: false).Should().Be("/usr/bin/codex");

        Installed.Not.Problem(codex).Should().Be("Not installed");
        new Installed("x", Installed.VersionIn("codex-cli 0.150.2")).Problem(codex).Should().Be("Version 0.150.2 is too old, 0.180.0 is needed");
        new Installed("x", Installed.VersionIn("codex-cli 1.2.0")).Problem(codex).Should().BeNull("a newer one is taken as it is");
        new Installed("x", Installed.VersionIn("who knows")).Problem(codex).Should().BeNull();
    }

    [Theory]
    [InlineData(".zip")]
    [InlineData(".tgz")]
    public void An_archive_that_names_a_place_outside_its_folder_is_not_unpacked(string ending)
    {
        var from = Path.Combine(_folder, "bad" + ending);
        File.WriteAllBytes(from, ending == ".zip" ? Zip("package/../../out.txt") : Tgz("package/../../out.txt"));

        FluentActions.Invoking(() => Archive.Unpack(from, new RemoteFile("", "bad" + ending, "", 0, "") { Take = "package" }, Path.Combine(_folder, "in"))).Should().Throw<InvalidDataException>();
        File.Exists(Path.Combine(_folder, "out.txt")).Should().BeFalse();
    }

    private static byte[] Tgz(string name)
    {
        var bytes = new MemoryStream();
        using (var packed = new GZipStream(bytes, CompressionLevel.Fastest, leaveOpen: true))
        using (var tar = new TarWriter(packed))
            tar.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, name) { DataStream = new MemoryStream("x"u8.ToArray()) });
        return bytes.ToArray();
    }

    [Fact]
    public void The_page_is_told_who_answers_and_where_the_way_to_them_stands()
    {
        var with = Here with { Online = "claude-code" };
        var found = Installed.Not;
        ModelsTold Told(Selection chosen, Selection? next = null, (string, bool)? entering = null, OutsideTold? outside = null) =>
            ModelsTold.Of(false, Card, chosen, next, null, DownloadStanding.None, 5, 0, entering, outside, installed: _ => found);

        Told(Here).Online.Select(a => (a.State, a.Installed)).Should().Equal(("missing", false), ("missing", false), ("missing", false), ("missing", false), ("here", true));
        found = new Installed("there", null);
        Told(Here).Online.Select(a => a.State).Should().Equal("absent", "absent", "here", "here", "here");
        Told(Here, entering: ("claude-code", true)).Online[0].State.Should().Be("signing");
        var going = Told(Here, with);
        (going.List[0].State, going.Online[0].State).Should().Be(("absent", "loading"));
        var answers = Told(with, outside: new OutsideTold("ready", Account: "Claude Max"));
        (answers.List[0].State, answers.Online[0].State, answers.Online[0].Standing!.Account).Should().Be(("absent", "used", "Claude Max"));
        answers.Model.Should().Be("gemma-4-12b", "it is what is gone back to");
        var back = Told(with, Here);
        (back.List[0].State, back.Online[0].State).Should().Be(("loading", "absent"));
    }

    [Fact]
    public void What_an_agent_lets_be_set_is_shown_as_it_says_and_as_it_was_kept_while_it_does_not_answer()
    {
        OutsideOptionTold Model(string value) => new("model", "Model", value, "model", [new("a", "A"), new("b", "B")]);
        var kept = new AgentKept(new Dictionary<string, string> { ["model"] = "b", ["gone"] = "x" }, [Model("a"), new("quick", "Quick", "false")]);
        OnlineTold Told(Selection chosen, OutsideTold? outside = null) =>
            ModelsTold.Of(false, Card, chosen, null, null, DownloadStanding.None, 5, 0, outside: outside, kept: _ => kept).Online[0];

        Told(Here).Options.Select(o => o.Id + "=" + o.Value).Should().Equal("model=b", "quick=false");
        var answers = Told(Here with { Online = "claude-code" }, new OutsideTold("ready", Options: [Model("a")]));
        answers.Options.Select(o => o.Id + "=" + o.Value).Should().Equal("model=a");
        answers.Standing!.Options.Should().BeNull("they are told once");
        answers.Look.Colour.Should().Equal(0xD7, 0x77, 0x57);
    }

    [Fact]
    public void Why_an_agent_cannot_answer_is_said_with_what_can_be_done_about_it()
    {
        var with = Here with { Online = "claude-code" };
        var there = new Installed("there", null);
        var now = new DateTimeOffset(2026, 12, 28, 18, 0, 0, TimeSpan.FromHours(1));

        Cannot.Of(Here, there, null, now).Should().BeNull();
        Cannot.Of(with, there, null, now).Should().BeNull();
        Cannot.Of(with, there, new OutsideTold("ready"), now).Should().BeNull();
        var signedOut = Cannot.Of(with, there, new OutsideTold("signed-out"), now)!;
        signedOut.Words.Should().Be("Claude Code is not signed in");
        signedOut.Acts.Should().Equal(new PageAct("signIn", "Sign in"), new PageAct("settings", "Settings"));
        Cannot.Of(with, there, new OutsideTold("spent", now.AddHours(3).ToUniversalTime()), now)!.Words.Should().Be("Claude Code has nothing left to use until 21:00");
        Cannot.Of(with, there, new OutsideTold("spent", now.AddDays(3)), now)!.Words.Should().Be("Claude Code has nothing left to use until Thursday 18:00");

        Cannot.Of(with, there, new OutsideTold("refused"), now)!.Words.Should().Be("Claude Code does not work, the logs say more");
        var gone = Cannot.Of(with, Installed.Not, new OutsideTold("down"), now)!;
        (gone.Words, gone.Acts[0]).Should().Be(("Claude Code is not installed", new PageAct("install", "Install")));

        var open = Here with { Online = "opencode" };
        Cannot.Of(open, there, new OutsideTold("no-models"), now)!.Should().BeEquivalentTo(new Cannot("Your OpenCode account has no models", [new("settings", "Settings")]));
        Cannot.Of(open, Installed.Not, null, now)!.Acts.Should().Equal([new PageAct("settings", "Settings")], "its maker has no installer to send anybody to");

        var router = Here with { Online = "openrouter" };
        PageAct[] another = [new("models", "Another model"), new("settings", "Settings")];
        OutsideOptionTold[] model = [new("model", "Model", "g", "model", [new("g", "Google: Gemma 4 31B", 0, 0)])];
        Cannot? Router(OutsideTold told) => Cannot.Of(router, Installed.Needless, told, now);
        Router(new("ready")).Should().BeNull();
        Router(new("busy", Options: model))!.Should().BeEquivalentTo(new Cannot("Gemma 4 31B is overloaded", another));
        Router(new("spent", now.AddHours(3), Lacks: "free-requests"))!.Should().BeEquivalentTo(new Cannot("No free requests left until 21:00", another));
        Router(new("spent", Lacks: "credits"))!.Should().BeEquivalentTo(new Cannot("OpenRouter has no credits left", another));
        Router(new("signed-out"))!.Acts[0].Id.Should().Be("signIn");

        var own = Own("mine.gguf", "gemma4");
        Cannot.Of(with with { Model = own }, there, new OutsideTold("unreachable"), now)!.Acts.Should().Equal(new PageAct("local", "Use mine"));
    }

    [Fact]
    public void Only_what_the_app_got_is_deleted_with_it()
    {
        foreach (var file in new[] { Here.At(Catalog.Models[0].Model), Here.At(Catalog.Models[1].Model) + ".part", Here.At(Catalog.Voice.File), Path.Combine(_folder, "models", "mine.gguf"), Path.Combine(_folder, "llama.cpp", OnThis.Program("llama-server")) })
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, "x");
        }

        Selection.DeleteAll(_folder);
        Directory.GetFiles(_folder, "*", SearchOption.AllDirectories).Select(Path.GetFileName).Should().BeEquivalentTo("mine.gguf", OnThis.Program("llama-server"));
        Directory.Exists(Path.Combine(_folder, "voice-models")).Should().BeFalse();

        Selection.Name(Path.Combine(_folder, "llama.cpp"), "b1");
        Selection.DeleteAll(_folder);
        Directory.Exists(Path.Combine(_folder, "llama.cpp")).Should().BeFalse();
    }
}
