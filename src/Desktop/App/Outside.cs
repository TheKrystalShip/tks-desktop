namespace TheKrystalShip.Desktop.App;

/// <summary>What the front answers of the agent that answers in place of the language model (<c>GET /outside</c>).</summary>
/// <param name="State">One of the constants here.</param>
/// <param name="Until">When there is something to use again.</param>
/// <param name="Options">What it lets be set, as it says itself.</param>
/// <param name="Used">How much of the account's allowance is used, a window of time each.</param>
public sealed record OutsideTold(
    string State, DateTimeOffset? Until = null, string? Account = null, string? Email = null,
    IReadOnlyList<OutsideOptionTold>? Options = null, IReadOnlyList<OutsideUseTold>? Used = null)
{
    public const string Ready = "ready", SignedOut = "signed-out", Spent = "spent", Unreachable = "unreachable", Down = "down", Refused = "refused";
}

/// <summary>One thing an agent lets be set: which of its models answers, or something of that one.</summary>
/// <param name="Category">The kind of thing, by the Agent Client Protocol: <c>model</c>, <c>thought_level</c>.</param>
/// <param name="Value">The id of the choice that holds, or <c>true</c> or <c>false</c> for a switch.</param>
/// <param name="Choices">Empty for a switch.</param>
public sealed record OutsideOptionTold(string Id, string Name, string Value, string? Category = null, IReadOnlyList<OutsideChoiceTold>? Choices = null);

public sealed record OutsideChoiceTold(string Id, string Name);

/// <param name="Window">A duration as ISO 8601 writes one: <c>PT5H</c>.</param>
public sealed record OutsideUseTold(string Window, double Percent, DateTimeOffset? Until = null);

/// <summary>Something to press under why the assistant cannot answer.</summary>
public sealed record PageAct(string Id, string Label)
{
    public const string SignIn = "signIn", Install = "install", Local = "local", Settings = "settings";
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
        var why = missing ? installed.File is null ? "is not installed" : "is too old" : told?.State switch
        {
            OutsideTold.SignedOut => "is not signed in",
            OutsideTold.Spent => "has nothing left to use" + (told.Until is { } until ? " until " + When(until.ToOffset(now.Offset), now) : ""),
            OutsideTold.Unreachable => "cannot be reached",
            OutsideTold.Down => "does not start",
            OutsideTold.Refused => "does not work, the logs say more",
            _ => null,
        };
        // The model it goes back to is one that is there: getting one is a matter of the settings.
        return why is null ? null : new Cannot($"{agent.Name} {why}",
        [
            .. missing ? agent.Program.Page is null ? [] : [new PageAct(PageAct.Install, installed.File is null ? "Install" : "Update")]
                // What is free is used up for whoever is not signed in too, and an account may have more.
                : told!.State == OutsideTold.SignedOut || told.State == OutsideTold.Spent && agent.SignedIn is null ? [new PageAct(PageAct.SignIn, "Sign in")] : Array.Empty<PageAct>(),
            selection.HasModel ? new(PageAct.Local, "Use " + selection.ModelName) : new(PageAct.Settings, "Settings"),
        ]);
    }

    private static string When(DateTimeOffset until, DateTimeOffset now) => until.ToString(until.Date == now.Date ? "HH:mm" : "dddd HH:mm");
}
