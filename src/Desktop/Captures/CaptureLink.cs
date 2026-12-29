using System.Diagnostics;
using System.IO.Pipes;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace TheKrystalShip.Desktop.Captures;

/// <summary>What the agent tells the app of a capture, a line each.</summary>
/// <param name="Kind"><see cref="Records"/> while a recording runs, <see cref="Ends"/> when it is over, <see cref="Saved"/> once there is a file, with the rest.</param>
/// <param name="Path">The file.</param>
/// <param name="Seconds">How long a clip is; null for a picture.</param>
/// <param name="Still">A small picture of it, as PNG.</param>
public sealed record CaptureTold(string Kind, string? Path = null, double? Seconds = null, long Bytes = 0, byte[]? Still = null)
{
    public const string Records = "records", Ends = "ends", Saved = "saved";
}

/// <summary>What the app says first: the accent of the person's palette, red, green and blue.</summary>
public sealed record CaptureHello(byte[] Accent);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(CaptureTold))]
[JsonSerializable(typeof(CaptureHello))]
internal sealed partial class CaptureJson : JsonSerializerContext;

/// <summary>Who shows the person that something is captured, beside the outline: the bubble, and the words under it.</summary>
public interface ICaptureTalk : IDisposable
{
    /// <summary>The accent of the person's palette; null when nobody says.</summary>
    (byte R, byte G, byte B)? Accent { get; }

    void Tell(CaptureTold told);
}

/// <summary>The agent's end of its link to the app that runs it. Another program shows the bubble, so it has to be told.</summary>
/// <remarks>A pipe of the person's own session, which their programs alone reach. When the agent ends in the middle, the pipe does too, and nothing stays red.</remarks>
public sealed class CaptureTalk : ICaptureTalk
{
    private static readonly TimeSpan AnswersWithin = TimeSpan.FromMilliseconds(500);

    private readonly NamedPipeClientStream? _pipe;
    private readonly StreamWriter? _writer;

    internal static string Name => $"TKS Assistant captures {Process.GetCurrentProcess().SessionId}";

    private CaptureTalk(NamedPipeClientStream? pipe, (byte, byte, byte)? accent)
    {
        (_pipe, Accent) = (pipe, accent);
        _writer = pipe is null ? null : new StreamWriter(pipe) { AutoFlush = true };
    }

    public (byte R, byte G, byte B)? Accent { get; }

    /// <summary>Finds the app; without one there is nobody to tell, and everything else goes on.</summary>
    public static async Task<ICaptureTalk> OpenAsync(CancellationToken cancellationToken, string? name = null)
    {
        var pipe = new NamedPipeClientStream(".", name ?? Name, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        patience.CancelAfter(AnswersWithin);
        try
        {
            await pipe.ConnectAsync(patience.Token).ConfigureAwait(false);
            var reader = new StreamReader(pipe);
            var hello = await reader.ReadLineAsync(patience.Token).ConfigureAwait(false) is { } line ? JsonSerializer.Deserialize(line, CaptureJson.Default.CaptureHello) : null;
            return new CaptureTalk(pipe, hello?.Accent is [var r, var g, var b] ? (r, g, b) : null);
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or TimeoutException or JsonException or UnauthorizedAccessException)
        {
            await pipe.DisposeAsync().ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return new CaptureTalk(null, null);
        }
    }

    public void Tell(CaptureTold told)
    {
        try
        {
            _writer?.WriteLine(JsonSerializer.Serialize(told, CaptureJson.Default.CaptureTold));
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException)
        {
            // The app is closing.
        }
    }

    public void Dispose() => _pipe?.Dispose();
}

/// <summary>The agent's own bubble, where no app shows one.</summary>
public sealed class BubbleTalk(Bubble.IBubble bubble, (byte R, byte G, byte B) accent) : ICaptureTalk
{
    public (byte R, byte G, byte B)? Accent => accent;

    public void Tell(CaptureTold told)
    {
        if (told.Kind is CaptureTold.Records or CaptureTold.Ends)
            bubble.Records(told.Kind == CaptureTold.Records);
    }

    public void Dispose()
    {
    }
}

/// <summary>The app's end: it hears one capture after another until it is disposed.</summary>
internal sealed class CaptureEar : IDisposable
{
    private readonly CancellationTokenSource _ending = new();

    /// <param name="accent">The palette's accent now.</param>
    /// <param name="heard">Called with each line, and with <see cref="CaptureTold.Ends"/> when the agent went away without it.</param>
    public CaptureEar(Func<(byte R, byte G, byte B)> accent, Action<CaptureTold> heard, string? name = null) => _ = Task.Run(() => HearAsync(accent, heard, name ?? CaptureTalk.Name));

    private async Task HearAsync(Func<(byte R, byte G, byte B)> accent, Action<CaptureTold> heard, string name)
    {
        while (!_ending.IsCancellationRequested)
        {
            var records = false;
            try
            {
                await using var pipe = new NamedPipeServerStream(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.WaitForConnectionAsync(_ending.Token).ConfigureAwait(false);
                var (r, g, b) = accent();
                await pipe.WriteAsync(System.Text.Encoding.UTF8.GetBytes(JsonSerializer.Serialize(new CaptureHello([r, g, b]), CaptureJson.Default.CaptureHello) + "\n"), _ending.Token).ConfigureAwait(false);
                using var reader = new StreamReader(pipe);
                while (await reader.ReadLineAsync(_ending.Token).ConfigureAwait(false) is { } line)
                {
                    if (JsonSerializer.Deserialize(line, CaptureJson.Default.CaptureTold) is not { } told)
                        continue;
                    records = told.Kind == CaptureTold.Records || records && told.Kind != CaptureTold.Ends;
                    heard(told);
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
            {
                Console.Error.WriteLine($"The link to the agent broke: {ex.Message}");
                await Task.Delay(1000, _ending.Token).ContinueWith(_ => { }, TaskScheduler.Default).ConfigureAwait(false);
            }

            if (records)
                heard(new CaptureTold(CaptureTold.Ends));
        }
    }

    public void Dispose() => _ending.Cancel();
}
