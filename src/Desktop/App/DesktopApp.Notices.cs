using TheKrystalShip.Desktop.Notices;
using TheKrystalShip.Desktop.Tools;

namespace TheKrystalShip.Desktop.App;

/// <summary>The notifications the app keeps for the assistant, of the programs the person switched on.</summary>
internal sealed partial class DesktopApp
{
    private NoticeBook? _notices;
    private NoticeVoice? _noticesTold;

    private void HearNotices()
    {
        if (_parts.Notices is not { } source)
            return;
        var book = new NoticeBook(source, TimeProvider.System);
        // Reading the list of programs asks the system for each of them, and the app is to start meanwhile.
        _ = Task.Run(() =>
        {
            book.Refresh();
            book.Allow(Choices().Notifications);
            book.Changed += () => _window.Do(() =>
            {
                if (_settings is not null)
                    TellSettings();
            });
        });
        _notices = book;
        _noticesTold = new NoticeVoice(book, () => _window.Do(() => OpenSettings("programs")));
    }

    // The programs may be others than when the page was last looked at.
    private async Task RefreshNoticesAsync()
    {
        if (_notices is not { } book)
            return;
        await Task.Run(book.Refresh).ConfigureAwait(false);
        _window.Do(TellSettings);
    }

    // True when what was asked is about the notifications.
    private bool AskedOfNotices(FromSettings asked)
    {
        switch (asked.Kind)
        {
            case "notices" when _notices is { } book && asked.Id is { } id:
                var chosen = Choices();
                var others = chosen.Notifications.Where(p => p.Program != id);
                chosen = chosen with { Notifications = asked.On && book.Programs.FirstOrDefault(p => p.Id == id) is { } program ? [.. others, new ChosenProgram(program.Name, id)] : [.. others] };
                chosen.Write(ChoicesFile);
                book.Allow(chosen.Notifications);
                return true;
            case "forgetNotices":
                _notices?.Erase();
                return true;
            case "openNotices":
                _notices?.OpenSettings?.Invoke();
                return true;
            default:
                return false;
        }
    }

    private NoticesShown? Notices()
    {
        if (_notices is not { } book)
            return null;
        var (now, on) = (book.Now(), Choices().Notifications);
        var kept = now.Kept.GroupBy(n => n.Program).ToDictionary(g => g.Key, g => (Count: g.Count(), Last: g.Last().At));
        ProgramShown Of(string id, string name, bool sends) => new(id, name, on.Any(p => p.Program == id), sends, kept.GetValueOrDefault(id).Count, kept.TryGetValue(id, out var of) ? of.Last : null);
        // One that was switched on and is no longer installed can still be switched off.
        return new NoticesShown(now.Shown, _selection.Agent?.Goes ?? (_selection.Remote is { } other ? other.Host : null),
            [.. book.Programs.Select(p => Of(p.Id, p.Name, p.Sends)), .. on.Where(p => book.Programs.All(i => i.Id != p.Program)).Select(p => Of(p.Program, p.Name, false))]);
    }
}
