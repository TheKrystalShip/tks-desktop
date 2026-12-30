using System.Buffers.Binary;
using System.Net.Sockets;
using System.Text;

using TheKrystalShip.Desktop.Waiting;

namespace TheKrystalShip.Desktop.Linux.Common;

/// <summary>The person's documents that CUPS prints, asked for as every program that prints asks it (IPP, RFC 8011).</summary>
internal sealed class CupsJobs : IPrinting
{
    private const string Socket = "/run/cups/cups.sock";
    private const ushort GetJobs = 0x000A, GetJob = 0x0009, GetPrinter = 0x000B;
    private const byte OfJob = 2, OfPrinter = 4;
    private const byte Whole = 0x21, Yes = 0x22, Name = 0x42, Keyword = 0x44, Address = 0x45, Letters = 0x47, Language = 0x48;

    private const string All = "ipp://localhost/";

    private readonly HttpClient _http = new(new SocketsHttpHandler
    {
        ConnectCallback = async (_, token) =>
        {
            var socket = new System.Net.Sockets.Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            await socket.ConnectAsync(new UnixDomainSocketEndPoint(Socket), token);
            return new NetworkStream(socket, ownsSocket: true);
        },
    }) { Timeout = TimeSpan.FromSeconds(2) };

    public IReadOnlyList<Printout> Now() => Of(
        Ask(Question(GetJobs, All, (Keyword, "which-jobs", ["not-completed"]), (Yes, "my-jobs", ["1"]), (Keyword, "requested-attributes", ["job-id", "job-name", "job-printer-uri", "job-state"]))),
        printer => Ask(Question(GetPrinter, printer, (Keyword, "requested-attributes", ["printer-state", "printer-state-reasons"]))));

    public bool Failed(string id)
    {
        const int cancelled = 7, broken = 8;
        return Read(Ask(Question(GetJob, All, (Whole, "job-id", [id]), (Keyword, "requested-attributes", ["job-state"])))) is [var job, ..] && Number(job, "job-state") is cancelled or broken;
    }

    /// <summary>The documents of an answer.</summary>
    /// <param name="printer">The answer of a printer to how it stands, by its address: a document says nothing of what holds it up.</param>
    internal static IReadOnlyList<Printout> Of(byte[] answer, Func<string, byte[]> printer)
    {
        var troubles = new Dictionary<string, string?>(StringComparer.Ordinal);
        return [.. Read(answer).Where(j => Number(j, "job-id") is not null).Select(j => new Printout(
            Number(j, "job-id")!.Value.ToString(System.Globalization.CultureInfo.InvariantCulture), Text(j, "job-name") is { Length: > 0 } name ? name : "A document",
            Uri.UnescapeDataString((Text(j, "job-printer-uri") ?? "").Split('/')[^1]), Number(j, "job-state") is Held ? "Printing is paused" : Of(Text(j, "job-printer-uri"))))];

        string? Of(string? address) => address is null ? null : troubles.TryGetValue(address, out var known) ? known : troubles[address] = Read(printer(address), OfPrinter) is [var its, ..] ? Trouble(its) : null;
    }

    private const int Held = 4, Stopped = 5;

    private static string? Trouble(Dictionary<string, List<byte[]>> printer)
    {
        // Each has a word behind it for how bad it is: media-empty-error, toner-low-warning.
        var reasons = (printer.GetValueOrDefault("printer-state-reasons") ?? []).Select(Encoding.UTF8.GetString).Where(r => !r.EndsWith("-report", StringComparison.Ordinal)).ToList();
        bool Says(params string[] any) => reasons.Exists(r => any.Any(a => r.StartsWith(a, StringComparison.Ordinal)));
        return Says("media-empty", "media-needed") ? "The printer is out of paper"
            : Says("media-jam") ? "Paper is stuck in the printer"
            : Says("offline", "connecting-to-device", "timed-out") ? "The printer is offline"
            : Says("cover-open", "door-open", "interlock-open") ? "The printer is open"
            : Says("toner-empty", "marker-supply-empty") ? "The printer is out of ink"
            : Says("paused", "moving-to-paused", "stopped") || Number(printer, "printer-state") is Stopped ? "Printing is paused" : null;
    }

