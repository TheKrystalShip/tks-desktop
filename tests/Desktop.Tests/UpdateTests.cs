using System.Net;
using System.Security.Cryptography;
using System.Text.Json;

using TheKrystalShip.Desktop.App;

namespace Desktop.Tests;

/// <summary>How the app comes to a newer version of itself.</summary>
public sealed class UpdateTests : IDisposable
{
    private const string Site = "https://site.test/";

    private readonly string _folder = Directory.CreateTempSubdirectory("tks-desktop-update-").FullName;
    private readonly ECDsa _ours = ECDsa.Create(ECCurve.NamedCurves.nistP256), _theirs = ECDsa.Create(ECCurve.NamedCurves.nistP256);
    private readonly Files _site = new();
    private readonly byte[] _setup = [.. Enumerable.Range(0, 5000).Select(i => (byte)(i * 7))], _speech = [.. Enumerable.Range(0, 900).Select(i => (byte)(i * 3))];

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
        _ours.Dispose();
        _theirs.Dispose();
    }

    private sealed class Files : HttpMessageHandler
    {
        public Dictionary<string, byte[]> There { get; } = [];
        public bool Away { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (Away)
                throw new HttpRequestException("away");
            if (!There.TryGetValue(request.RequestUri!.ToString(), out var bytes))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            var from = (int)(request.Headers.Range?.Ranges.Single().From ?? 0);
            return Task.FromResult(new HttpResponseMessage(from > 0 ? HttpStatusCode.PartialContent : HttpStatusCode.OK) { Content = new ByteArrayContent(bytes[from..]) });
        }
    }

    private Selection Here => new(Path.Combine(_folder, "models"), "gemma-4-12b", "whisper-small", "smart-turn");

    private RemoteFile Offer(string name, byte[] bytes)
    {
        _site.There[Site + name] = bytes;
        return new("", name, Site + name, bytes.Length, Convert.ToHexStringLower(SHA256.HashData(bytes)));
    }

    private Part Speech => new("speech-new", "Speech", [Offer("speech.zip", _speech)], new("speech-new", "9", "a.exe")) { Needed = true };

    private void Released(string version, ECDsa? by = null)
    {
        var told = JsonSerializer.SerializeToUtf8Bytes(new Release(version, Offer("Setup.exe", _setup), [Speech]), AppJson.Default.Release);
        _site.There[Site + Updates.File] = told;
        _site.There[Site + Updates.Signature] = (by ?? _ours).SignData(told, HashAlgorithmName.SHA256, DSASignatureFormat.Rfc3279DerSequence);
    }

    private string Waits => Path.Combine(_folder, "update");

    private Updates At(string version, Action? changed = null) =>
        new(new HttpClient(_site), Waits, Version.Parse(version), release => (Here.Wants(release.Parts), Here.Next(release.Version)), TimeProvider.System, changed ?? (() => { }))
        {
            Key = Convert.ToBase64String(_ours.ExportSubjectPublicKeyInfo()), Address = Site,
        };

    private static async Task<Updates> GotAsync(Func<Action, Updates> make)
    {
        var over = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        Updates? updates = null;
        updates = make(() =>
        {
            if (updates?.Standing.State is Updates.Ready || updates?.Standing.Problem is not null)
                over.TrySetResult();
        });
        (await updates.CheckAsync(pressed: true, CancellationToken.None)).Should().BeTrue();
        updates.Standing.State.Should().Be(Updates.Available);
        updates.Get();
        await over.Task;
        return updates;
    }

    [Fact]
    public async Task A_newer_version_is_offered_got_with_what_it_needs_and_installed_once_the_next_time_the_app_opens()
    {
        Released("1.3.0");
        var updates = await GotAsync(changed => At("1.2.9", changed));

        updates.Standing.Should().BeEquivalentTo(new { State = Updates.Ready, Version = "1.3.0", Problem = (string?)null });
        File.Exists(Path.Combine(Here.Folder, "tks-next", "1.3.0", "speech.zip")).Should().BeTrue("it is there before the version that uses it");

        var next = At("1.2.9");
        next.Begin(whole: true).Should().NotBeNull();
        File.ReadAllBytes(next.Take()!).Should().Equal(_setup);

        // The setup program was started, and the app is the old one all the same.
        var again = At("1.2.9");
        again.Begin(whole: true).Should().BeNull("an app that installs at every start never opens");
        again.Standing.Should().BeEquivalentTo(new { State = Updates.Ready, Problem = Updates.NotInstalled });
        again.Take().Should().NotBeNull("the person may try it again");

        At("1.2.9").Begin(whole: false).Should().NotBeNull("the setup was cut off, and without it the app would not open any more");
        At("1.3.0").Begin(whole: false).Should().NotBeNull("the program was replaced already, and the rest was not");

        At("1.3.0").Begin(whole: true).Should().BeNull();
        Directory.Exists(Waits).Should().BeFalse("it is here");
    }

    [Fact]
    public async Task Nothing_is_taken_that_is_not_signed_with_our_key_or_is_not_newer()
    {
        var updates = At("1.3.0");
        Released("1.4.0", by: _theirs);
        await updates.CheckAsync(pressed: true, CancellationToken.None);
        (updates.Standing.State, updates.Standing.Version, updates.Standing.Problem).Should().Be((Updates.Current, null, "The answer was not genuine"));

        foreach (var version in new[] { "1.3.0", "1.2.40" })
        {
            Released(version);
            await updates.CheckAsync(pressed: true, CancellationToken.None);
            (updates.Standing.State, updates.Standing.Version, updates.Standing.Problem).Should().Be((Updates.Current, null, null));
        }

        _site.There.Clear();
        (await updates.CheckAsync(pressed: false, CancellationToken.None)).Should().BeTrue("a release that says nothing of itself is an answer");
        updates.Standing.State.Should().Be(Updates.Current);
    }

    [Fact]
    public async Task A_setup_program_that_was_changed_is_never_started()
    {
        Released("1.3.0");
        _site.There[Site + "Setup.exe"] = [.. _setup.Reverse()];
        var updates = await GotAsync(changed => At("1.2.9", changed));
        (updates.Standing.State, updates.Standing.Problem).Should().Be((Updates.Available, Updates.NotGenuine));
        updates.Take().Should().BeNull();

        _site.There[Site + "Setup.exe"] = _setup;
        updates = await GotAsync(changed => At("1.2.9", changed));
        await File.WriteAllBytesAsync(Directory.GetFiles(Waits, "*.exe").Single(), [.. _setup.Reverse()]);
        updates.Take().Should().BeNull("it was changed on this computer after it was got");
        updates.Standing.Problem.Should().Be(Updates.NotGenuine);
        At("1.2.9").Begin(whole: true).Should().BeNull();
    }

    [Fact]
    public async Task Without_a_connection_only_who_asked_is_told()
    {
        var updates = At("1.2.9");
        _site.Away = true;
        (await updates.CheckAsync(pressed: false, CancellationToken.None)).Should().BeFalse("so it is asked again soon");
        updates.Standing.Problem.Should().BeNull();
        await updates.CheckAsync(pressed: true, CancellationToken.None);
        (updates.Standing.State, updates.Standing.Problem).Should().Be((Updates.Current, Updates.NoConnection));

        _site.Away = false;
        Released("1.3.0");
        await updates.CheckAsync(pressed: false, CancellationToken.None);
        _site.Away = true;
        await updates.CheckAsync(pressed: false, CancellationToken.None);
        (updates.Standing.State, updates.Standing.Version).Should().Be((Updates.Available, "1.3.0"), "what is known stays known");
    }

    [Fact]
    public void Of_another_version_s_parts_only_those_are_got_that_this_computer_uses_and_has_not()
    {
        Part Named(string id, bool? card = null, bool needed = false) => new(id, id, [new("", id + ".zip", "https://x.test", 1, "")], new(id, "2", "a.exe")) { Card = card, Needed = needed };
        Part[] parts = [Named("new", needed: true), Named("new-card", card: true, needed: true), Named("engine", card: true), Named("engine", card: false), Named("gemma-4-12b"), Named("gemma-4-e2b"), Named("claude-code")];

        Here.Wants(parts).Select(p => (p.Id, p.Card)).Should().Equal(("new", null), ("new-card", true), ("engine", true), ("gemma-4-12b", null));
        (Here with { Cardless = true, Online = "claude-code" }).Wants(parts).Select(p => p.Id).Should().Equal("new", "claude-code");

        Directory.CreateDirectory(Path.Combine(Here.Folder, "new"));
        File.WriteAllText(Path.Combine(Here.Folder, "new", "a.exe"), "");
        Selection.Name(Path.Combine(Here.Folder, "new"), "2");
        Here.Wants(parts).Select(p => p.Id).Should().NotContain("new", "the same release is not got again");
    }

    [Fact]
    public void What_waits_for_this_version_is_put_in_its_place_and_what_waits_for_a_later_one_stays()
    {
        void Lies(string version, RemoteFile file)
        {
            var at = Here.Next(version).At(file);
            Directory.CreateDirectory(Path.GetDirectoryName(at)!);
            using var made = File.Create(at);
            made.SetLength(file.Bytes);
        }

        Lies("1.3.0", Catalog.Voice.File);
        Lies("1.4.0", Catalog.Turn[0].File);
        Here.TakeNext(new Version(1, 3, 0));

        (Here.Has(Catalog.Voice.File), Here.Has(Catalog.Turn[0].File)).Should().Be((true, false));
        Directory.GetDirectories(Path.Combine(Here.Folder, "tks-next")).Select(Path.GetFileName).Should().Equal("1.4.0");
        Here.TakeNext(new Version(1, 4, 0));
        Here.Has(Catalog.Turn[0].File).Should().BeTrue();
        Directory.Exists(Path.Combine(Here.Folder, "tks-next")).Should().BeFalse();
    }

    [Fact]
    public void A_file_of_settings_of_an_older_version_reads_whole()
    {
        var file = Path.Combine(_folder, "app.json");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "kept", "app-0.45.2.json"), file);

        var read = Remembered.Read(file);

        (read.Folder, read.Model, read.Hearing, read.Turn, read.Online, read.Monitor, read.SpeechRate, read.ChecksUpdates).Should().Be((@"D:\Models", "gemma-4-e4b", "whisper-base", "smart-turn", "claude-code", 2, 115, null));
        read.Agent("claude-code").Set.Should().Contain("model", "opus");
        read.MatchOf("bge-m3").Should().Be(0.61);
        read.Other.Should().BeEquivalentTo(new { Address = "http://192.168.1.5:8081", Model = "gemma4-12b" });
    }
}
