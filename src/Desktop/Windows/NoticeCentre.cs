using System.Collections.Concurrent;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;

using Microsoft.Win32;

using TheKrystalShip.Desktop.Notices;

using static TheKrystalShip.Desktop.Windows.WinRt;

namespace TheKrystalShip.Desktop.Windows;

/// <summary>
/// The notifications Windows shows, out of its own list of them (<c>UserNotificationListener</c>). Windows lets a program that has no package read that list and
/// refuses it the word that something was added, so the list is read once a second while a program is switched on.
/// </summary>
[SupportedOSPlatform("windows10.0.19041")]
internal sealed unsafe partial class NoticeCentre : INoticeSource
{
    private const string Listener = "Windows.UI.Notifications.Management.UserNotificationListener";
    private const string Pushes = @"Software\Microsoft\Windows\CurrentVersion\PushNotifications", Known = @"Software\Microsoft\Windows\CurrentVersion\Notifications\Settings";

    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(1);

    private readonly CancellationTokenSource _ending = new();
    private readonly ConcurrentDictionary<string, string> _names = new(StringComparer.OrdinalIgnoreCase);
    private readonly Lock _gate = new();
    // Which program sent one, by the number Windows gives it, so that each is asked for once.
    private readonly Dictionary<uint, string> _whose = [];
    private readonly HashSet<uint> _told = [];
    private volatile IReadOnlySet<string> _of = new HashSet<string>();
    private volatile IReadOnlyList<Sender> _programs = [];
    private Thread? _thread;

    public event Action<string, Heard>? Came;

    public bool Shown => !IsOff() && Access() != 2;

    public Action? OpenSettings => () => Programs.Start(IsOff() ? "ms-settings:notifications" : "ms-settings:privacy-notifications");

