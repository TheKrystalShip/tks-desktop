using System.Diagnostics;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.App;
using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Linux.Common.Gtk;

/// <summary>What the settings ask of the person's desktop.</summary>
/// <param name="desktop">What the desktop calls itself (<c>XDG_CURRENT_DESKTOP</c>).</param>
[SupportedOSPlatform("linux")]
internal sealed class Person(string desktop) : IPerson
{
    // Those that start what stands in the autostart folder. A window manager alone, such as i3, starts nothing by itself.
    private static readonly string[] Starts = ["KDE", "GNOME", "XFCE", "X-Cinnamon", "MATE", "LXQt", "LXDE", "Budgie", "Unity", "Pantheon", "Deepin", "COSMIC"];

    private static string Home => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);

    private static string Entry => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "autostart", "tks-assistant.desktop");

    // Beside what the session has, the folders installers use that a session often lacks.
    public string SearchPath => string.Join(':', Path.Combine(Home, ".local/bin"), Path.Combine(Home, ".npm-global/bin"), Environment.GetEnvironmentVariable("PATH"), "/usr/local/bin");

    public bool? StartsAtSignIn
    {
        get => desktop.Split(':').Any(d => Starts.Contains(d, StringComparer.OrdinalIgnoreCase)) ? File.Exists(Entry) : null;
        set
        {
            if (value != true)
            {
                File.Delete(Entry);
                return;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(Entry)!);
            File.WriteAllText(Entry, $"[Desktop Entry]\nType=Application\nName=TKS Assistant\nExec=\"{Environment.ProcessPath}\"\nIcon={GtkApp.Picture}\nTerminal=false\n");
        }
    }

    public string MicrophoneBlocked => "The assistant cannot hear you: the system gave it no microphone. Look in the sound settings whether one is there, then start the assistant again.";

    public void OpenMicrophoneSettings()
    {
        foreach (var mixer in new[] { "pavucontrol", "pwvucontrol", "plasma-open-settings", "gnome-control-center" })
            if (Installed.Find(new MakersProgram(mixer, null, new(0, 0), []), p => p, SearchPath, File.Exists) is { } there && DesktopEntries.Start([there]))
                return;
    }

    public string? Pick(ISettingsWindow owner, string title, string kind, string pattern) => Choose(owner, title, folder: false, Path.Combine(Home, "Downloads"), (kind, pattern));

    public string? PickFolder(ISettingsWindow owner, string title) => Choose(owner, title, folder: true, Home, null);

    public string? PickProgram(ISettingsWindow owner) => Choose(owner, "Add a program", folder: false, "/usr/bin", null);

    private static string? Choose(ISettingsWindow owner, string title, bool folder, string from, (string Name, string Pattern)? kind)
    {
        const int open = 0, selectFolder = 2, accepted = -3;
        var dialog = G.gtk_file_chooser_native_new(title, ((GtkSettings)owner).Handle, folder ? selectFolder : open, 0, 0);
        G.gtk_file_chooser_set_current_folder(dialog, from);
        if (kind is { } wanted)
        {
            var filter = G.gtk_file_filter_new();
            G.gtk_file_filter_set_name(filter, wanted.Name);
            G.gtk_file_filter_add_pattern(filter, wanted.Pattern);
            G.gtk_file_chooser_add_filter(dialog, filter);
        }

        var picked = G.gtk_native_dialog_run(dialog) == accepted ? G.Take(G.gtk_file_chooser_get_filename(dialog)) : null;
        G.g_object_unref(dialog);
        return picked;
    }

    public string NameOf(string file) => Path.GetFileNameWithoutExtension(file);

    public string NameOf(WindowInfo window) =>
        AppNames.Find(window.Program, DesktopEntries.All(Environment.GetEnvironmentVariable), e => Path.GetFileName(e.Command[0]))?.Name ?? window.Program;

    public IReadOnlyList<(string Name, string Path)> KnownFolders() =>
        [.. new[] { ("Documents", "DOCUMENTS"), ("Downloads", "DOWNLOAD"), ("Desktop", "DESKTOP"), ("Pictures", "PICTURES") }.Select(f => (f.Item1, UserFolder(f.Item2, f.Item1))).Where(f => Directory.Exists(f.Item2) && f.Item2 != Home)];

    // Which folder that is stands in a file of its own (xdg-user-dirs), in the person's language.
    private static string UserFolder(string key, string otherwise)
    {
        try
        {
            var line = File.ReadLines(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "user-dirs.dirs")).FirstOrDefault(l => l.StartsWith($"XDG_{key}_DIR=", StringComparison.Ordinal));
            if (line?.Split('=', 2)[1].Trim().Trim('"') is { Length: > 0 } place)
                return place.Replace("$HOME", Home, StringComparison.Ordinal).TrimEnd('/');
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // There is none, and the folders have their first names.
        }

        return Path.Combine(Home, otherwise);
    }

    public bool Open(string what) => DesktopEntries.Start(["xdg-open", what]);

    public void Show(string file) => new MenuPrograms().OpenPath(Path.GetDirectoryName(file)!);
}

