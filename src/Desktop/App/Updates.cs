using System.Net;
using System.Security.Cryptography;
using System.Text.Json;

namespace TheKrystalShip.Desktop.App;

/// <summary>A version of the app, as its release tells of it in <see cref="Updates.File"/>.</summary>
/// <param name="Setup">Its setup program.</param>
/// <param name="Parts">Everything that version gets by itself, so that what it needs can be here before it is.</param>
public sealed record Release(string Version, RemoteFile Setup, IReadOnlyList<Part> Parts)
{
    /// <summary>What a setup program says of its version, for the build: the file is held against it.</summary>
    /// <param name="setup">The setup program, as it is going to be published.</param>
    public static Release Of(string version, string setup)
    {
        using var file = System.IO.File.OpenRead(setup);
        var name = Path.GetFileName(setup);
        return new(version, new("", name, $"{Updates.Releases}/download/v{version}/{name}", file.Length, Convert.ToHexStringLower(SHA256.HashData(file))), Part.All);
    }
}

/// <summary>How the app stands to its newest version.</summary>
/// <param name="State">One of <see cref="Updates"/>'s.</param>
/// <param name="Version">The newer one; null where none is known.</param>
/// <param name="Bytes">All that is to be got for it.</param>
/// <param name="Checked">When it was asked for last and there was an answer.</param>
/// <param name="Problem">What went wrong with what the person asked for.</param>
public sealed record UpdateStanding(string State, string? Version = null, long Bytes = 0, long Got = 0, DateTimeOffset? Checked = null, string? Problem = null);

/// <summary>
/// Asks for a newer version of the app, gets it when the person says so, and has it ready for the next start. What is not signed with the organization's own key is not taken, whoever put
/// it on the releases page. It rests on nothing else of the app, so a version in which something does not work can still get the next one.
/// </summary>
/// <param name="folder">Where a version waits until it is installed.</param>
/// <param name="here">The version that runs.</param>
/// <param name="wants">What of a version's parts this computer uses and has not, and the folder they are kept in until then.</param>
/// <param name="changed">Told at each change, from any thread; <see cref="Standing"/> says how it stands.</param>
public sealed class Updates(HttpClient http, string folder, Version here, Func<Release, (IReadOnlyList<Part> Parts, Selection Into)> wants, TimeProvider clock, Action changed)
{
    public const string Current = "current", Checking = "checking", Available = "available", Getting = "getting", Ready = "ready";

    public const string NoConnection = "No connection", NotGenuine = "The download was not genuine and was deleted", NotInstalled = "It could not be installed";

    /// <summary>What a release says of itself, and beside it its signature.</summary>
    public const string File = "update.json", Signature = File + ".sig";

    public const string Releases = "https://github.com/TheKrystalShip/tks-desktop/releases";

    /// <summary>The file in the app's folder that its setup program takes away first and puts there last (<c>deploy/windows/setup.iss</c>).</summary>
    public const string Whole = "installed";

    // Written before a setup program is started: a version that is still not here after it is not tried again by itself.
    private const string Tried = "tried";

    /// <summary>The public half of the key <c>scripts/release.sh</c> signs with.</summary>
    public string Key { get; init; } = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAE7YqXLblUcqt1jibHoWBqCGKjOly+7Js4qRXSOAaFmb25xgSq9JYMSJWQsZwemSO32AsMFxObpwRv7++QE9Jk3g==";

    /// <summary>Where the newest release's files are.</summary>
    public string Address { get; init; } = Releases + "/latest/download/";

    private readonly Lock _gate = new();
    private Release? _newer;
    private (byte[] Told, byte[] Signature) _as;
    private Downloads? _downloads;
    private UpdateStanding _standing = new(Current);
    private bool _asking;

    public UpdateStanding Standing
    {
        get
        {
            lock (_gate)
                return _standing;
        }
    }

    /// <summary>The page of the newer version.</summary>
    public string? Page => Standing.Version is { } version ? $"{Releases}/tag/v{version}" : null;

