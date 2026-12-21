namespace TheKrystalShip.Desktop.Harness;

/// <summary>What the agent asks of the harness that runs it.</summary>
public interface IHarnessLink
{
    /// <summary>Stops the agent's turns and drops what waits behind them; false when the harness could not be told.</summary>
    Task<bool> HaltAsync(CancellationToken cancellationToken);

    /// <summary>Waits for a turn to end; false when the harness could not say.</summary>
    Task<bool> TurnEndedAsync(string turnId, CancellationToken cancellationToken);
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

    /// <inheritdoc />
    public async Task<bool> TurnEndedAsync(string turnId, CancellationToken cancellationToken)
    {
        try
        {
            // The turn's event stream ends with the turn. What it holds is not read, only that it goes on.
            using var request = new HttpRequestMessage(HttpMethod.Get, $"/turns/{Uri.EscapeDataString(turnId)}/events");
            request.Headers.Add(AgentHeader, agent);
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                return false;
            await using var events = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            await events.CopyToAsync(Stream.Null, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException)
        {
            return false;
        }
    }
}