/// <summary>A file only the person reads. A desktop has a store for secrets only where something runs that holds one, and a window manager alone has none.</summary>
[SupportedOSPlatform("linux")]
internal sealed class Secrets : ISecrets
{
    private const UnixFileMode Mine = UnixFileMode.UserRead | UnixFileMode.UserWrite;

    public void Write(string file, string secret)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!, Mine | UnixFileMode.UserExecute);
        File.Delete(file);
        using var to = new FileStream(file, new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write, UnixCreateMode = Mine });
        to.Write(System.Text.Encoding.UTF8.GetBytes(secret));
    }

    public string? Read(string file)
    {
        try
        {
            return File.Exists(file) ? File.ReadAllText(file) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}

/// <summary>What the computer has for a model, by NVIDIA's own tool and the kernel's files.</summary>
[SupportedOSPlatform("linux")]
internal sealed class Machine : IMachine
{
    public GraphicsCard? Card()
    {
        try
        {
            using var asked = Process.Start(new ProcessStartInfo("nvidia-smi", "--query-gpu=name,memory.total,driver_version --format=csv,noheader,nounits") { RedirectStandardOutput = true, RedirectStandardError = true })!;
            var said = asked.StandardOutput.ReadToEndAsync();
            return said.Wait(TimeSpan.FromSeconds(10)) ? CardIn(said.Result) : null;
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            // There is no such tool, and no card it would be for.
            return null;
        }
    }

    /// <summary>The largest card in what the tool says, a line each: <c>NVIDIA GeForce RTX 3060, 12288, 590.48.01</c>. Null for none.</summary>
    internal static GraphicsCard? CardIn(string said) => said.Split('\n').Select(l => l.Split(',', StringSplitOptions.TrimEntries))
        .Where(l => l.Length == 3 && long.TryParse(l[1], out _))
        .Select(l => new GraphicsCard(l[0], long.Parse(l[1], System.Globalization.CultureInfo.InvariantCulture) << 20, Nvidia: true, int.TryParse(l[2].Split('.')[0], out var driver) ? driver : 0))
        .MaxBy(c => c.Bytes);

    public long FreeMemory() => FreeIn(File.ReadAllText("/proc/meminfo"));

    /// <summary>What the kernel says could be given without putting anything away.</summary>
    internal static long FreeIn(string said) =>
        said.Split('\n').FirstOrDefault(l => l.StartsWith("MemAvailable:", StringComparison.Ordinal)) is { } line && long.TryParse(line.Split(' ', StringSplitOptions.RemoveEmptyEntries)[1], out var kilobytes) ? kilobytes * 1024 : 0;

    public string ModelsFolder() => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Disks.OwnFolder);
}

/// <summary>Each program is told by the kernel to end when the thread that started it does, which is one that lasts as long as this program.</summary>
[SupportedOSPlatform("linux")]
internal sealed class Tether : ITether
{
    private readonly System.Collections.Concurrent.BlockingCollection<Action> _asked = [];
    private readonly List<Process> _all = [];

    public Tether() => new Thread(() =>
    {
        foreach (var what in _asked.GetConsumingEnumerable())
            what();
    }) { IsBackground = true, Name = "programs" }.Start();

    public void Start(Process process)
    {
        // The kernel's word is given by the program itself before it becomes the one that is meant: setpriv does no more than that.
        var start = process.StartInfo;
        (start.Arguments, start.FileName) = ($"--pdeathsig KILL -- \"{start.FileName}\" {start.Arguments}", "/usr/bin/setpriv");
        var done = new TaskCompletionSource();
        _asked.Add(() =>
        {
            try
            {
                process.Start();
                lock (_all)
                    _all.Add(process);
                done.SetResult();
            }
            catch (Exception ex)
            {
                done.SetException(ex);
            }
        });
        done.Task.GetAwaiter().GetResult();
    }

    public void EndAll()
    {
        lock (_all)
        {
            foreach (var one in _all)
            {
                try
                {
                    one.Kill();
                }
                catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception)
                {
                    // It has ended already.
                }
            }

            _all.Clear();
        }
    }

    public void Dispose()
    {
        EndAll();
        _asked.CompleteAdding();
    }
}
