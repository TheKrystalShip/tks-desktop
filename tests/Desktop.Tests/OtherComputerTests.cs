using System.Net;
using System.Text;

using TheKrystalShip.Desktop.App;

namespace Desktop.Tests;

public sealed class OtherComputerTests
{
    private const string Address = "http://model.test:8080";

    private static readonly GraphicsCard Card = new("NVIDIA GeForce RTX 3060", 12L << 30, Nvidia: true, Driver: 590);

    private static readonly Selection Here = new("models", "gemma-4-12b", "whisper-small", "smart-turn");

    private static readonly OtherComputer There = new(Address, "gemma4-12b", "gemma4", "12b");

    /// <summary>A server that answers by path, and notes what it was asked and with which key.</summary>
    private sealed class Server(Func<string, (HttpStatusCode Status, string Body)> answers) : HttpMessageHandler
    {
        public List<string> Asked { get; } = [];
        public string? Key { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Asked.Add(request.RequestUri!.PathAndQuery);
            Key = request.Headers.Authorization?.Parameter;
            var (status, body) = answers(request.RequestUri.AbsolutePath);
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
        }
    }

    private const string Several = """
        {"data":[{"id":"gemma4-e4b","status":{"value":"unloaded"},"architecture":{"input_modalities":["text","image"]}},
                 {"id":"gemma4-12b","status":{"value":"loaded"},"architecture":{"input_modalities":["text","image"]}},
                 {"id":"words","status":{"value":"unloaded"},"architecture":{"input_modalities":["text"]}}],"object":"list"}
        """;

    private static string Props(int context = 34816, bool sees = true, string file = "/models/gemma-4-12b-it.gguf") =>
        $$"""{"default_generation_settings":{"n_ctx":{{context}}},"model_path":"{{file}}","modalities":{"vision":{{(sees ? "true" : "false")}}},"chat_template":"x"}""";

    private static Server Answering(string models, string props) => new(path => (HttpStatusCode.OK, path == "/models" ? models : props));

    private static Task<ServerFound> AskAsync(HttpMessageHandler server, string? key = "secret", string? model = null) =>
        ServerFound.AskAsync(new HttpClient(server), Address, key, model, CancellationToken.None);

    [Theory]
    [InlineData("192.168.1.20:8080", "http://192.168.1.20:8080")]
    [InlineData(" https://model.test/ ", "https://model.test")]
    [InlineData("http://model.test:8080/v1", Address)]
    [InlineData("https://model.test/llama/v1/", "https://model.test/llama")]
    [InlineData("hotrod", "http://hotrod")]
    [InlineData("ftp://model.test", null)]
    [InlineData("http://", null)]
    [InlineData("two words", null)]
    public void An_address_is_taken_as_it_is_meant(string typed, string? address) => OtherComputer.AddressOf(typed).Should().Be(address);

    [Fact]
    public async Task The_model_that_is_loaded_is_found_with_what_the_harness_calls_it()
    {
        var server = Answering(Several, Props());

        var found = await AskAsync(server);

        found.Computer.Should().Be(There);
        found.Models.Should().Equal(new ServedModel("gemma4-e4b", false), new("gemma4-12b", true), new("words", false));
        server.Asked.Should().Equal("/models", "/props?model=gemma4-12b");
        server.Key.Should().Be("secret");
    }

    [Fact]
    public async Task A_model_that_is_not_loaded_is_not_asked_about_since_that_would_load_it()
    {
        var server = Answering(Several, Props());

        (await AskAsync(server, model: "gemma4-e4b")).Computer.Should().Be(new OtherComputer(Address, "gemma4-e4b", "gemma4", "e4b"));
        (await AskAsync(server, model: "words")).ModelProblem.Should().Be("Cannot see the screen");
        server.Asked.Should().Equal("/models", "/models");
    }

    [Fact]
    public async Task A_server_of_one_model_says_the_rest_of_it_itself()
    {
        const string one = """{"data":[{"id":"some.gguf"}]}""";

        (await AskAsync(Answering(one, Props()))).Computer.Should().Be(new OtherComputer(Address, "some.gguf", "gemma4", "12b"));
        (await AskAsync(Answering(one, Props(file: "/m/other.gguf")))).Computer.Should().Be(new OtherComputer(Address, "some.gguf"));
        (await AskAsync(Answering(one, Props(sees: false)))).Should().BeEquivalentTo(new ServerFound(Model: "some.gguf", Models: [new("some.gguf", true)], ModelProblem: "Cannot see the screen"));
        (await AskAsync(Answering(one, Props(context: 4096)))).ModelProblem.Should().Be("Its context of 4,096 tokens is too small");
    }

    [Fact]
    public async Task What_is_wrong_is_said_of_what_has_to_change()
    {
        static Server Always(HttpStatusCode status, string body = "{}") => new(_ => (status, body));

        (await AskAsync(Always(HttpStatusCode.Unauthorized))).KeyProblem.Should().Be("This key is not accepted");
        (await AskAsync(Always(HttpStatusCode.Unauthorized), key: null)).KeyProblem.Should().Be("It asks for a key");
        (await AskAsync(Always(HttpStatusCode.ServiceUnavailable))).ModelProblem.Should().Be("It is still loading");
        (await AskAsync(Always(HttpStatusCode.NotFound))).AddressProblem.Should().Be("This is no llama.cpp server");
        (await AskAsync(Always(HttpStatusCode.OK, "<html>"))).AddressProblem.Should().Be("This is no llama.cpp server");
        (await AskAsync(new Server(_ => throw new HttpRequestException("refused")))).AddressProblem.Should().Be("Nobody answers at this address");
    }

