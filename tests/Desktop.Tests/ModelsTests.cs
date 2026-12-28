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
        var part = Part.Engine with { Files = [Offer("server.zip", Zip("llama-server.exe")), Offer("cuda.zip", Zip("cublas64_13.dll"))] };
        var watched = new Watched(_remote);
        Here.HasEngine.Should().BeFalse();

        watched.Downloads.Get([part], Here);
        await watched.Until(s => s is { Running: false, Parts.Count: 1 });

        watched.Downloads.Standing.Problem.Should().BeNull();
        Here.HasEngine.Should().BeTrue();
        Directory.GetFiles(Path.Combine(_folder, "llama.cpp")).Select(Path.GetFileName).Should().BeEquivalentTo("llama-server.exe", "cublas64_13.dll", "tks-release.txt");
        Here.Missing().Select(p => p.Id).Should().Equal("voice", "smart-turn", "whisper-small", "gemma-4-12b");

        // One the person put there is theirs, whatever release it is.
        File.Delete(Path.Combine(_folder, "llama.cpp", "tks-release.txt"));
        Here.HasEngine.Should().BeTrue();
    }

    private static byte[] Zip(string name)
    {
        var bytes = new MemoryStream();
        using (var zip = new ZipArchive(bytes, ZipArchiveMode.Create))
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
    public async Task Another_company_s_agent_answers_with_its_programs_and_no_language_model_is_needed()
    {
        var claude = Catalog.Online[0];
        var here = Here with { Online = claude.Id, Set = new Dictionary<string, string> { ["model"] = "opus", ["effort"] = "high" } };
        here.Missing().Select(p => p.Id).Should().Equal("voice", "smart-turn", "whisper-small", "engine", "claude-code");

        var watched = new Watched(_remote);
        watched.Downloads.Get([Part.Of(claude) with { Files = [Offer("claude.zip", Zip(claude.Program))] }], here);
        await watched.Until(s => s is { Running: false, Parts.Count: 1 });
        watched.Downloads.Standing.Problem.Should().BeNull();
        here.Has(claude).Should().BeTrue();
        here.Size(claude).Should().BeGreaterThan(0);
        File.WriteAllText(Path.Combine(_folder, "outside", claude.Id, "tks-release.txt"), "0.1");
        here.Has(claude).Should().BeFalse("an earlier release is got anew");

        var plan = StackPlan.For("app", "kept", "self", SettingsFile.Defaults, here, "key", "");
        plan.Programs.Select(p => p.Name).Should().Equal("harness", "front", "voice");
        (plan.Environment["Harness__Outside__Vendor"], plan.Environment["Harness__Outside__Options__model"], plan.Environment["Harness__Outside__Options__effort"]).Should().Be(("claude-code", "opus", "high"));
        plan.Environment["Harness__Outside__Program"].Should().Be(Path.Combine(_folder, "outside", claude.Id, claude.Program));
        StackPlan.For("app", "kept", "self", SettingsFile.Defaults, Here, "key", "").Environment.Keys.Should().NotContain(k => k.StartsWith("Harness__Outside"));

        var file = Path.Combine(_folder, "app.json");
        here.In(new Remembered()).With(claude.Id, new AgentKept(here.Set)).Write(file);
        Selection.Of(Remembered.Read(file), Card, "elsewhere").Should().BeEquivalentTo(here);
        File.Delete(file);
        File.WriteAllText(Path.Combine(_folder, "mine.txt"), "x");
        Selection.DeleteAll(_folder);
        Directory.Exists(Path.Combine(_folder, "outside")).Should().BeFalse();
    }

    [Fact]
    public async Task An_agent_of_several_files_is_put_together_and_its_programs_are_told_a_folder_of_the_app_s()
    {
        var codex = Catalog.Online.Single(a => a.Id == "codex");
        var here = Here with { Online = codex.Id };
        var watched = new Watched(_remote);
        watched.Downloads.Get([Part.Of(codex) with { Files = [Offer("codex-acp.tgz", Tgz("package/dist/index.js")), Offer("node.exe", "node"u8.ToArray()), Offer("codex.tgz", Tgz("package/vendor/x86_64-pc-windows-msvc/bin/codex.exe"))] }], here);
        await watched.Until(s => s is { Running: false, Parts.Count: 1 });

        watched.Downloads.Standing.Problem.Should().BeNull();
        here.Has(codex).Should().BeTrue();
        var environment = StackPlan.For("app", "kept", "self", SettingsFile.Defaults, here, "key", "").Environment;
        foreach (var file in new[] { "Harness__Outside__Program", "Harness__Outside__Runtime", "Harness__Outside__Arguments__0" })
            File.Exists(environment[file]).Should().BeTrue(environment[file]);
        environment["Harness__Outside__Home"].Should().Be(Path.Combine("kept", "homes", "codex"));
        Directory.GetFiles(Path.Combine(_folder, "outside")).Should().BeEmpty("what it was put together from is deleted");
        StackPlan.For("app", "kept", "self", SettingsFile.Defaults, Here with { Online = "claude-code" }, "key", "").Environment.Should().NotContainKeys("Harness__Outside__Home", "Harness__Outside__Arguments__0");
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
        ModelsTold Told(Selection chosen, Selection? next = null, (string, bool)? entering = null, OutsideTold? outside = null) =>
            ModelsTold.Of(false, Card, chosen, next, null, DownloadStanding.None, 5, 0, entering, outside);

        Told(Here).Online[0].State.Should().Be("absent");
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
        var now = new DateTimeOffset(2026, 12, 28, 18, 0, 0, TimeSpan.FromHours(1));

        Cannot.Of(Here, null, now).Should().BeNull();
        Cannot.Of(with, null, now).Should().BeNull();
        Cannot.Of(with, new OutsideTold("ready"), now).Should().BeNull();
        var signedOut = Cannot.Of(with, new OutsideTold("signed-out"), now)!;
        signedOut.Words.Should().Be("Claude Code is not signed in");
        signedOut.Acts.Should().Equal(new PageAct("signIn", "Sign in"), new PageAct("settings", "Settings"));
        Cannot.Of(with, new OutsideTold("spent", now.AddHours(3).ToUniversalTime()), now)!.Words.Should().Be("Claude Code has nothing left to use until 21:00");
        Cannot.Of(with, new OutsideTold("spent", now.AddDays(3)), now)!.Words.Should().Be("Claude Code has nothing left to use until Thursday 18:00");

        var own = Own("mine.gguf", "gemma4");
        Cannot.Of(with with { Model = own }, new OutsideTold("unreachable"), now)!.Acts.Should().Equal(new PageAct("local", "Use mine"));
    }

    [Fact]
    public void Only_what_the_app_got_is_deleted_with_it()
    {
        foreach (var file in new[] { Here.At(Catalog.Models[0].Model), Here.At(Catalog.Models[1].Model) + ".part", Here.At(Catalog.Voice.File), Path.Combine(_folder, "models", "mine.gguf"), Path.Combine(_folder, "llama.cpp", "llama-server.exe") })
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, "x");
        }

        Selection.DeleteAll(_folder);
        Directory.GetFiles(_folder, "*", SearchOption.AllDirectories).Select(Path.GetFileName).Should().BeEquivalentTo("mine.gguf", "llama-server.exe");
        Directory.Exists(Path.Combine(_folder, "voice-models")).Should().BeFalse();

        Selection.Name(Path.Combine(_folder, "llama.cpp"), "b1");
        Selection.DeleteAll(_folder);
        Directory.Exists(Path.Combine(_folder, "llama.cpp")).Should().BeFalse();
    }
}
