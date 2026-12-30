using System.Text.Json.Serialization;

namespace TheKrystalShip.Desktop.App;

/// <summary>What the front answers of the agent that answers in place of the language model (<c>GET /outside</c>).</summary>
/// <param name="State">One of the constants here.</param>
/// <param name="Until">When there is something to use again.</param>
/// <param name="Lacks">What is used up where it is not all of it: <see cref="FreeRequests"/> or <see cref="NoCredits"/>.</param>
/// <param name="Credits">What is left to spend, in dollars; null for an account that is not paid by what it uses.</param>
/// <param name="Options">What it lets be set, as it says itself.</param>
/// <param name="Used">How much of the account's allowance is used, a window of time each.</param>
public sealed record OutsideTold(
    string State, DateTimeOffset? Until = null, string? Account = null, string? Email = null,
    IReadOnlyList<OutsideOptionTold>? Options = null, IReadOnlyList<OutsideUseTold>? Used = null, string? Lacks = null, double? Credits = null)
{
    public const string Ready = "ready", SignedOut = "signed-out", Spent = "spent", Unreachable = "unreachable", Down = "down", Refused = "refused", Busy = "busy", NoModels = "no-models";

    public const string FreeRequests = "free-requests", NoCredits = "credits";

    /// <summary>The model that answers, as people call it: what stands before the colon is its maker.</summary>
    [JsonIgnore]
    public string? Model => Options?.FirstOrDefault(o => o.Category == "model") is { } model ? model.Choices?.FirstOrDefault(c => c.Id == model.Value)?.Name.Split(": ")[^1] : null;
}

/// <summary>One thing an agent lets be set: which of its models answers, or something of that one.</summary>
/// <param name="Category">The kind of thing, by the Agent Client Protocol: <c>model</c>, <c>thought_level</c>.</param>
/// <param name="Value">The id of the choice that holds, or <c>true</c> or <c>false</c> for a switch.</param>
/// <param name="Choices">Empty for a switch.</param>
public sealed record OutsideOptionTold(string Id, string Name, string Value, string? Category = null, IReadOnlyList<OutsideChoiceTold>? Choices = null);

/// <param name="PriceIn">What a million tokens read cost, in dollars; 0 for nothing, null where it is not known.</param>
/// <param name="PriceOut">The same for a million written.</param>
/// <param name="Unfit">Why it cannot be chosen, in the harness's word for it; null when it can.</param>
public sealed record OutsideChoiceTold(string Id, string Name, double? PriceIn = null, double? PriceOut = null, string? Unfit = null);

/// <param name="Window">A duration as ISO 8601 writes one: <c>PT5H</c>.</param>
/// <param name="What">What is counted, where it is not all that is used: <see cref="OutsideTold.FreeRequests"/>.</param>
/// <param name="Count">How many of them are used.</param>
/// <param name="Most">Of how many.</param>
public sealed record OutsideUseTold(string Window, double Percent, DateTimeOffset? Until = null, string? What = null, int? Count = null, int? Most = null);

/// <summary>Something to press under why the assistant cannot answer.</summary>
public sealed record PageAct(string Id, string Label)
{
    public const string SignIn = "signIn", Install = "install", Local = "local", Settings = "settings", Models = "models", StopIndexing = "stopIndexing",
        OpenCapture = "openCapture", ShowCapture = "showCapture", ShowFile = "showFile", PlayGame = "playGame", StopGetting = "stopGetting", Waiting = "waiting";
}

/// <summary>Why the agent does not answer, as the person is told it, and what they can do about it.</summary>
public sealed record Cannot(string Words, IReadOnlyList<PageAct> Acts)
{
    /// <summary>Null when it stands well, and the failure was the turn's own.</summary>
    /// <param name="installed">Where its maker's program was found: without it there is nothing to say how it stands.</param>
    /// <param name="now">The time where the person is.</param>
    public static Cannot? Of(Selection selection, Installed installed, OutsideTold? told, DateTimeOffset now)
    {
        if (selection.Agent is not { } agent)
            return null;
        var missing = installed.Problem(agent.Program) is not null;
        var until = told?.Until is { } at ? " until " + When(at.ToOffset(now.Offset), now) : "";
        var why = missing ? $"{agent.Name} {(installed.File is null ? "is not installed" : "is too old")}" : told?.State switch
        {
            OutsideTold.SignedOut => $"{agent.Name} is not signed in",
            OutsideTold.Spent when told.Lacks == OutsideTold.FreeRequests => "No free requests left" + until,
            OutsideTold.Spent when told.Lacks == OutsideTold.NoCredits => $"{agent.Name} has no credits left",
            OutsideTold.Spent => $"{agent.Name} has nothing left to use{until}",
            OutsideTold.Busy => $"{told.Model ?? agent.Name} is overloaded",
            OutsideTold.NoModels => $"Your {agent.Name} account has no models",
            OutsideTold.Unreachable => $"{agent.Name} cannot be reached",
            OutsideTold.Down => $"{agent.Name} does not start",
            OutsideTold.Refused => $"{agent.Name} does not work, the logs say more",
            _ => null,
        };
        if (why is null)
            return null;
        PageAct[] act = missing ? agent.Program?.Page is null ? [] : [new(PageAct.Install, installed.File is null ? "Install" : "Update")]
            : told!.State == OutsideTold.SignedOut ? [new(PageAct.SignIn, "Sign in")]
            // Another of its models may answer.
            : told.State == OutsideTold.Busy || told.Lacks is not null ? [new(PageAct.Models, "Another model")] : [];
        // The model it goes back to is one that is there: getting one is a matter of the settings.
        return new Cannot(why, [.. act, selection.HasModel ? new(PageAct.Local, "Use " + selection.ModelName) : new(PageAct.Settings, "Settings")]);
    }

    /// <summary>Why the other computer does not answer; null when it does, and the failure was the turn's own.</summary>
    public static Cannot? Of(Selection selection, ServerFound found)
    {
        if (selection.Remote is not { } remote || found.Computer is not null)
            return null;
        var why = found.AddressProblem is not null ? $"{remote.Host} cannot be reached"
            : found.KeyProblem is not null ? $"{remote.Host} does not accept the key"
            : $"{found.Model ?? remote.Model} on {remote.Host}: {char.ToLowerInvariant(found.ModelProblem![0])}{found.ModelProblem[1..]}";
        return new Cannot(why, [selection.HasModel ? new(PageAct.Local, "Use " + selection.ModelName) : new(PageAct.Models, "Settings")]);
    }

    private static string When(DateTimeOffset until, DateTimeOffset now) => until.ToString(until.Date == now.Date ? "HH:mm" : "dddd HH:mm");
}
