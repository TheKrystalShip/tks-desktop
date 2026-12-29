using TheKrystalShip.Desktop.App;

namespace TheKrystalShip.Desktop.Windows.App;

/// <summary>The model of another computer in place of this one's: what the person types of it is tried by itself, and it is asked again for as long as it is away.</summary>
internal sealed partial class DesktopApp
{
    private Reached _reached = new();
    private int _asks;
    // Typed since the app started; the one of the computer that was found stands in a file.
    private string? _typedKey;
    private bool _waiting;

    // What was typed, or on another start of the app what was found then.
    private string TypedAddress => _reached.Address.Length > 0 ? _reached.Address : _selection.Other?.Address ?? "";

    // A key is told to the server it was typed for and to no other.
    private string? KeyFor(string address) => _typedKey ?? (_selection.Other is { } other && SameServer(other.Address, address) ? Secret.Read(StackPlan.RemoteKeyFile(Kept)) : null);

    private bool HasRemoteKey => _typedKey is not null ? _typedKey.Length > 0 : File.Exists(StackPlan.RemoteKeyFile(Kept)) && KeyFor(OtherComputer.AddressOf(TypedAddress) ?? "") is { Length: > 0 };

    private static bool SameServer(string one, string other) =>
        Uri.TryCreate(one, UriKind.Absolute, out var a) && Uri.TryCreate(other, UriKind.Absolute, out var b) && a.GetLeftPart(UriPartial.Authority) == b.GetLeftPart(UriPartial.Authority);

    /// <summary>Takes what the page asks of the other computer; false when it is nothing of it.</summary>
    private bool AskedOfRemote(FromSettings asked)
    {
        switch (asked.Kind)
        {
            case "answers" when asked.Id == OtherComputer.Id:
                if (_selection is { Other: not null, Remote: null } && !_first && _entering is null)
                    Change(_selection with { Online = OtherComputer.Id, Set = null }, OtherComputer.Id);
                return true;
            case "address" when _next is null:
                TakeAddress((asked.Value ?? "").Trim());
                return true;
            case "key" when _next is null:
                _typedKey = (asked.Value ?? "").Trim();
                _ = AskRemoteAsync(_selection.Other?.Model);
                return true;
            case "remoteModel" when _next is null:
                _ = AskRemoteAsync(asked.Id);
                return true;
            default:
                return false;
        }
    }

    private void TakeAddress(string typed)
    {
        var before = OtherComputer.AddressOf(TypedAddress);
        if (typed.Length == 0)
        {
            // Nobody would answer.
            if (_selection.Remote is not null && !_selection.HasModel && !_first)
            {
                _reached = new(TypedAddress, Found: new(AddressProblem: "An address is needed"));
                return;
            }

            _asks++;
            (_reached, _typedKey) = (new(), null);
            File.Delete(StackPlan.RemoteKeyFile(Kept));
            if (_selection.Remote is not null && !_first)
                Change(_selection with { Online = null, Set = null, Other = null }, _selection.Model);
            else
                Forget();
            return;
        }

        if (OtherComputer.AddressOf(typed) is not { } address)
        {
            _asks++;
            _reached = new(typed, Found: new(AddressProblem: "This is no address"));
            return;
        }

        if (TypedAddress.Length > 0 && (before is null || !SameServer(before, address)))
            _typedKey = null;
        _reached = new(typed);
        _ = AskRemoteAsync(null);
    }

    private void Forget()
    {
        _selection = _selection with { Other = null };
        if (!_first)
            Remember(_selection.In(_remembered));
    }

    // Asks the server at the address that stands there. One that can answer is taken at once: where the other computer answers already, the next request goes there.
    private async Task<ServerFound?> AskRemoteAsync(string? model)
    {
        if (OtherComputer.AddressOf(TypedAddress) is not { } address)
            return null;
        var (asks, key) = (++_asks, KeyFor(address));
        // Of one that is away the page says so all the time, and not that it is asked again.
        _reached = _reached with { Address = TypedAddress, Asking = !_reached.Away };
        TellSettings();
        var found = await ServerFound.AskAsync(Remote, address, key, model, _ending.Token).ConfigureAwait(false);
        _window.Do(() =>
        {
            // Something else was typed meanwhile.
            if (asks != _asks)
                return;
            var known = _selection.Other is { } other && SameServer(other.Address, address);
            var (was, away) = (_reached.Away, found.AddressProblem is not null && known && _selection.Remote is not null);
            _reached = _reached with { Asking = false, Found = found, Away = away };
            if (was != away || !away)
                Log($"{OtherComputer.HostOf(address)}: {found.AddressProblem ?? found.KeyProblem ?? found.ModelProblem ?? found.Computer?.Model}");
            if (found.Computer is { } computer)
                Take(computer);
            else if (!known && _selection.Remote is null)
                Forget();
            if (was && !away)
                Say(ToPage.Can);
            if (away)
                _ = WaitForRemoteAsync();
            TellSettings();
        });
        return found;
    }

    private void Take(OtherComputer computer)
    {
        var typed = _typedKey;
        _typedKey = null;
        if (typed is { Length: > 0 })
            Secret.Write(StackPlan.RemoteKeyFile(Kept), typed);
        else if (typed is not null || _selection.Other is { } other && !SameServer(other.Address, computer.Address))
            File.Delete(StackPlan.RemoteKeyFile(Kept));
        if (_selection.Remote is not null && !_first)
        {
            Change(_selection with { Other = computer }, OtherComputer.Id, anew: typed is not null);
            return;
        }

        _selection = _selection with { Other = computer };
        if (!_first)
            Remember(_selection.In(_remembered));
    }

    // The harness asks anew with each request. Here it is seen when that is worth it again.
    private async Task WaitForRemoteAsync()
    {
        if (_waiting)
            return;
        _waiting = true;
        while (_reached.Away && !_ending.IsCancellationRequested)
        {
            await Task.Delay(5000, _ending.Token).ContinueWith(_ => { }, TaskScheduler.Default).ConfigureAwait(false);
            if (_ending.IsCancellationRequested || _selection.Remote is not { } remote)
                break;
            var done = new TaskCompletionSource();
            _window.Do(() => _ = AskAgainAsync());
            await done.Task.ConfigureAwait(false);

            async Task AskAgainAsync()
            {
                // The person is typing another one.
                if (!_reached.Asking && OtherComputer.AddressOf(TypedAddress) == remote.Address)
                    await AskRemoteAsync(remote.Model).ConfigureAwait(false);
                _window.Do(done.SetResult);
            }
        }

        _waiting = false;
    }

    // As the settings open, and as a request fails.
    private Task<ServerFound?> LookAtRemoteAsync() =>
        _first || _next is not null || _selection.Other is not { } other || OtherComputer.AddressOf(TypedAddress) != other.Address ? Task.FromResult<ServerFound?>(null) : AskRemoteAsync(other.Model);
}