    private byte[] Ask(byte[] question)
    {
        if (!File.Exists(Socket))
            return [];
        try
        {
            using var asked = new HttpRequestMessage(HttpMethod.Post, "http://localhost/") { Content = new ByteArrayContent(question) { Headers = { { "Content-Type", "application/ipp" } } } };
            using var answer = _http.Send(asked);
            using var body = new MemoryStream();
            answer.Content.ReadAsStream().CopyTo(body);
            return body.ToArray();
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or OperationCanceledException)
        {
            // It is starting, or it has just stopped.
            return [];
        }
    }

    private static byte[] Question(ushort what, string of, params (byte Type, string Name, string[] Values)[] with)
    {
        using var to = new MemoryStream();
        Two(0x0200);
        Two(what);
        to.Write([0, 0, 0, 1, 1]);
        foreach (var (type, name, values) in ((byte, string, string[])[])[(Letters, "attributes-charset", ["utf-8"]), (Language, "attributes-natural-language", ["en"]), (Address, "printer-uri", [of]), .. Ordered()])
            for (var i = 0; i < values.Length; i++)
            {
                to.WriteByte(type);
                // Another value of the same is one without a name.
                Said(Encoding.ASCII.GetBytes(i == 0 ? name : ""));
                var number = new byte[4];
                if (type == Whole)
                    BinaryPrimitives.WriteInt32BigEndian(number, int.Parse(values[i], System.Globalization.CultureInfo.InvariantCulture));
                Said(type switch { Whole => number, Yes => [1], _ => Encoding.UTF8.GetBytes(values[i]) });
            }

        to.WriteByte(3);
        return to.ToArray();

        // Which document stands before who asks.
        IEnumerable<(byte, string, string[])> Ordered() => [.. with.Where(w => w.Type == Whole), (Name, "requesting-user-name", [Environment.UserName]), .. with.Where(w => w.Type != Whole)];

        void Two(int number) => to.Write([(byte)(number >> 8), (byte)number]);

        void Said(byte[] value)
        {
            Two(value.Length);
            to.Write(value);
        }
    }

    // The documents or the printers of an answer, each by the names of what is said of it.
    private static List<Dictionary<string, List<byte[]>>> Read(byte[] answer, byte of = OfJob)
    {
        const byte end = 3, groups = 0x10;
        var (all, last, at) = (new List<Dictionary<string, List<byte[]>>>(), "", 8);
        var wanted = false;
        while (at < answer.Length && answer[at] != end)
        {
            var type = answer[at++];
            if (type < groups)
            {
                wanted = type == of;
                if (wanted)
                    all.Add(new(StringComparer.Ordinal));
                continue;
            }

            if (Next() is not { } name || Next() is not { } value)
                break;
            last = name.Length > 0 ? Encoding.ASCII.GetString(name) : last;
            if (!wanted)
                continue;
            if (!all[^1].TryGetValue(last, out var values))
                all[^1][last] = values = [];
            values.Add(value);
        }

        return all;

        byte[]? Next()
        {
            if (at + 2 > answer.Length || at + 2 + BinaryPrimitives.ReadUInt16BigEndian(answer.AsSpan(at)) is var to && to > answer.Length)
                return null;
            var part = answer[(at + 2)..to];
            at = to;
            return part;
        }
    }

    private static int? Number(Dictionary<string, List<byte[]>> job, string name) => job.GetValueOrDefault(name) is [{ Length: 4 } value, ..] ? BinaryPrimitives.ReadInt32BigEndian(value) : null;

    private static string? Text(Dictionary<string, List<byte[]>> job, string name) => job.GetValueOrDefault(name) is [var value, ..] ? Encoding.UTF8.GetString(value) : null;
}
