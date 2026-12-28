using System.ComponentModel;
using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using TheKrystalShip.Desktop.App;
using TheKrystalShip.Desktop.Bubble;

namespace TheKrystalShip.Desktop.Windows.App;

/// <summary>Another company's agent in place of the language model: how it is got, signed in to and shown, and what is said when it cannot answer.</summary>
internal sealed partial class DesktopApp
{
    // The harness may start the agent's program for its answer, and the program asks its maker.
    private static readonly HttpClient Asking = new() { Timeout = TimeSpan.FromSeconds(30) };

    private (string Id, bool Waits)? _entering;
    private Process? _signingIn;
    private OutsideTold? _outside;

    // ---- how it looks ---------------------------------------------------------------------------

    private (byte R, byte G, byte B) Accent => Remembered.Colour(_remembered.Accent) ?? new DesktopSettings().Accent;

    /// <summary>The bubble is the palette's while the model of this computer answers, and else the agent's own, with the one of <c>avatars\&lt;id&gt;.txt</c> in it where there is such a file.</summary>
    private void Look()
    {
        if (_selection.Agent is not { } agent)
        {
            _bubble.Look(Accent, null);
            return;
        }

        _bubble.Look(agent.Colour, AvatarOf(agent));
    }

    private readonly Dictionary<string, Avatar?> _avatars = [];

    private Avatar? AvatarOf(OnlineAgent agent)
    {
        if (_avatars.TryGetValue(agent.Id, out var known))
            return known;
        Avatar? avatar = null;
        try
        {
            avatar = Avatar.In(Path.Combine(Kept, "avatars", agent.Id + ".txt"));
        }
        catch (Exception ex) when (ex is FormatException or IOException or UnauthorizedAccessException)
        {
            Log($"The avatar of {agent.Name} is not shown: {ex.Message}");
        }

        return _avatars[agent.Id] = avatar;
    }

    private LookTold LookOf(OnlineAgent agent)
    {
        var (r, g, b) = agent.Colour;
        if (AvatarOf(agent) is not { } avatar)
            return new LookTold([r, g, b]);
        var ink = avatar.Ink;
        return new LookTold([r, g, b], [ink.R, ink.G, ink.B], avatar.At(AvatarPose.Rests, 0, still: true).Rows, avatar.Cell.Width, avatar.Cell.Height);
    }

    // ---- how it stands --------------------------------------------------------------------------

    // Null when nothing says so: the language model answers, or the harness does not.
    private async Task<OutsideTold?> StandsAsync()
    {
        try
        {
            using var answer = await Asking.GetAsync(StackPlan.Front + "/outside", _ending.Token).ConfigureAwait(false);
            return answer.StatusCode == HttpStatusCode.OK ? await answer.Content.ReadFromJsonAsync(AppJson.Default.OutsideTold, _ending.Token).ConfigureAwait(false) : null;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException || ex is TaskCanceledException && !_ending.IsCancellationRequested)
        {
            Log("How the agent stands is not known: " + ex.Message);
            return null;
        }
    }

    // What it lets be set is kept, to be chosen from while it does not answer.
    private void Stands(OutsideTold? told)
    {
        _outside = told ?? _outside;
        if (_selection.Agent is { } agent && told?.Options is { Count: > 0 } options)
            Remember(_remembered.With(agent.Id, _remembered.Agent(agent.Id) with { Options = options }));
    }

    // It starts anew with it when it answers, and else begins with it.
    private void SetOption(OnlineAgent agent, string option, string value)
    {
        if (_next is not null)
            return;
        var kept = _remembered.Agent(agent.Id);
        var set = new Dictionary<string, string>(kept.Set ?? new Dictionary<string, string>()) { [option] = value };
        Remember(_remembered.With(agent.Id, kept with { Set = set }));
        if (_selection.Agent == agent)
            Change(_selection with { Set = set }, agent.Id);
    }

    private async Task ReadOutsideAsync()
    {
        if (_selection.Agent is not { } agent || !_up)
            return;
        var told = await StandsAsync().ConfigureAwait(false);
        _window.Do(() =>
        {
            if (_selection.Agent != agent)
                return;
            Stands(told);
            TellSettings();
        });
    }

