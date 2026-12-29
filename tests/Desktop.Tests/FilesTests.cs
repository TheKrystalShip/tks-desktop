using System.Text;

using TheKrystalShip.Desktop.App;

namespace Desktop.Tests;

/// <summary>The folders the assistant searches: what the page is told of them, and what runs the model that finds files.</summary>
public sealed class FilesTests : IDisposable
{
    private const long Gemma = 309_855_456;

    private static readonly IReadOnlyList<(string, string)> Known = [("Documents", @"C:\Users\M\OneDrive\Documents"), ("Downloads", @"D:\Downloads"), ("Pictures", @"C:\Users\M\Pictures")];

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "files-" + Guid.NewGuid().ToString("N"));

    public FilesTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private static FilesTold Told(FoldersStanding? standing, Indexing? run = null, bool absent = false, int? getting = null, double? speed = null, bool stops = true, long bytes = Gemma) =>
        FilesTold.Of(standing, Known, run ?? new(), bytes, absent ? bytes : 0, getting, speed, stops);

    private static FoldersStanding Folders(int waiting = 0, int passages = 0, IndexStanding? index = null, params FolderStanding[] more) =>
        new([new("dir-1", @"C:\Users\M\OneDrive\Documents", 2140, 96), .. more], 2140, 1904, waiting, passages, [], index, Passages: 14_000);

    [Fact]
    public void A_folder_is_called_as_people_call_it_and_is_not_offered_again()
    {
        var told = Told(Folders(more: [new("dir-2", @"E:\Archive", Missing: true), new("dir-3", @"F:\")]));

        told.Folders[0].Should().BeEquivalentTo(new { Name = "Documents", Online = 96, Problem = (string?)null });
        told.Folders[1].Problem.Should().Be(@"E:\Archive is not there now");
        told.Near.Should().Equal("Downloads", "Pictures");
        Told(new([new("dir-1", @"C:\Users\M")])).Near.Should().Equal("Downloads");
        Told(new([])).Index.Should().BeNull();
        Told(null).Index.Should().BeNull();
    }

    [Theory]
    [InlineData(@"C:\Notes\Old", @"c:\notes", true)]
    [InlineData(@"C:\Notes", @"C:\Notes\", true)]
    [InlineData(@"C:\Notes2", @"C:\Notes", false)]
    [InlineData(@"E:\a", @"E:\", true)]
    public void A_folder_within_another_is_told(string path, string folder, bool within) => FilesTold.Within(path, folder).Should().Be(within);

    [Fact]
    public void The_index_goes_from_reading_through_the_button_to_done()
    {
        Told(Folders(more: new FolderStanding("dir-2", @"D:\x", New: true, Looked: 812, ToLook: 2140))).Index.Should().BeEquivalentTo(new { State = "reading", Files = 2140, Done = 812 });
        Told(Folders(1904, 14_000), absent: true).Index.Should().BeEquivalentTo(new { State = "waiting", Files = 1904, Minutes = 4, Download = 309, Stops = true, ByName = 236 });
        Told(Folders(1904, 14_000), absent: true, getting: 96).Index.Should().BeEquivalentTo(new { State = "getting", Download = 309, Got = 96 });
        Told(Folders(694, 5000), new Indexing(true, 1904)).Index.Should().BeEquivalentTo(new { State = "running", Files = 1904, Done = 1210, Minutes = 2 });
        Told(Folders(694, 5000, new(true, 14_000, 9000, 900)), new Indexing(true, 1904)).Index!.Minutes.Should().Be(9, "this run is slower than the last");
        Told(Folders(694, 5000), new Indexing(Problem: "no room"), speed: 100, stops: false).Index.Should().BeEquivalentTo(new { State = "waiting", Minutes = 1, Stops = false, Problem = "no room" });
        Told(Folders(3, 9)).Index.Should().BeEquivalentTo(new { State = "few", Files = 3 });
        Told(Folders()).Index.Should().BeEquivalentTo(new { State = "done", Files = 1904, ByName = 236, Match = 72 });
    }

    [Fact]
    public void With_a_model_that_is_still_to_be_got_everything_waits_whatever_another_one_did()
    {
        Told(Folders(), absent: true).Index.Should().BeEquivalentTo(new { State = "waiting", Files = 1904, Minutes = 4 });
        // Eight times the size: fewer passages at a time by itself, and a longer wait.
        (FilesTold.AtOnce(Gemma), FilesTold.AtOnce(Gemma * 8)).Should().Be((50, 6));
        Told(Folders(1904, 14_000), bytes: Gemma * 8).Index!.Minutes.Should().Be(32);
    }

    [Fact]
    public void Why_a_file_was_not_read_is_said_in_words()
    {
        var told = Told(Folders() with { Unread = [new("b.xlsx", "locked"), new("c.pdf", "large"), new("d.csv", "large"), new("e.docx", "damaged"), new("f.txt", "refused")] });

        told.Index!.Unread.Select(u => u.Why).Should().Equal("Needs a password", "Larger than 64 MB", "Larger than 4 MB", "Damaged", "The system did not open it");
    }

    // ---- the model that finds them ----------------------------------------------------------------

    private string Model(string name, params (string Key, object Value)[] says)
    {
        var at = Path.Combine(_folder, name);
        using var file = new BinaryWriter(File.Create(at));
        void Word(string text)
        {
            file.Write((ulong)Encoding.UTF8.GetByteCount(text));
            file.Write(Encoding.UTF8.GetBytes(text));
        }

        file.Write("GGUF"u8);
        file.Write(3u);
        file.Write(0ul);
        file.Write((ulong)says.Length);
        foreach (var (key, value) in says)
        {
            Word(key);
            switch (value)
            {
                case string text:
                    file.Write(8u);
                    Word(text);
                    break;
                case string[] list:
                    file.Write(9u);
                    file.Write(8u);
                    file.Write((ulong)list.Length);
                    Array.ForEach(list, Word);
                    break;
                default:
                    file.Write(4u);
                    file.Write(Convert.ToUInt32(value));
                    break;
            }
        }

        return at;
    }

    [Fact]
    public void An_embedding_model_says_how_wide_its_vectors_are_and_another_model_is_none()
    {
        var own = Model("own-q8_0.gguf", ("general.architecture", "bert"), ("general.tags", new[] { "a", "b" }), ("bert.embedding_length", 1024), ("bert.pooling_type", 2), ("tokenizer.ggml.model", "x"));
        var put = Model("put.gguf", ("general.architecture", "g"), ("g.embedding_length", 512), ("g.embedding_length_out", 768), ("g.pooling_type", 1));
        var chat = Model("chat.gguf", ("general.architecture", "gemma4"), ("gemma4.embedding_length", 3840));

        (Gguf.Embeds(own), Gguf.Embeds(put), Gguf.Embeds(chat)).Should().Be((1024, 768, 0));
        (Selection.RefusedFinding(own), Selection.RefusedFinding(chat)).Should().Be((null, "This is no embedding model"));
        File.WriteAllText(Path.Combine(_folder, "no.gguf"), "this file holds no model at all");
        Selection.RefusedFinding(Path.Combine(_folder, "no.gguf")).Should().Be("This is not a GGUF model");
    }

    [Fact]
    public void The_model_has_a_server_on_the_processor_and_one_on_the_card_that_runs_when_it_is_named()
    {
        Directory.CreateDirectory(Path.Combine(_folder, "llama.cpp"));
        File.WriteAllText(Path.Combine(_folder, "llama.cpp", OnThis.Program("llama-server")), "");
        var own = Model("own-q8_0.gguf", ("general.architecture", "bert"), ("bert.embedding_length", 1024), ("bert.pooling_type", 2));
        var chosen = new Selection(_folder, "gemma-4-12b", "whisper-small", "smart-turn") { Finding = own, Match = 0.6 };
        StackPlan Plan(Selection models) => StackPlan.For(_folder, "kept", "app.exe", SettingsFile.Defaults, models, "secret", "");

        var plan = Plan(chosen);
        var without = Plan(chosen with { Finding = "embeddinggemma-2" });

        plan.Programs.Where(p => p.Without is not null).Select(p => (p.Name, p.OnlyNamed)).Should().Equal(("files", false), ("files-card", true));
        plan.Programs.Single(p => p.Name == "files").Arguments.Should().Contain("--device none").And.Contain($"-m \"{own}\"").And.Contain("--alias \"own-q8_0\"");
        plan.Programs.Single(p => p.Name == "files").Own["CUDA_VISIBLE_DEVICES"].Should().Be("-1");
        (plan.Environment["Llm__Embedding__Model"], plan.Environment["Llm__Embedding__Width"], plan.Environment["Harness__KnowledgeMatchFloor"]).Should().Be(("own-q8_0", "1024", "0.6"));
        without.Programs.Should().NotContain(p => p.Name.StartsWith("files"));
        without.Environment.Should().NotContainKey("Llm__Embedding__Endpoint");
        without.Environment["Harness__PersonFiles"].Should().Be("true");
    }

    [Fact]
    public void What_the_person_chose_of_it_is_kept_by_the_model()
    {
        var kept = new Remembered(Finding: "bge-m3").WithMatch("bge-m3", 0.5);

        Selection.Of(kept, null, "x").Should().BeEquivalentTo(new { Finding = "bge-m3", Match = 0.5 });
        Selection.Of(kept with { Finding = null }, null, "x").Should().BeEquivalentTo(new { Finding = "embeddinggemma-2", Match = 0.72 });
    }
}
