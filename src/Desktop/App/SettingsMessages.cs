using System.Text.Json;
using System.Text.Json.Serialization;

using TheKrystalShip.Desktop.Tools;

namespace TheKrystalShip.Desktop.App;

/// <summary>What the settings page asks of the app (<c>voice/src/settings/appSettings.js</c>); the kind says which of the rest is there.</summary>
public sealed record FromSettings(string Kind, int Number = 0, bool On = false, string? Program = null, string? Id = null,
    string? Option = null, string? Value = null);

/// <summary>A monitor as the person picks one.</summary>
public sealed record MonitorChoice(int Number, int Width, int Height);

/// <summary>What the app holds of its settings, told whole when the page opens and after each change: the page shows what is and not what was asked for.</summary>
/// <param name="Version">The app's.</param>
/// <param name="Model">The model's name.</param>
/// <param name="Monitor">The one the bubble stands on.</param>
/// <param name="System">The system as people call it.</param>
/// <param name="StartsAtSignIn">Whether the system starts the app as the person signs in; null where it starts nothing by itself.</param>
/// <param name="Terminals">Whether terminals are off limits; null when the person's own list has no such group.</param>
/// <param name="Programs">The programs the person keeps the assistant out of.</param>
/// <param name="Open">The programs that are open and not among them.</param>
/// <param name="Speech">What the speech daemon runs with.</param>
/// <param name="Restarting">The assistant's programs are starting again.</param>
/// <param name="Models">The models, and what can be got of them.</param>
/// <param name="Files">The folders the assistant searches, and how their index stands.</param>
/// <param name="Notices">The programs whose notifications the assistant may see; null where the system has none to read.</param>
/// <param name="Update">How the app stands to its newest version; null where it does not update itself.</param>
public sealed record ToSettings(
    string Version, string Model, IReadOnlyList<MonitorChoice> Monitors, int Monitor, string System, bool? StartsAtSignIn, bool? Terminals,
    IReadOnlyList<ChosenProgram> Programs, IReadOnlyList<ChosenProgram> Open, SpeechTuning Speech, bool Restarting, ModelsTold Models, FilesTold Files, NoticesShown? Notices, UpdateTold? Update)
{
    [JsonPropertyOrder(-1)]
    public string Kind => "settings";
}

/// <summary>The app's newest version as the page shows it (<see cref="UpdateStanding"/>).</summary>
/// <param name="Waits">What is waited for, which ends with a restart.</param>
/// <param name="Alone">Whether it is asked for by itself.</param>
public sealed record UpdateTold(string State, string? Version, long Bytes, long Got, DateTimeOffset? Checked, string? Problem, int Waits, bool Alone);

/// <summary>The notifications as the page shows them: whose may be seen, and never what stands in one.</summary>
/// <param name="Shown">Whether the system shows notifications and lets the app read them.</param>
/// <param name="Goes">Whom what is looked up goes to; null while a model of this computer answers.</param>
/// <param name="Programs">The installed programs, as the system lists them.</param>
public sealed record NoticesShown(bool Shown, string? Goes, IReadOnlyList<ProgramShown> Programs);

/// <param name="Id">The system's of the program.</param>
/// <param name="On">Whether its notifications may be seen.</param>
/// <param name="Sends">The system knows it to send some.</param>
/// <param name="Kept">How many are kept.</param>
/// <param name="Last">When the last of them came.</param>
public sealed record ProgramShown(string Id, string Name, bool On, bool Sends, int Kept, DateTimeOffset? Last);