    /// <summary>A request failed: the page is told why, when that is how the agent stands and not the request's own fault.</summary>
    private async Task SayWhyAsync()
    {
        var told = _selection.Agent is null ? null : await StandsAsync().ConfigureAwait(false);
        _window.Do(() =>
        {
            Stands(told);
            var why = Cannot.Of(_selection, told, DateTimeOffset.Now);
            if (why is not null)
                Log("voice: " + why.Words);
            Say(ToPage.Cannot(why));
            TellSettings();
        });
    }

    // What the person pressed under why it cannot answer.
    private void Act(string? id)
    {
        switch (id)
        {
            case PageAct.SignIn when _selection.Agent is { } agent:
                SignIn(agent);
                break;
            case PageAct.Local:
                AnswerHere();
                break;
            case PageAct.Settings:
                OpenSettings();
                break;
        }

        TellSettings();
    }

    // ---- picked ---------------------------------------------------------------------------------

    // One press gets it, signs the person in where nobody is, and has it answer.
    private void Enter(OnlineAgent agent)
    {
        if (_first || _entering is not null || _next is not null || _selection.Agent == agent)
            return;
        _failed = null;
        if (!_selection.Has(agent))
        {
            Get(Part.Of(agent), () => Enter(agent));
            return;
        }

        _entering = (agent.Id, false);
        _ = CheckAsync();

        async Task CheckAsync()
        {
            var signedIn = false;
            try
            {
                using var asked = Start(agent, agent.SignedIn);
                await asked.WaitForExitAsync(_ending.Token).WaitAsync(TimeSpan.FromSeconds(30)).ConfigureAwait(false);
                signedIn = asked.ExitCode == 0;
            }
            catch (Exception ex) when (ex is Win32Exception or TimeoutException)
            {
                // The sign-in, which starts the same program, says what is wrong with it.
                Log($"{agent.Name} did not say whether somebody is signed in: {ex.Message}");
            }

            _window.Do(() =>
            {
                if (signedIn)
                    SignedIn(agent);
                else
                    SignIn(agent);
                TellSettings();
            });
        }
    }

    // The vendor's own program opens the person's browser at its maker's page and waits. No name or password of theirs passes through here.
    private void SignIn(OnlineAgent agent)
    {
        StopSigningIn();
        _entering = (agent.Id, true);
        Log($"The person signs in to {agent.Name} in their browser");
        try
        {
            var asked = _signingIn = Start(agent, agent.SignIn);
            _ = WaitAsync(asked);
        }
        catch (Win32Exception ex)
        {
            Log(ex.Message);
            _entering = null;
            _failed = (agent.Id, "Did not start: its program does not start");
        }

        async Task WaitAsync(Process asked)
        {
            await asked.WaitForExitAsync().ConfigureAwait(false);
            _window.Do(() =>
            {
                // Another one was started, or the person gave it up.
                if (_signingIn != asked)
                    return;
                var done = asked.ExitCode == 0;
                Log($"The sign-in ended with code {asked.ExitCode}");
                asked.Dispose();
                (_signingIn, _entering) = (null, null);
                if (done)
                    SignedIn(agent);
                else
                    _failed = (agent.Id, "The sign-in did not work");
                TellSettings();
            });
        }
    }

    // A program that runs already holds what it knew of the account, so it starts again.
    private void SignedIn(OnlineAgent agent)
    {
        _entering = null;
        Change(_selection with { Online = agent.Id, Set = _remembered.Agent(agent.Id).Set }, agent.Id, anew: true);
    }

    private void StopSigningIn()
    {
        _entering = null;
        if (_signingIn is not { } asked)
            return;
        _signingIn = null;
        try
        {
            asked.Kill(entireProcessTree: true);
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            // It has ended already.
        }

        asked.Dispose();
    }

    private Process Start(OnlineAgent agent, string arguments)
    {
        var start = new ProcessStartInfo(_selection.At(agent, agent.Runtime), arguments) { CreateNoWindow = true, UseShellExecute = false, WorkingDirectory = Kept };
        // The harness starts it with the same folder, and finds the sign-in there.
        foreach (var variable in agent.HomeVariables)
            start.Environment[variable] = Directory.CreateDirectory(StackPlan.HomeOf(Kept, agent)).FullName;
        return Process.Start(start) ?? throw new Win32Exception("It did not start.");
    }
}
