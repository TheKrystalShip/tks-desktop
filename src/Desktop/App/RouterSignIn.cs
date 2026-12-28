using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Web;

namespace TheKrystalShip.Desktop.App;

/// <summary>
/// Has the person sign in to OpenRouter in their browser and give the app a key of their account: OAuth with a proof of its own (PKCE), whose answer comes back to
/// an address on this computer. No name or password of theirs passes through here.
/// </summary>
public sealed class RouterSignIn : IDisposable
{
    private const string Site = "https://openrouter.ai/";

    private readonly string _proof = Random(32);
    private readonly string _state = Random(16);
    private readonly List<TcpListener> _listeners = [];

    public RouterSignIn()
    {
        var first = new TcpListener(IPAddress.Loopback, 0);
        first.Start();
        _listeners.Add(first);
        var port = ((IPEndPoint)first.LocalEndpoint).Port;
        try
        {
            // A browser may take localhost for either.
            var second = new TcpListener(IPAddress.IPv6Loopback, port);
            second.Start();
            _listeners.Add(second);
        }
        catch (SocketException)
        {
            // This computer has the one alone, or another program has that port of the other.
        }

        var challenge = Encoded(SHA256.HashData(Encoding.ASCII.GetBytes(_proof)));
        Page = $"{Site}auth?callback_url={Uri.EscapeDataString($"http://localhost:{port}/signed-in")}&code_challenge={challenge}&code_challenge_method=S256&state={_state}&key_label={Uri.EscapeDataString("TKS Assistant")}";
    }

    /// <summary>What to open in the browser.</summary>
    public string Page { get; }

    /// <summary>Waits for the person, and gets the key; null when they refused it.</summary>
    /// <exception cref="HttpRequestException">OpenRouter gave none.</exception>
    public async Task<string?> KeyAsync(HttpClient http, CancellationToken cancellationToken)
    {
        if (await CodeAsync(cancellationToken).ConfigureAwait(false) is not { } code)
            return null;
        using var answer = await http.PostAsJsonAsync(Site + "api/v1/auth/keys", new Exchange(code, _proof, "S256"), RouterSignInJson.Default.Exchange, cancellationToken).ConfigureAwait(false);
        answer.EnsureSuccessStatusCode();
        return (await answer.Content.ReadFromJsonAsync(RouterSignInJson.Default.Given, cancellationToken).ConfigureAwait(false))?.Key is { Length: > 0 } key ? key : throw new HttpRequestException("OpenRouter gave no key.");
    }

    /// <summary>What the browser brings back; null when the person refused it.</summary>
    internal async Task<string?> CodeAsync(CancellationToken cancellationToken)
    {
        using var over = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        var each = _listeners.Select(l => HearAsync(l, over.Token)).ToList();
        try
        {
            return await (await Task.WhenAny(each).ConfigureAwait(false)).ConfigureAwait(false);
        }
        finally
        {
            await over.CancelAsync().ConfigureAwait(false);
            foreach (var other in each)
                _ = other.ContinueWith(t => t.Exception, TaskScheduler.Default);
        }
    }

    // A browser asks for more than the page it was sent to, and any program here may knock: only the answer to this very sign-in ends it.
    private async Task<string?> HearAsync(TcpListener listener, CancellationToken cancellationToken)
    {
        while (true)
        {
            using var client = await listener.AcceptTcpClientAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                using var patience = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                patience.CancelAfter(TimeSpan.FromSeconds(5));
                await using var stream = client.GetStream();
                using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);
                var (ours, code) = Read(await reader.ReadLineAsync(patience.Token).ConfigureAwait(false), _state);
                while (await reader.ReadLineAsync(patience.Token).ConfigureAwait(false) is { Length: > 0 })
                {
                }

                var page = !ours ? "" : $"<!doctype html><meta charset=utf-8><title>TKS Assistant</title><body style=\"font:18px system-ui;display:grid;place-items:center;height:90vh\"><p>{(code is null ? "Not signed in." : "Signed in.")} You can close this page.</p>";
                var body = Encoding.UTF8.GetBytes(page);
                await stream.WriteAsync(Encoding.ASCII.GetBytes($"HTTP/1.1 {(ours ? "200 OK" : "404 Not Found")}\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {body.Length}\r\nCache-Control: no-store\r\nConnection: close\r\n\r\n"), patience.Token).ConfigureAwait(false);
                await stream.WriteAsync(body, patience.Token).ConfigureAwait(false);
                if (ours)
                    return code;
            }
            catch (Exception ex) when (ex is IOException or SocketException || ex is OperationCanceledException && !cancellationToken.IsCancellationRequested)
            {
                // It was opened and left.
            }
        }
    }

    /// <summary>What the first line of a request says: whether it answers the sign-in with this state, and with what code.</summary>
    internal static (bool Ours, string? Code) Read(string? line, string state)
    {
        if (line?.Split(' ') is not ["GET", var target, ..] || target.IndexOf('?', StringComparison.Ordinal) is not (> 0 and var at) || target[..at] != "/signed-in")
            return (false, null);
        var said = HttpUtility.ParseQueryString(target[at..]);
        // Refused, it brings no state back.
        if (said["code"] is not { Length: > 0 } code)
            return (said["error"] is not null, null);
        return said["state"] == state ? (true, code) : (false, null);
    }

    private static string Random(int bytes) => Encoded(RandomNumberGenerator.GetBytes(bytes));

    private static string Encoded(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public void Dispose()
    {
        foreach (var listener in _listeners)
            listener.Dispose();
    }
}

internal sealed record Exchange(string Code, string CodeVerifier, string CodeChallengeMethod);

internal sealed record Given(string? Key);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower)]
[JsonSerializable(typeof(Exchange))]
[JsonSerializable(typeof(Given))]
internal sealed partial class RouterSignInJson : JsonSerializerContext;