/// <summary>The models as the page shows them.</summary>
/// <param name="First">The app has not all it needs yet: the page is the first start, and nothing else of the assistant runs.</param>
/// <param name="Card">The graphics card; null when none is found.</param>
/// <param name="Folder">Where they stand.</param>
/// <param name="Free">The bytes free on that disk; null when it does not say.</param>
/// <param name="Needed">The bytes still to be got for what is chosen.</param>
/// <param name="Model">The language model of this computer that answers, or is to when it is gone back to.</param>
/// <param name="List">The language models.</param>
/// <param name="Hearing">What hears.</param>
/// <param name="Turn">What tells that the person has finished.</param>
/// <param name="Online">Who may answer in place of the language model.</param>
/// <param name="Download">How the downloads stand.</param>
/// <param name="Finding">What finds the person's files.</param>
/// <param name="Remote">The model on another computer.</param>
public sealed record ModelsTold(
    bool First, CardTold? Card, string Folder, long? Free, long Needed, string Model, IReadOnlyList<ModelTold> List, IReadOnlyList<ModelTold> Hearing, IReadOnlyList<ModelTold> Turn,
    IReadOnlyList<OnlineTold> Online, DownloadStanding Download, IReadOnlyList<ModelTold> Finding, RemoteTold Remote)
{
    public const string Used = "used", Here = "here", Absent = "absent", Getting = "getting", Loading = "loading", Signing = "signing", Missing = "missing";

    /// <param name="chosen">What runs, or on the first start is to run.</param>
    /// <param name="next">What is being changed to; null while nothing is.</param>
    /// <param name="failed">The model that was tried last and did not start, and why.</param>
    /// <param name="memory">The bytes of the computer's memory that are free.</param>
    /// <param name="entering">The agent that is to answer and is asked whether somebody is signed in to it, or waited for until somebody is.</param>
    /// <param name="outside">How the agent that answers stands.</param>
    /// <param name="kept">What is kept of an agent, by its id.</param>
    /// <param name="look">How an agent looks.</param>
    /// <param name="installed">Where its maker's program was found.</param>
    /// <param name="reached">What was typed of another computer, and what came of it.</param>
    /// <param name="keyed">There is a key for it.</param>
    public static ModelsTold Of(
        bool first, GraphicsCard? card, Selection chosen, Selection? next, (string Id, string Why)? failed, DownloadStanding download, long? free, long memory,
        (string Id, bool Waits)? entering = null, OutsideTold? outside = null, Func<string, AgentKept>? kept = null, Func<OnlineAgent, LookTold>? look = null,
        Func<OnlineAgent, Installed>? installed = null, Reached? reached = null, bool keyed = false)
    {
        ModelTold Told(string id, string name, long bytes, bool here, bool recommended, string mine, string? changing, string? problem)
        {
            var part = download.Parts.FirstOrDefault(p => p.Id == id && !p.Done);
            var state = id == changing ? Loading : id == mine && changing is null ? Used : part is not null ? Getting : here ? Here : Absent;
            return new(id, name, bytes, state, part?.Got ?? 0, recommended, problem, failed is { } last && last.Id == id ? last.Why : null);
        }

        IReadOnlyList<ModelTold> With(IEnumerable<ModelTold> known, string mine, string? changing, string? kept = null) =>
            [.. known, .. new[] { mine, changing, kept }.OfType<string>().Distinct().Where(Path.IsPathRooted).Select(own => Told(own, Path.GetFileNameWithoutExtension(own), Size(own), here: true, recommended: false, mine, changing, null))];

        string? Other(Func<Selection, string> of) => next is not null && of(next) != of(chosen) ? of(next) : null;

        // While another company's agent or another computer answers no model does, and the one to go back to is there as any other.
        static string Answers(Selection selection) => selection.Local ? selection.Model : "";

        OnlineTold Agent(OnlineAgent agent)
        {
            var part = download.Parts.FirstOrDefault(p => p.Id == agent.Id && !p.Done);
            var loads = next?.Online == agent.Id;
            var found = installed?.Invoke(agent) ?? Installed.Not;
            var state = loads ? Loading
                : chosen.Online == agent.Id && next is null ? Used
                : entering is { } at && at.Id == agent.Id ? at.Waits ? Signing : Loading
                : part is not null ? Getting : found.Problem(agent.Program) is not null ? Missing : chosen.Has(agent) ? Here : Absent;
            var answers = chosen.Online == agent.Id ? outside : null;
            return new(
                agent.Id, agent.Name, agent.Goes, Part.Of(agent)?.Bytes ?? 0, state, part?.Got ?? 0, failed is { } last && last.Id == agent.Id ? last.Why : null, answers is null ? null : answers with { Options = null },
                answers?.Options is { Count: > 0 } now ? now : kept?.Invoke(agent.Id).Chosen ?? [], chosen.Size(agent), look?.Invoke(agent) ?? new LookTold([agent.Colour.R, agent.Colour.G, agent.Colour.B]),
                found.Problem(agent.Program), found.File is not null || agent.Program is null, agent.Program?.Page is not null);
        }

        RemoteTold Remote()
        {
            var (at, known) = (reached ?? new(), chosen.Other);
            var state = next?.Online == OtherComputer.Id ? Loading : chosen.Remote is not null && next is null ? Used : known is not null ? Here : Absent;
            var address = at.Address.Length > 0 ? at.Address : known?.Address ?? "";
            var meant = OtherComputer.AddressOf(address);
            return new(
                address, address.Length == 0 || meant is null ? "" : OtherComputer.HostOf(meant), keyed, state, at.Found?.Model ?? known?.Model, at.Found?.Models ?? [], at.Asking,
                address.Length > 0 && meant is not null && OtherComputer.IsPlain(meant), at.Away ? null : at.Found?.AddressProblem, at.Found?.KeyProblem, at.Found?.ModelProblem, at.Away,
                failed is { } last && last.Id == OtherComputer.Id ? last.Why : null, chosen.Online == OtherComputer.Id);
        }

        var recommended = Catalog.For(card);
        return new(
            first, card is null ? null : new CardTold(card.Name, card.Gigabytes, card.Problem), chosen.Folder, free, chosen.Missing().Sum(p => p.Bytes), chosen.Model,
            With(Catalog.Models.Select(m => Told(m.Id, m.Name, m.Bytes, chosen.Has(m), m == recommended, Answers(chosen), Other(Answers), Unfit(m, card, memory))), Answers(chosen), Other(Answers), chosen.Model),
            With(Catalog.Hearing.Select(m => Told(m.Id, m.Name, m.File.Bytes, chosen.Has(m.File), m == Catalog.HearingFor(card), chosen.Hearing, Other(s => s.Hearing), null)), chosen.Hearing, Other(s => s.Hearing)),
            [.. With(Catalog.Turn.Select((m, i) => Told(m.Id, m.Name, m.File.Bytes, chosen.Has(m.File), i == 0, chosen.Turn, Other(s => s.Turn), null)), chosen.Turn, Other(s => s.Turn)),
                Told(Selection.None, "None, the pause alone", 0, here: true, recommended: false, chosen.Turn, Other(s => s.Turn), null)],
            [.. Catalog.Online.Select(Agent)], download,
            With(Catalog.Finding.Select((m, i) => Told(m.Id, m.Name, m.File.Bytes, chosen.Has(m.File), i == 0, chosen.Finding, null, null)), chosen.Finding, null), Remote());
    }

    private static string? Unfit(ModelSet model, GraphicsCard? card, long memory) =>
        card is null || !card.Holds(model) ? $"Needs {model.Card} GB of graphics memory"
        : memory < model.Memory * 1_000_000_000L ? $"Needs {model.Memory} GB of free memory"
        : null;

    private static long Size(string file) => new FileInfo(file) is { Exists: true } there ? there.Length : 0;
}

