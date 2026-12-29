using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace TheKrystalShip.Desktop.App;

/// <summary>A llama.cpp server on another computer that answers in place of the model of this one, as it was found there.</summary>
/// <param name="Address">Its address, without a slash at the end.</param>
/// <param name="Model">The model, by the server's name for it.</param>
/// <param name="Family">What the harness knows the model by; empty for one it does not know.</param>
/// <param name="Variant">The same.</param>
public sealed partial record OtherComputer(string Address, string Model, string Family = "", string Variant = "")
{
    /// <summary>What <see cref="Selection.Online"/> is while it answers.</summary>
    public const string Id = "remote";

    /// <summary>The fewest tokens a conversation has to have there: the assistant's instructions and tools take ten thousand, and a picture of the screen one more.</summary>
    public const int LeastContext = 16_384;

    /// <summary>What people know it by.</summary>
    [JsonIgnore]
    public string Host => HostOf(Address);

    public static string HostOf(string address) => Uri.TryCreate(address, UriKind.Absolute, out var uri) ? uri.Host : address;

    /// <summary>The address as it is meant: without a scheme it is a plain one, and the path the clients of other programs ask for is no part of it. Null when it is none.</summary>
    public static string? AddressOf(string typed)
    {
        var text = typed.Trim();
        if (!text.Contains("://", StringComparison.Ordinal))
            text = "http://" + text;
        if (!Uri.TryCreate(text, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https") || uri.Host.Length == 0 || uri.UserInfo.Length > 0)
            return null;
        var path = uri.AbsolutePath.TrimEnd('/');
        return uri.GetLeftPart(UriPartial.Authority) + (path.EndsWith("/v1", StringComparison.Ordinal) ? path[..^3] : path);
    }

    /// <summary>The server may be asked by others on the way: nothing encrypts what goes there, and it is not this computer.</summary>
    public static bool IsPlain(string address) => Uri.TryCreate(address, UriKind.Absolute, out var uri) && uri.Scheme == "http" && !uri.IsLoopback;

    /// <summary>What the harness calls a model, by its names and the template it is served with.</summary>
    public static (string Family, string Variant) KindOf(string names, string template)
    {
        if (Gemma4().IsMatch(names) || template.Contains("<|turn>", StringComparison.Ordinal))
            return ("gemma4", Size().Match(names) is { Success: true } size ? size.Value.ToLowerInvariant() : "12b");
        return Qwen35().IsMatch(names) ? ("qwen3.5", "9b") : ("", "");
    }

    [GeneratedRegex("gemma[-_ ]?4", RegexOptions.IgnoreCase)] private static partial Regex Gemma4();

    [GeneratedRegex("e2b|e4b|12b|26b", RegexOptions.IgnoreCase)] private static partial Regex Size();

    [GeneratedRegex(@"qwen[-_ ]?3\.5", RegexOptions.IgnoreCase)] private static partial Regex Qwen35();
}

/// <summary>What became of asking a server.</summary>
/// <param name="Computer">What answers there; null when nothing can, and then one of the others says why.</param>
/// <param name="Model">The model that was looked at, also when it cannot be used.</param>
/// <param name="Models">All it has.</param>
/// <param name="AddressProblem">Why there is nothing at the address.</param>
/// <param name="KeyProblem">Why it does not let this one in.</param>
/// <param name="ModelProblem">Why its model cannot be the assistant's.</param>
public sealed record ServerFound(
    OtherComputer? Computer = null, string? Model = null, IReadOnlyList<ServedModel>? Models = null, string? AddressProblem = null, string? KeyProblem = null, string? ModelProblem = null)
{
    /// <summary>Asks a server which models it has, and of the one that is to answer whether it can.</summary>
    /// <param name="address">As <see cref="OtherComputer.AddressOf"/> gives it.</param>
    /// <param name="model">The one the person chose; null, or one that has gone, for the one that is loaded.</param>
    public static async Task<ServerFound> AskAsync(HttpClient http, string address, string? key, string? model, CancellationToken cancellationToken)
    {
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        patience.CancelAfter(TimeSpan.FromSeconds(8));
        try
        {
            if (await ReadAsync(http, address + "/models", key, ServerJson.Default.ServerModels, patience.Token).ConfigureAwait(false) is not { Data: { Count: > 0 } all })
                return new(AddressProblem: "This is no llama.cpp server");
            var models = all.Select(m => new ServedModel(m.Id, m.Status is not { Value: not "loaded" })).ToArray();
            var chosen = all.FirstOrDefault(m => m.Id == model) ?? all[Math.Max(0, Array.FindIndex(models, m => m.Loaded))];
            // One that is not loaded is not asked about: the server would load it for that, in place of the one others use.
            var about = models.First(m => m.Id == chosen.Id).Loaded
                ? await ReadAsync(http, address + "/props?model=" + Uri.EscapeDataString(chosen.Id), key, ServerJson.Default.ServerProps, patience.Token).ConfigureAwait(false) : null;
            var sees = about?.Modalities?.Vision ?? chosen.Architecture?.Takes?.Contains("image") ?? false;
            var problem = !sees ? "Cannot see the screen"
                : about?.Settings is { Context: > 0 and < OtherComputer.LeastContext } small ? FormattableString.Invariant($"Its context of {small.Context:N0} tokens is too small") : null;
            var (family, variant) = OtherComputer.KindOf($"{chosen.Id} {about?.Path}", about?.Template ?? "");
            return new(problem is null ? new(address, chosen.Id, family, variant) : null, chosen.Id, models, ModelProblem: problem);
        }
        catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            return new(KeyProblem: string.IsNullOrEmpty(key) ? "It asks for a key" : "This key is not accepted");
        }
        catch (HttpRequestException ex) when (ex.StatusCode is HttpStatusCode.ServiceUnavailable)
        {
            return new(ModelProblem: "It is still loading");
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException || ex is HttpRequestException { StatusCode: not null })
        {
            return new(AddressProblem: "This is no llama.cpp server");
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException || ex is OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            return new(AddressProblem: "Nobody answers at this address");
        }
    }

    private static async Task<T?> ReadAsync<T>(HttpClient http, string address, string? key, System.Text.Json.Serialization.Metadata.JsonTypeInfo<T> type, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, address);
        if (!string.IsNullOrEmpty(key))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        using var answer = await http.SendAsync(request, cancellationToken).ConfigureAwait(false);
        answer.EnsureSuccessStatusCode();
        return await answer.Content.ReadFromJsonAsync(type, cancellationToken).ConfigureAwait(false);
    }
}

