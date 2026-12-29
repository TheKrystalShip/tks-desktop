using System.Runtime.Versioning;

using TheKrystalShip.Desktop.App;
using TheKrystalShip.Desktop.Linux.Common.Gtk;
using TheKrystalShip.Desktop.Linux.X11;

namespace TheKrystalShip.Desktop.Linux;

/// <summary>The session the program runs in, as it says of itself.</summary>
/// <param name="Wayland">Whether it is one of Wayland's.</param>
/// <param name="Desktop">What its desktop calls itself, such as <c>KDE</c>; empty when it does not say.</param>
internal sealed record LinuxSession(bool Wayland, string Desktop)
{
    public static LinuxSession Of(Func<string, string?> variable) =>
        new(variable("XDG_SESSION_TYPE") == "wayland" || variable("WAYLAND_DISPLAY") is { Length: > 0 }, variable("XDG_CURRENT_DESKTOP") ?? "");
}

/// <summary>One of the desktops the agent works.</summary>
/// <param name="Fits">Whether a session is one of its.</param>
/// <param name="Make">Puts its parts together.</param>
internal sealed record LinuxDesktop(string Name, Func<LinuxSession, bool> Fits, Func<Platform> Make)
{
    /// <summary>Puts together what the app needs there; null where there is the agent alone.</summary>
    public Func<string, string, AppParts>? App { get; init; }
}

/// <summary>The desktops of Linux the agent works. A new one is a folder beside the others and a line here.</summary>
internal static class LinuxDesktops
{
    // The most particular first: the first that fits is taken.
    [SupportedOSPlatform("linux")]
    private static IReadOnlyList<LinuxDesktop> All =>
    [
        // Under Wayland the X server shows and hears only the programs that still use X, so what it offers would be half a desktop.
        new("X11", session => !session.Wayland, X11Desktop.Make) { App = X11App.Make },
    ];

    /// <summary>The desktop of this session.</summary>
    /// <exception cref="PlatformNotSupportedException">None fits; the message names the session and what is worked.</exception>
    [SupportedOSPlatform("linux")]
    public static Platform Here() => For(LinuxSession.Of(Environment.GetEnvironmentVariable), All).Make();

    /// <summary>How the app begins here.</summary>
    [SupportedOSPlatform("linux")]
    public static AppStart App { get; } = new(
        Alone,
        (title, kept) => For(LinuxSession.Of(Environment.GetEnvironmentVariable), All) is { App: { } make } ? make(title, kept) : throw new PlatformNotSupportedException("The assistant has no app for this desktop yet."),
        problem =>
        {
            Console.Error.WriteLine(problem);
            try
            {
                GtkApp.Open();
                GtkApp.Say("TKS Assistant", problem);
            }
            catch (Exception ex) when (ex is DllNotFoundException or InvalidOperationException)
            {
                // There is no GTK or no screen to say it on: it stands in the log and in the terminal.
            }
        });

    // The system lets go of the file with the program, however that ends.
    private static FileStream? Alone()
    {
        var place = Path.Combine(Environment.GetEnvironmentVariable("XDG_RUNTIME_DIR") is { Length: > 0 } own ? own : Path.GetTempPath(), "tks-assistant.lock");
        try
        {
            return new FileStream(place, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
        }
        catch (IOException)
        {
            return null;
        }
    }

    internal static LinuxDesktop For(LinuxSession session, IReadOnlyList<LinuxDesktop> all) =>
        all.FirstOrDefault(d => d.Fits(session)) ?? throw new PlatformNotSupportedException(
            $"This session is {(session.Desktop.Length > 0 ? $"{session.Desktop} on " : "")}{(session.Wayland ? "Wayland" : "X11")}, which tks-desktop does not work. It works: {string.Join(", ", all.Select(d => d.Name))}.");
}