/// <param name="Problem">Why the app cannot run on it; null when it can.</param>
public sealed record CardTold(string Name, int Gigabytes, string? Problem);

/// <summary>A model as the person picks one.</summary>
/// <param name="Id">The catalogue's, or the path of a file of the person's own.</param>
/// <param name="State">One of <see cref="ModelsTold"/>'s: in use, there, not there, being got, being changed to.</param>
/// <param name="Got">The bytes there are of it while it is being got.</param>
/// <param name="Unfit">Why it cannot run on this computer; null when it can.</param>
/// <param name="Failed">Why it did not start when it was tried last.</param>
public sealed record ModelTold(string Id, string Name, long Bytes, string State, long Got, bool Recommended, string? Unfit, string? Failed)
{
    /// <summary>A file of the person's own, which is theirs to delete.</summary>
    public bool Own => Path.IsPathRooted(Id);
}

/// <summary>Another company's agent as the person picks it.</summary>
/// <param name="Goes">Whom their words and pictures go to.</param>
/// <param name="State">One of <see cref="ModelsTold"/>'s.</param>
/// <param name="Failed">Why it did not start when it was tried last.</param>
/// <param name="Standing">How it stands while it answers; null until that is known.</param>
/// <param name="Options">What it lets be set. While it does not answer, what it said when it did.</param>
/// <param name="Disk">What the app got for it takes of the disk; 0 while there is nothing.</param>
/// <param name="Problem">Why its maker's program cannot be used: it is not installed, or too old.</param>
/// <param name="Installed">Whether it is installed at all.</param>
/// <param name="Page">Whether its maker has a page to be sent to for that.</param>
public sealed record OnlineTold(
    string Id, string Name, string Goes, long Bytes, string State, long Got, string? Failed, OutsideTold? Standing, IReadOnlyList<OutsideOptionTold> Options, long Disk, LookTold Look,
    string? Problem = null, bool Installed = true, bool Page = true);

/// <summary>The model on another computer as the person sets it up.</summary>
/// <param name="Address">As they typed it.</param>
/// <param name="Host">The computer's name in it.</param>
/// <param name="Keyed">There is a key for it, which the page is never told.</param>
/// <param name="State">One of <see cref="ModelsTold"/>'s; <see cref="ModelsTold.Absent"/> until a model was found that can answer.</param>
/// <param name="Asking">What was typed is being tried.</param>
/// <param name="Plain">Nothing encrypts what goes there.</param>
/// <param name="AddressProblem">What is wrong with the address, in words.</param>
/// <param name="KeyProblem">The same of the key.</param>
/// <param name="ModelProblem">The same of the model.</param>
/// <param name="Away">It answered before and does not now.</param>
/// <param name="Failed">Why it did not start to answer when it was tried last.</param>
/// <param name="Chosen">It answers, or on the first start is to.</param>
public sealed record RemoteTold(
    string Address, string Host, bool Keyed, string State, string? Model, IReadOnlyList<ServedModel> Models, bool Asking, bool Plain, string? AddressProblem, string? KeyProblem, string? ModelProblem,
    bool Away, string? Failed, bool Chosen);

/// <summary>The bubble while an agent answers, for the page to draw small.</summary>
/// <param name="Rows">Who sits in it, at rest (<see cref="Bubble.Avatar"/>); null where nobody does.</param>
/// <param name="Width">One square of the rows, in the box of the bubble.</param>
/// <param name="Height">The same.</param>
public sealed record LookTold(IReadOnlyList<byte> Colour, IReadOnlyList<byte>? Ink = null, IReadOnlyList<string>? Rows = null, double Width = 0, double Height = 0);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(FromSettings))]
[JsonSerializable(typeof(ToSettings))]
public sealed partial class SettingsJson : JsonSerializerContext;
