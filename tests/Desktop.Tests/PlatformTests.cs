using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

using TheKrystalShip.Desktop;
using TheKrystalShip.Desktop.Linux;
using TheKrystalShip.Desktop.Screen;

namespace Desktop.Tests;

/// <summary>How the desktops are kept apart, and what is made of one that lacks a part.</summary>
public sealed partial class PlatformTests
{
    [GeneratedRegex(@"\bDesktop\.(Windows|Linux(?:\.(\w+))?)\b(?=[;.])")] private static partial Regex Named();

    private static string Sources([CallerFilePath] string here = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, "../../src/Desktop"));

    /// <summary>The desktops each source file names in its code, by the file's folders.</summary>
    private static IEnumerable<(string File, string[] Folders, string System, string Layer)> Uses() =>
        from file in Directory.EnumerateFiles(Sources(), "*.cs", SearchOption.AllDirectories)
        let own = Path.GetRelativePath(Sources(), file).Replace('\\', '/')
        where !own.StartsWith("obj/") && !own.StartsWith("bin/")
        from line in File.ReadLines(file)
        where !line.TrimStart().StartsWith("//")
        from Match name in Named().Matches(line)
        select (own, own.Split('/')[..^1], name.Groups[1].Value.Split('.')[0], name.Groups[2].Value);

    [Fact]
    public void What_every_system_shares_names_no_desktop()
    {
        // The app's half in Program.cs starts what only Windows has.
        string[] chooses = ["Platform.cs", "Program.cs"];

        Uses().Where(u => u.Folders is not ["Windows" or "Linux", ..] && !chooses.Contains(u.File)).Should().BeEmpty();
    }

    [Fact]
    public void Windows_and_Linux_do_not_name_each_other() =>
        Uses().Where(u => (u.Folders is ["Windows", ..] && u.System == "Linux") || (u.Folders is ["Linux", ..] && u.System == "Windows")).Should().BeEmpty();

    [Fact]
    public void A_desktop_of_Linux_uses_the_layers_below_it_and_no_other_desktop()
    {
        string[] layers = ["Common", "X11", "Wayland"];

        // Only the list, which stands beside the folders, knows them all.
        Uses().Where(u => u.Folders is ["Linux", _, ..] && u.System == "Linux" && u.Layer.Length > 0 && u.Layer != u.Folders[1])
            .Where(u => u.Folders[1] == "Common" || (u.Folders[1] is "X11" or "Wayland" ? u.Layer != "Common" : !layers.Contains(u.Layer)))
            .Should().BeEmpty();
    }

    [Fact]
    public void The_first_desktop_that_fits_the_session_is_taken()
    {
        LinuxDesktop[] all = [new("KDE", s => s is { Wayland: true, Desktop: "KDE" }, null!), new("X11", s => !s.Wayland, null!)];

        LinuxDesktops.For(new LinuxSession(true, "KDE"), all).Name.Should().Be("KDE");
        LinuxDesktops.For(new LinuxSession(false, "KDE"), all).Name.Should().Be("X11");
        ((Action)(() => LinuxDesktops.For(new LinuxSession(true, "GNOME"), all))).Should().Throw<PlatformNotSupportedException>()
            .WithMessage("This session is GNOME on Wayland, which tks-desktop does not work. It works: KDE, X11.");
    }

    [Theory]
    [InlineData("wayland", null, true)]
    [InlineData(null, "wayland-0", true)]
    [InlineData("x11", "", false)]
    [InlineData(null, null, false)]
    public void A_session_says_whether_it_is_Wayland_s(string? type, string? display, bool wayland) =>
        LinuxSession.Of(name => name switch { "XDG_SESSION_TYPE" => type, "WAYLAND_DISPLAY" => display, _ => null }).Should().Be(new LinuxSession(wayland, ""));

    [Fact]
    public void What_a_desktop_lacks_is_told()
    {
        var all = new FakeDesktop().Whole;

        (all with { Names = null, Bin = null }).Told().Should().Be("The desktop is fake, without: bubble, names, outline, recycle bin, waiting, notifications.");
    }

    [Fact]
    public async Task A_desktop_with_the_first_parts_alone_is_worked_from_pictures()
    {
        using var bench = new Bench(without: all => all with { Names = null, Arranger = null, Clipboard = null, Media = null, Video = null, Bin = null });
        bench.Desktop.Put("Letter", "editor");
        bench.Desktop.OnInput = what => { if (!what.StartsWith("move")) bench.Desktop.Shade += 60; };
        var call = await bench.LookedAsync();

        var clicked = await bench.Hands.ClickAsync(call, "the button", [500, 500, 520, 520], MouseButton.Left, 1, "Clicked.", null, default);
        clicked.Pictures.Should().ContainSingle(clicked.Content);
        bench.Reads();
        (await bench.Hands.TypeAsync(call, "Hello", null, null, null, default)).IsError.Should().BeFalse();
        bench.Hands.Beside().Should().Contain("'Letter' (editor)").And.NotContain("Playing");
        bench.Desktop.Log.Should().Contain("click Left x1").And.Contain("type H");
    }
}
