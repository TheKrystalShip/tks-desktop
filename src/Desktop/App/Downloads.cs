using System.Formats.Tar;
using System.IO.Compression;

namespace TheKrystalShip.Desktop.App;

/// <summary>How far a part has come.</summary>
public sealed record PartStanding(string Id, string Name, long Bytes, long Got)
{
    public bool Done => Got >= Bytes;
}

/// <summary>How the downloads stand.</summary>
/// <param name="Problem">Why they stopped; null while they go on, and when the person stopped them.</param>
public sealed record DownloadStanding(IReadOnlyList<PartStanding> Parts, bool Running, string? Problem)
{
    public static DownloadStanding None { get; } = new([], false, null);
}

/// <summary>Gets parts one after the other into the folder of a <see cref="Selection"/>. What was got of one stays when it stops, and the next start goes on from there.</summary>
/// <param name="fetch">Gets a file.</param>
/// <param name="changed">Told at each change, from any thread; <see cref="Standing"/> says how it stands.</param>
public sealed class Downloads(Fetch fetch, Action changed)
{
    private sealed record Wanted(Part Part, Selection Into)
    {
        public long[] Got { get; } = new long[Part.Files.Count];

        public bool Done { get; set; }
    }

    private readonly Lock _gate = new();
    private readonly List<Wanted> _wanted = [];
    private CancellationTokenSource? _run;
    private string? _problem;

    public DownloadStanding Standing
    {
        get
        {
            lock (_gate)
                return new([.. _wanted.Select(w => new PartStanding(w.Part.Id, w.Part.Name, w.Part.Bytes, w.Done ? w.Part.Bytes : Math.Min(w.Got.Sum(), w.Part.Bytes - 1)))], _run is not null, _problem);
        }
    }

    /// <summary>Adds parts to what is got, and goes on.</summary>
    public void Get(IReadOnlyList<Part> parts, Selection into)
    {
        lock (_gate)
            foreach (var part in parts.Where(p => _wanted.All(w => w.Part.Id != p.Id || w.Done)))
            {
                _wanted.RemoveAll(w => w.Part.Id == part.Id);
                var wanted = new Wanted(part, into);
                for (var i = 0; i < part.Files.Count; i++)
                    wanted.Got[i] = Held(into.At(part.Files[i]));
                _wanted.Add(wanted);
            }

        Resume();
    }

    /// <summary>Goes on with what is not whole.</summary>
    public void Resume()
    {
        lock (_gate)
        {
            if (_run is not null)
                return;
            _problem = null;
            _run = new CancellationTokenSource();
            _ = Task.Run(() => RunAsync(_run));
        }

        changed();
    }

    /// <summary>Stops, and keeps what came.</summary>
    public void Pause()
    {
        lock (_gate)
        {
            _run?.Cancel();
            _run = null;
            _problem = null;
        }

        changed();
    }

    /// <summary>Gives a part up. What came of it is deleted, once nothing writes to it.</summary>
    public async Task GiveUpAsync(string id)
    {
        Wanted? given;
        Task ended;
        lock (_gate)
        {
            given = _wanted.FirstOrDefault(w => w.Part.Id == id && !w.Done);
            if (given is null)
                return;
            _wanted.Remove(given);
            _run?.Cancel();
            _run = null;
            ended = _ended;
        }

        await ended.ConfigureAwait(false);
        foreach (var file in given.Part.Files)
            Fetch.Delete(given.Into.At(file));
        bool more;
        lock (_gate)
            more = _wanted.Any(w => !w.Done);
        if (more)
            Resume();
        else
            changed();
    }

    private Task _ended = Task.CompletedTask;

    private async Task RunAsync(CancellationTokenSource run)
    {
        Task before;
        var ended = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_gate)
            (before, _ended) = (_ended, ended.Task);
        // The run before may still be closing the file this one goes on with.
        await before.ConfigureAwait(false);
        try
        {
            while (Next() is { } wanted)
            {
                for (var i = 0; i < wanted.Part.Files.Count; i++)
                {
                    var (file, at) = (wanted.Part.Files[i], i);
                    var to = wanted.Into.At(file);
                    if (!wanted.Into.Has(file))
                        await fetch.GetAsync(file, to, bytes => Got(wanted, at, bytes), run.Token).ConfigureAwait(false);
                    Got(wanted, at, file.Bytes);
                }

                if (wanted.Part.Into is { } unpacked)
                    Unpack(wanted.Part, unpacked, wanted.Into);
                lock (_gate)
                    wanted.Done = true;
                changed();
            }

            Stopped(run, null);
        }
        catch (OperationCanceledException) when (run.IsCancellationRequested)
        {
            // The person stopped it, who has been told so.
        }
        catch (Exception ex)
        {
            const int diskFull = unchecked((int)0x80070070);
            Stopped(run, ex switch
            {
                HttpRequestException => "No connection",
                { HResult: diskFull } => "The disk is full",
                _ => ex.Message,
            });
        }
        finally
        {
            ended.SetResult();
        }

        Wanted? Next()
        {
            run.Token.ThrowIfCancellationRequested();
            lock (_gate)
                return _wanted.FirstOrDefault(w => !w.Done);
        }
    }

    private void Stopped(CancellationTokenSource run, string? problem)
    {
        lock (_gate)
        {
            if (_run != run)
                return;
            (_run, _problem) = (null, problem);
        }

        changed();
    }

    private void Got(Wanted wanted, int file, long bytes)
    {
        lock (_gate)
            wanted.Got[file] = bytes;
        changed();
    }

    private static long Held(string file) =>
        new FileInfo(file) is { Exists: true } whole ? whole.Length : new FileInfo(file + Fetch.Unfinished) is { Exists: true } part ? part.Length : 0;

    // It stands in its folder whole or not at all: a program without its libraries ends as it starts.
    private static void Unpack(Part part, Unpacked unpacked, Selection into)
    {
        var whole = Path.Combine(into.Folder, unpacked.Folder);
        var half = whole + Fetch.Unfinished;
        if (Directory.Exists(half))
            Directory.Delete(half, recursive: true);
        Directory.CreateDirectory(half);
        foreach (var file in part.Files)
        {
            var from = into.At(file);
            switch (Path.GetExtension(file.Name))
            {
                case ".zip":
                    ZipFile.ExtractToDirectory(from, half);
                    break;
                case ".tgz":
                    var folder = Directory.CreateDirectory(Path.Combine(half, Path.GetFileNameWithoutExtension(file.Name))).FullName;
                    using (var packed = new GZipStream(File.OpenRead(from), CompressionMode.Decompress))
                        TarFile.ExtractToDirectory(packed, folder, overwriteFiles: false);
                    break;
                default:
                    File.Copy(from, Path.Combine(half, file.Name));
                    break;
            }
        }

        Selection.Name(half, unpacked.Release);
        if (Directory.Exists(whole))
            Directory.Delete(whole, recursive: true);
        Directory.Move(half, whole);
        foreach (var file in part.Files)
            File.Delete(into.At(file));
    }
}