/// <summary>A model a server has.</summary>
/// <param name="Loaded">It answers at once. Another has to be loaded there first, in place of the one that is.</param>
public sealed record ServedModel(string Id, bool Loaded);

/// <summary>What a person typed of another computer, and what came of it.</summary>
/// <param name="Address">As typed.</param>
/// <param name="Asking">It is being asked.</param>
/// <param name="Away">It answered before and does not now.</param>
public sealed record Reached(string Address = "", bool Asking = false, ServerFound? Found = null, bool Away = false);

/// <summary>llama-server's answer to <c>GET /models</c>, as far as it is read.</summary>
public sealed record ServerModels(IReadOnlyList<ServerModel>? Data);

/// <param name="Status">Only where the server has several.</param>
public sealed record ServerModel(string Id, ServerModelStatus? Status = null, ServerModelArchitecture? Architecture = null);

public sealed record ServerModelStatus(string? Value);

public sealed record ServerModelArchitecture([property: JsonPropertyName("input_modalities")] IReadOnlyList<string>? Takes);

/// <summary>The same to <c>GET /props</c>, of one model.</summary>
/// <param name="Path">The model's file.</param>
/// <param name="Template">What turns a conversation into the model's own words.</param>
public sealed record ServerProps(
    [property: JsonPropertyName("model_path")] string? Path, [property: JsonPropertyName("chat_template")] string? Template,
    [property: JsonPropertyName("default_generation_settings")] ServerSettings? Settings, ServerModalities? Modalities);

/// <param name="Context">The tokens one conversation has.</param>
public sealed record ServerSettings([property: JsonPropertyName("n_ctx")] int Context);

public sealed record ServerModalities(bool Vision);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(ServerModels))]
[JsonSerializable(typeof(ServerProps))]
internal sealed partial class ServerJson : JsonSerializerContext;