    public void Open(string id)
    {
        OpenWindows.MayComeForward();
        Programs.Start(@"shell:AppsFolder\" + id);
    }

    IReadOnlyList<Sender> INoticeSource.Programs()
    {
        using var known = Registry.CurrentUser.OpenSubKey(Known);
        var senders = known?.GetSubKeyNames() ?? [];
        var (ids, names) = (senders.Select(Own).ToHashSet(StringComparer.OrdinalIgnoreCase), senders.Select(Called).ToHashSet(StringComparer.OrdinalIgnoreCase));
        // Windows' folder of the programs has their web pages, papers and uninstallers too.
        var found = Programs.StartMenu().Where(a => a.Name.Length > 0 && !NoProgram().IsMatch(a.AppId) && !a.Name.Contains("uninstall", StringComparison.OrdinalIgnoreCase))
            .DistinctBy(a => a.AppId, StringComparer.OrdinalIgnoreCase).Select(a => new Sender(a.AppId, a.Name, ids.Contains(a.AppId) || names.Contains(a.Name))).ToList();
        return _programs = found;
    }

    public void Hear(IReadOnlySet<string> of)
    {
        lock (_gate)
        {
            // One that was switched off and on again is told of what is still listed.
            _told.RemoveWhere(n => _whose.TryGetValue(n, out var program) && !of.Contains(program));
            _of = of;
            if (of.Count == 0 || _thread is not null)
                return;
            _thread = new Thread(Listen) { IsBackground = true, Name = "notifications" };
            _thread.Start();
        }
    }

    private void Listen()
    {
        CoIncrementMTAUsage(out _);
        while (!_ending.IsCancellationRequested)
        {
            if (_of.Count > 0)
                Read();
            _ending.Token.WaitHandle.WaitOne(Pause);
        }
    }

    private void Read()
    {
        const int toasts = 1;
        var listener = Current();
        if (listener == 0)
            return;
        var all = Answer(listener, 10, with: toasts); // GetNotificationsAsync
        Release(listener);
        if (all == 0)
            return;
        var there = new HashSet<uint>();
        var came = new List<(string, Heard)>();
        Through(all, one =>
        {
            uint number = 0;
            if (((delegate* unmanaged<nint, uint*, int>)Call(one, 8))(one, &number) != 0) // get_Id
                return;
            there.Add(number);
            lock (_gate)
            {
                if (!_whose.TryGetValue(number, out var program))
                    _whose[number] = program = Whose(one);
                if (!_of.Contains(program) || !_told.Add(number))
                    return;
                if (Said(one) is { } heard)
                    came.Add((program, heard));
            }
        });
        Release(all);
        lock (_gate)
        {
            _told.IntersectWith(there);
            foreach (var gone in _whose.Keys.Where(n => !there.Contains(n)).ToList())
                _whose.Remove(gone);
        }

        foreach (var (program, heard) in came.OrderBy(c => c.Item2.At))
            Came?.Invoke(program, heard);
    }

    // Firefox sends under "FirefoxToast-308046B0AF4A39CB" and stands in the list by what comes after the dash.
    private static string Own(string id) => Toast().Replace(id, "");

    // A program may send under another id than the one it stands in the list by: then it is the one of its name.
    private string Whose(nint notification)
    {
        var app = Get(notification, 7); // get_AppInfo
        if (app == 0)
            return "";
        var id = Own(Text(app, 7)); // get_AppUserModelId
        var name = "";
        if (_programs.All(p => !p.Id.Equals(id, StringComparison.OrdinalIgnoreCase)))
        {
            var shown = Get(app, 8); // get_DisplayInfo
            if (shown != 0)
            {
                name = Text(shown, 6); // get_DisplayName
                Release(shown);
            }
        }

        Release(app);
        return (_programs.FirstOrDefault(p => p.Id.Equals(id, StringComparison.OrdinalIgnoreCase))
            ?? _programs.FirstOrDefault(p => name.Length > 0 && p.Name.Equals(name, StringComparison.OrdinalIgnoreCase))
            ?? _programs.FirstOrDefault(p => p.Name.Equals(Called(id), StringComparison.OrdinalIgnoreCase)))?.Id ?? id;
    }

    // What stands in it: the first line, and the rest.
    private static Heard? Said(nint notification)
    {
        long at = 0;
        ((delegate* unmanaged<nint, long*, int>)Call(notification, 9))(notification, &at); // get_CreationTime
        nint inner = Get(notification, 6), visual = inner == 0 ? 0 : Get(inner, 8), generic = visual == 0 ? 0 : Get(visual, 9, "ToastGeneric"); // get_Notification, get_Visual, GetBinding
        var texts = generic == 0 ? 0 : Get(generic, 11); // GetTextElements
        var lines = new List<string>();
        if (texts != 0)
            Through(texts, text => lines.Add(Text(text, 6))); // get_Text
        Release(texts);
        Release(generic);
        Release(visual);
        Release(inner);
        return lines.Count == 0 ? null : new Heard(at > 0 ? DateTimeOffset.FromFileTime(at) : DateTimeOffset.Now, lines[0], string.Join(' ', lines.Skip(1)));
    }

    private static nint Current()
    {
        var factory = Factory(Listener, new Guid("ff6123cf-4386-4aa3-b73d-b804e5b63b23"));
        if (factory == 0)
            return 0;
        var listener = Get(factory, 6); // get_Current
        Release(factory);
        return listener;
    }

    // 1 when this program may read them, 2 when the person said no in Windows' settings.
    private static int Access()
    {
        CoIncrementMTAUsage(out _);
        var listener = Current();
        if (listener == 0)
            return 2;
        var access = 0;
        ((delegate* unmanaged<nint, int*, int>)Call(listener, 7))(listener, &access); // GetAccessStatus
        Release(listener);
        return access;
    }

    private static bool IsOff()
    {
        using var key = Registry.CurrentUser.OpenSubKey(Pushes);
        return key?.GetValue("ToastEnabled") is 0;
    }

    // What a program says it is called where it told Windows of an id of its own for this.
    private string Called(string id) => _names.GetOrAdd(id, static i =>
    {
        using var key = Registry.ClassesRoot.OpenSubKey(@"AppUserModelId\" + i);
        return key?.GetValue("DisplayName") as string ?? "";
    });

    public void Dispose() => _ending.Cancel();

    [GeneratedRegex(@"^\w+Toast-(?=[0-9A-F]{16}$)", RegexOptions.IgnoreCase)]
    private static partial Regex Toast();

    [GeneratedRegex(@"^https?:|\.(url|txt|html?|pdf|chm|rtf|xps|hlp|md|msc)$", RegexOptions.IgnoreCase)]
    private static partial Regex NoProgram();
}
