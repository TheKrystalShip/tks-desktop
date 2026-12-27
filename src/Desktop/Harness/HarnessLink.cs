namespace TheKrystalShip.Desktop.Harness;

/// <summary>What the agent asks of the harness that runs it.</summary>
public interface IHarnessLink
{
    /// <summary>Stops the agent's turns and drops what waits behind them; false when the harness could not be told.</summary>
    Task<bool> HaltAsync(CancellationToken cancellationToken);
}

/// <summary>The harness over its own HTTP protocol (<c>kgsm-docs/reference/assistant-harness-protocol.md</c>).</summary>
public sealed class HarnessLink(HttpClient http, string agent) : IHarnessLink
{
    private const string AgentHeader = "X-Assistant-Agent";

    /// <inheritdoc />
    public async Task<bool> HaltAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, "/halt");
            request.Headers.Add(AgentHeader, agent);
            using var response = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
            return response.IsSuccessStatusCode;
        }
        catch (HttpRequestException)
        {
            return false;
        }
    }
}
