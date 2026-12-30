using System.Formats.Tar;
using System.IO.Compression;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.App;
using TheKrystalShip.Desktop.Linux.Common;
using TheKrystalShip.Desktop.Linux.Common.Gtk;
using TheKrystalShip.Desktop.Stop;

namespace Desktop.Tests;

[SupportedOSPlatform("linux")]
public sealed class LinuxAppTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("app-").FullName;

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void The_largest_card_is_the_one_a_model_runs_on()
    {
        Machine.CardIn("NVIDIA GeForce GT 1030, 2048, 580.95.05\nNVIDIA GeForce RTX 3060, 12288, 590.48.01\n").Should().Be(new GraphicsCard("NVIDIA GeForce RTX 3060", 12L << 30, Nvidia: true, Driver: 590));
        Machine.CardIn("NVIDIA-SMI has failed because it couldn't communicate with the NVIDIA driver.\n").Should().BeNull();
        Machine.FreeIn("MemTotal:       16114040 kB\nMemFree:         1000000 kB\nMemAvailable:   13000000 kB\n").Should().Be(13_000_000L * 1024);
    }

    [LinuxFact]
    public void A_secret_is_read_by_the_person_alone_and_gone_with_its_file()
    {
        var (secrets, file) = (new Secrets(), Path.Combine(_folder, "homes", "remote", "key"));

        secrets.Read(file).Should().BeNull();
        secrets.Write(file, "one");
        secrets.Write(file, "another");

        secrets.Read(file).Should().Be("another");
        File.GetUnixFileMode(file).Should().Be(UnixFileMode.UserRead | UnixFileMode.UserWrite);
    }

    [LinuxFact]
    public async Task The_stop_given_in_the_app_is_pulled_in_the_agent()
    {
        var place = Path.Combine(_folder, "stop");
        StopSocket.Give(place);
        var stop = new EmergencyStop(TimeProvider.System, () => { });
        var pulled = new TaskCompletionSource();
        stop.Pulled += pulled.SetResult;
        using var heard = new StopSocket(stop, place);

        StopSocket.Give(place);

        await pulled.Task.WaitAsync(TimeSpan.FromSeconds(10));
    }

    [LinuxFact]
    public void An_archive_keeps_its_programs_startable_and_the_short_names_of_its_libraries()
    {
        var from = Path.Combine(_folder, "engine.tar.gz");
        using (var tar = new TarWriter(new GZipStream(File.Create(from), CompressionMode.Compress)))
        {
            void Entry(string name, TarEntryType type, string? link = null, UnixFileMode mode = UnixFileMode.UserRead) =>
                tar.WriteEntry(link is null ? new PaxTarEntry(type, name) { DataStream = new MemoryStream([1]), Mode = mode } : new PaxTarEntry(type, name) { LinkName = link });
            Entry("one/server", TarEntryType.RegularFile, mode: UnixFileMode.UserRead | UnixFileMode.UserExecute);
            Entry("one/lib.so.1", TarEntryType.RegularFile);
            Entry("one/lib.so", TarEntryType.SymbolicLink, "lib.so.1");
            Entry("one/away", TarEntryType.SymbolicLink, "../../../etc/passwd");
        }

        var to = Path.Combine(_folder, "there");
        Archive.Unpack(from, new RemoteFile("", "engine.tar.gz", "", 0, "") { Take = "one" }, to);

        Directory.GetFiles(to).Select(Path.GetFileName).Should().BeEquivalentTo("server", "lib.so.1", "lib.so");
        File.GetUnixFileMode(Path.Combine(to, "server")).Should().HaveFlag(UnixFileMode.UserExecute);
        File.GetUnixFileMode(Path.Combine(to, "lib.so.1")).Should().NotHaveFlag(UnixFileMode.UserExecute);
        File.ReadAllBytes(Path.Combine(to, "lib.so")).Should().Equal(1);
    }
}

/// <summary>A test of what only a Linux has: rights of files, sockets that are files, links. Elsewhere it is passed over.</summary>
internal sealed class LinuxFactAttribute : FactAttribute
{
    public LinuxFactAttribute()
    {
        if (!OperatingSystem.IsLinux())
            Skip = "Only on Linux";
    }
}
