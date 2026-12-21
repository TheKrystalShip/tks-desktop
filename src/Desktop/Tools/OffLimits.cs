using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Tools;

/// <summary>The windows the agent does not use, and why, in the words the model reads.</summary>
public sealed class OffLimits(DesktopSettings settings)
{
    private static readonly HashSet<string> TerminalPrograms = new(StringComparer.OrdinalIgnoreCase)
    {
        "windowsterminal", "openconsole", "conhost", "cmd", "powershell", "pwsh", "powershell_ise", "wt", "mintty", "alacritty", "wezterm-gui",
        "wsl", "bash", "git-bash", "kitty", "putty",
    };

    private static readonly HashSet<string> TerminalClasses = new(StringComparer.OrdinalIgnoreCase)
    {
        "ConsoleWindowClass", "CASCADIA_HOSTING_WINDOW_CLASS", "PseudoConsoleWindow", "mintty",
    };

    // What a person calls the terminals, beside the names of their programs.
    private static readonly string[] TerminalNames = ["terminal", "command prompt", "powershell", "console", "git bash", "ubuntu", "debian"];

    private static readonly HashSet<string> Browsers = new(StringComparer.OrdinalIgnoreCase)
    {
        "chrome", "msedge", "firefox", "brave", "opera", "vivaldi", "chromium", "zen", "librewolf",
    };

    /// <summary>Why <paramref name="window"/> may not be used, or null when it may.</summary>
    public string? Reason(WindowInfo? window)
    {
        if (window is null)
            return null;
        if (window.Elevated)
            return $"'{window.Title}' runs as administrator. The person's emergency stop cannot be heard while it is in front, so you may not use it. "
                   + "Tell the person, or switch to another window.";
        if (IsChat(window))
            return "That is the page the person talks to you on. You may not use it: answer the person in your reply instead.";
        if (!settings.Terminals && IsTerminal(window))
            return $"'{window.Title}' is a terminal, and terminals are switched off for you on this computer, however they are opened. Tell the person so, and stop there unless the task can be done with no terminal at all.";
        return null;
    }

    /// <summary>Why a program of this name may not be opened, or null when it may.</summary>
    public string? ReasonToOpen(string program)
    {
        var name = Path.GetFileNameWithoutExtension(program.Trim().Replace('\\', '/').Split('/')[^1]);
        return settings.Terminals || (!TerminalPrograms.Contains(name) && !TerminalNames.Any(t => name.Contains(t, StringComparison.OrdinalIgnoreCase)))
            ? null
            : $"'{program}' is a terminal, and terminals are switched off for you on this computer, however they are opened. Tell the person so, and stop there unless the task can be done with no terminal at all.";
    }

    private static bool IsTerminal(WindowInfo window) => TerminalPrograms.Contains(window.Program) || TerminalClasses.Contains(window.Class);

    // A browser names its window after the page in front, "Assistant - Google Chrome"; an installed page has the page's title alone.
    private bool IsChat(WindowInfo window) =>
        Browsers.Contains(window.Program)
        && window.Title.StartsWith(settings.ChatTitle, StringComparison.Ordinal)
        && (window.Title.Length == settings.ChatTitle.Length || window.Title.AsSpan(settings.ChatTitle.Length).TrimStart() is ['-' or '—' or '–', ..]);
}