    /// <summary>
    /// Takes up what an earlier run left: a version that is ready, and none that is here by now. Answers the setup program to start before anything else: of a version that has not been tried
    /// yet, or of any while the app is not whole, which is how one that was cut off is made good.
    /// </summary>
    /// <param name="whole">Whether a setup program has done all of its work here (<see cref="Whole"/>).</param>
    public string? Begin(bool whole)
    {
        if (!Directory.Exists(folder))
            return null;
        try
        {
            byte[] told = System.IO.File.ReadAllBytes(In(File)), signature = System.IO.File.ReadAllBytes(In(Signature));
            if (Read(told, signature) is { } left && (IsNewer(left) || !whole && Version.TryParse(left.Version, out var cut) && cut == here))
            {
                var tried = System.IO.File.Exists(In(Tried)) && System.IO.File.ReadAllText(In(Tried)) == left.Version;
                (_newer, _as) = (left, (told, signature));
                if (IsWhole(left))
                {
                    _standing = new(Ready, left.Version, Problem: tried ? NotInstalled : null);
                    return tried && whole ? null : In(SetupOf(left));
                }

                _standing = new(Available, left.Version, Size(left));
                return null;
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // None is whole. What there is of its setup program is gone on from.
            return null;
        }

        Try(() =>
        {
            // The setup program that starts this version may still be ending. It goes first, so that what tells of it is there until it is gone.
            foreach (var setup in Directory.GetFiles(folder, "*.exe"))
                System.IO.File.Delete(setup);
            Directory.Delete(folder, recursive: true);
        });
        return null;
    }

    /// <summary>Asks whether there is a newer version. While one is being got or is ready it does not.</summary>
    /// <param name="pressed">The person asked, and is told when there is no answer.</param>
    /// <returns>Whether there was an answer, or none was needed.</returns>
    public async Task<bool> CheckAsync(bool pressed, CancellationToken cancellationToken)
    {
        UpdateStanding before;
        lock (_gate)
        {
            before = _standing;
            if (_asking || before.State is Getting or Ready)
                return true;
            _asking = true;
            if (pressed || before.State == Current)
                _standing = before with { State = Checking, Problem = null };
        }

        changed();
        UpdateStanding now;
        var answered = true;
        try
        {
            using var patience = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            patience.CancelAfter(TimeSpan.FromSeconds(30));
            var told = await http.GetByteArrayAsync(Address + File, patience.Token).ConfigureAwait(false);
            var signature = await http.GetByteArrayAsync(Address + Signature, patience.Token).ConfigureAwait(false);
            if (Read(told, signature) is not { } release)
            {
                DesktopApp.Log("The newest release is not signed as it should be, and is passed over");
                now = before with { State = Current, Version = null, Problem = pressed ? "The answer was not genuine" : null };
            }
            else if (IsNewer(release))
            {
                lock (_gate)
                    (_newer, _as) = (release, (told, signature));
                now = new(Available, release.Version, Size(release), Checked: clock.GetUtcNow());
            }
            else
            {
                now = new(Current, Checked: clock.GetUtcNow());
            }
        }
        catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.NotFound)
        {
            // A release that tells nothing of itself is none to update to.
            now = new(Current, Checked: clock.GetUtcNow());
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            answered = false;
            now = before with { Problem = pressed ? NoConnection : before.Problem };
        }

        lock (_gate)
            (_standing, _asking) = (now, false);
        changed();
        return answered;
    }

    /// <summary>Gets the newer version, and whatever it needs that is not here. What came of it before is gone on from.</summary>
    public void Get()
    {
        Downloads downloads;
        Release release;
        lock (_gate)
        {
            if (_newer is not { } newer || _standing.State != Available)
                return;
            release = newer;
            _standing = new(Getting, release.Version, Size(release), 0, _standing.Checked);
            Downloads? mine = null;
            mine = _downloads = downloads = new Downloads(new Fetch(http), () => Stand(mine!));
        }

        Try(() =>
        {
            foreach (var left in Directory.Exists(folder) ? Directory.GetFiles(folder).Where(f => !Path.GetFileName(f).StartsWith(SetupOf(release), StringComparison.Ordinal)) : [])
                System.IO.File.Delete(left);
        });
        var (parts, into) = wants(release);
        // An archive is only unpacked once the version that uses it is here.
        downloads.Get([
            .. parts.Select(p => (p with { Into = null }, into)),
            (new Part("setup", "Setup", [release.Setup with { Folder = "", Name = SetupOf(release) }]), new Selection(folder, "", "", Selection.None)),
        ]);
        changed();
    }