    [Fact]
    public void Its_address_key_and_model_are_the_harness_s_and_no_model_server_starts_here()
    {
        var plan = StackPlan.For("app", "kept", "self", SettingsFile.Defaults, Here with { Online = OtherComputer.Id, Other = There }, "own", "", account: "theirs");

        plan.Programs.Select(p => p.Name).Should().NotContain(StackPlan.ModelServerName);
        string[] keys = ["Llm__Endpoint", "Llm__LlamaCpp__ApiKey", "Llm__Model", "Llm__Family", "Llm__Variant", "Llm__Scheduler__LastSlotAlone"];
        keys.Select(k => plan.Environment[k]).Should().Equal(Address, "theirs", "gemma4-12b", "gemma4", "12b", "true");
        StackPlan.AsksHere(plan.Environment).Should().BeFalse();

        var back = StackPlan.For("app", "kept", "self", SettingsFile.Defaults, Here with { Other = There }, "own", "", account: null);
        (back.Environment["Llm__Endpoint"], back.Environment["Llm__LlamaCpp__ApiKey"], StackPlan.AsksHere(back.Environment)).Should().Be(("http://127.0.0.1:8081", "own", true));
        back.Environment.Should().NotContainKey("Llm__Scheduler__LastSlotAlone");
    }

    [Fact]
    public void Without_a_card_another_computer_answers_and_only_what_hears_and_speaks_is_got()
    {
        foreach (var none in new[] { null, Card with { Nvidia = false } })
        {
            var first = Selection.Of(new Remembered(), none, "models");
            (first.Online, first.Hearing, first.IsReady).Should().Be((OtherComputer.Id, "whisper-base", false));
            first.Missing().Select(p => p.Id).Should().Equal(OnThis.Windows ? ["voice", "smart-turn", "whisper-base", "speech"] : ["voice", "smart-turn", "whisper-base"], "what is for a card is not");
            StackPlan.For("app", "kept", "self", SettingsFile.Defaults, first, "own", "").Environment["Speech__UseGpu"].Should().Be("false");
        }

        (Here with { Cardless = true }).CanAnswer.Should().BeFalse();
        new[] { Here, Here with { Online = "claude-code", Cardless = true }, Here with { Online = OtherComputer.Id, Other = There } }.Should().OnlyContain(s => s.CanAnswer, "what is missing after an update is got whoever answers");

        var kept = (Here with { Online = OtherComputer.Id, Other = There }).In(new Remembered());
        Selection.Of(kept, Card, "models").Remote.Should().Be(There);
        Selection.Of(kept with { Other = null }, Card, "models").Local.Should().BeTrue("there is a card, and nobody to ask");
    }

    [Fact]
    public void The_page_is_told_how_the_other_computer_stands()
    {
        RemoteTold Told(Selection chosen, Reached? reached = null, Selection? next = null) =>
            ModelsTold.Of(false, Card, chosen, next, null, DownloadStanding.None, 5, 0, reached: reached, keyed: true).Remote;
        var with = Here with { Online = OtherComputer.Id, Other = There };

        Told(Here).Should().BeEquivalentTo(new RemoteTold("", "", true, "absent", null, [], false, false, null, null, null, false, null, false));
        var found = Told(Here with { Other = There }, new("model.test:8080", Found: new(There, "gemma4-12b", [new("gemma4-12b", true)])));
        (found.Address, found.Host, found.State, found.Model, found.Plain).Should().Be(("model.test:8080", "model.test", "here", "gemma4-12b", true));
        Told(Here, next: with).State.Should().Be("loading");
        (Told(with).State, Told(with).Address).Should().Be(("used", Address));
        ModelsTold.Of(false, Card, with, null, null, DownloadStanding.None, 5, 0).List[0].State.Should().Be("absent");
        var away = Told(with, new(Address, Found: new(AddressProblem: "Nobody answers at this address"), Away: true));
        (away.Away, away.AddressProblem, away.Model).Should().Be((true, null, "gemma4-12b"));
    }

    [Fact]
    public void Why_it_cannot_answer_is_said_with_the_way_on()
    {
        var with = Here with { Online = OtherComputer.Id, Other = There };

        Cannot.Of(with, new ServerFound(There)).Should().BeNull();
        Cannot.Of(Here, new ServerFound(AddressProblem: "x")).Should().BeNull();
        Cannot.Of(with, new ServerFound(AddressProblem: "x"))!.Should().BeEquivalentTo(new Cannot("model.test cannot be reached", [new("models", "Settings")]));
        Cannot.Of(with, new ServerFound(KeyProblem: "x"))!.Words.Should().Be("model.test does not accept the key");
        Cannot.Of(with, new ServerFound(Model: "words", ModelProblem: "Cannot see the screen"))!.Words.Should().Be("words on model.test: cannot see the screen");
    }
}
