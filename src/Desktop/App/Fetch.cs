using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;

namespace TheKrystalShip.Desktop.App;

/// <summary>Gets one file: goes on from what is there of it, and puts it in its place only when it is whole and the one that was meant.</summary>
public sealed class Fetch(HttpClient http)
{
    /// <summary>The ending of a file, and of a folder, that is not whole yet.</summary>
    public const string Unfinished = ".part";

    /// <summary>How it is said that what came is another file than the one that was meant.</summary>
    public const string NotMeant = " is not the file that was meant.";

    /// <param name="got">Told how much of the file is there, as it comes.</param>
    /// <exception cref="HttpRequestException">It could not be got; what came of it stays.</exception>
    /// <exception cref="InvalidDataException">What came is not the file that was meant; it is gone.</exception>
    public async Task GetAsync(RemoteFile file, string to, Action<long> got, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(to)!);
        var part = to + Unfinished;
        string digest;
        await using (var there = new FileStream(part, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.Read, 1 << 20, useAsync: true))
        {
            if (there.Length > file.Bytes)
                there.SetLength(0);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[1 << 20];
            int read;
            while ((read = await there.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                hash.AppendData(buffer, 0, read);
            var held = there.Length;
            got(held);

            if (held < file.Bytes)
            {
                using var ask = new HttpRequestMessage(HttpMethod.Get, file.Address);
                if (held > 0)
                    ask.Headers.Range = new RangeHeaderValue(held, null);
                using var answer = await http.SendAsync(ask, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
                answer.EnsureSuccessStatusCode();
                // A server that does not go on sends the whole file again.
                if (held > 0 && answer.StatusCode != HttpStatusCode.PartialContent)
                {
                    there.SetLength(0);
                    hash.GetHashAndReset();
                    held = 0;
                }

                await using var from = await answer.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
                while ((read = await ReadAsync(from, buffer, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    held += read;
                    if (held > file.Bytes)
                        break;
                    await there.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                    hash.AppendData(buffer, 0, read);
                    got(held);
                }

                if (held < file.Bytes)
                    throw new HttpRequestException("The connection ended before the file did.");
            }

            digest = Convert.ToHexStringLower(hash.GetHashAndReset());
        }

        if (digest != file.Sha256)
        {
            File.Delete(part);
            throw new InvalidDataException(file.Name + NotMeant);
        }

        File.Move(part, to, overwrite: true);
    }

    /// <summary>Deletes a file and what is there of one that is not whole, where they are there at all.</summary>
    public static void Delete(string file)
    {
        if (!Directory.Exists(Path.GetDirectoryName(file)))
            return;
        File.Delete(file);
        File.Delete(file + Unfinished);
    }

    // A connection that is lost without a word would be waited for without end.
    private static async Task<int> ReadAsync(Stream from, byte[] buffer, CancellationToken cancellationToken)
    {
        using var patience = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        patience.CancelAfter(TimeSpan.FromSeconds(30));
        try
        {
            return await from.ReadAsync(buffer, patience.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException || (ex is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            throw new HttpRequestException("The connection was lost.", ex);
        }
    }
}