    /// <summary>Stops getting it, and keeps what came.</summary>
    public void Stop()
    {
        lock (_gate)
        {
            if (_standing.State != Getting)
                return;
            _standing = _standing with { State = Available };
        }

        _downloads?.Pause();
        changed();
    }

    /// <summary>The setup program of the version that is ready, held against its digest once more; null when there is none, or it is not what was got.</summary>
    public string? Take()
    {
        if (Standing is not { State: Ready } || _newer is not { } release)
            return null;
        if (IsWhole(release))
        {
            Try(() => System.IO.File.WriteAllText(In(Tried), release.Version));
            return In(SetupOf(release));
        }

        Try(() => System.IO.File.Delete(In(SetupOf(release))));
        lock (_gate)
            _standing = new(Available, release.Version, Size(release), Problem: NotGenuine);
        changed();
        return null;
    }

    private void Stand(Downloads downloads)
    {
        lock (_gate)
        {
            if (downloads != _downloads || _standing.State != Getting || _newer is not { } release)
                return;
            var stands = downloads.Standing;
            _standing = _standing with { Bytes = stands.Parts.Sum(p => p.Bytes), Got = stands.Parts.Sum(p => p.Got) };
            if (stands.Problem is { } problem)
            {
                _standing = _standing with { State = Available, Problem = problem.EndsWith(Fetch.NotMeant, StringComparison.Ordinal) ? NotGenuine : problem };
            }
            else if (stands is { Running: false } && stands.Parts.All(p => p.Done))
            {
                try
                {
                    // Its word is kept with it: what is started next time is held against it anew.
                    System.IO.File.Delete(In(Tried));
                    System.IO.File.WriteAllBytes(In(File), _as.Told);
                    System.IO.File.WriteAllBytes(In(Signature), _as.Signature);
                    _standing = new(Ready, release.Version, Checked: _standing.Checked);
                }
                catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                {
                    _standing = _standing with { State = Available, Problem = ex.Message };
                }
            }
        }

        changed();
    }

    /// <summary>What a release says of itself; null when it is not signed with the key, or does not read.</summary>
    private Release? Read(byte[] told, byte[] signature)
    {
        using var key = ECDsa.Create();
        key.ImportSubjectPublicKeyInfo(Convert.FromBase64String(Key), out _);
        try
        {
            return key.VerifyData(told, signature, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence) ? JsonSerializer.Deserialize(told, AppJson.Default.Release) : null;
        }
        catch (Exception ex) when (ex is JsonException or CryptographicException)
        {
            return null;
        }
    }

    private bool IsNewer(Release release) => Version.TryParse(release.Version, out var version) && version > here;

    private bool IsWhole(Release release)
    {
        if (!System.IO.File.Exists(In(SetupOf(release))))
            return false;
        using var file = System.IO.File.OpenRead(In(SetupOf(release)));
        return file.Length == release.Setup.Bytes && Convert.ToHexStringLower(SHA256.HashData(file)) == release.Setup.Sha256;
    }

    private long Size(Release release) => release.Setup.Bytes + wants(release).Parts.Sum(p => p.Bytes);

    // By its version, so that what came of an older one is not gone on from.
    private static string SetupOf(Release release) => $"setup-{Version.Parse(release.Version)}.exe";

    private string In(string name) => Path.Combine(folder, name);

    private static void Try(Action what)
    {
        try
        {
            what();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            DesktopApp.Log("The update: " + ex.Message);
        }
    }
}
