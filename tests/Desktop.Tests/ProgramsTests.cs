using System.Text;

using TheKrystalShip.Desktop.Linux.Common;
using TheKrystalShip.Desktop.Linux.X11;
using TheKrystalShip.Desktop.Screen;

namespace Desktop.Tests;

public class ProgramsTests
{
    private static readonly string[] Menu = ["Uninstall Notepad++", "Notepad++", "Notepad", "Google Chrome", "Microsoft Edge"];

    [Theory]
    [InlineData("notepad", "Notepad")]
    [InlineData("Notepad+", "Notepad++")]
    [InlineData("chrome", "Google Chrome")]
    [InlineData("word", null)]
    [InlineData(" ", null)]
    public void A_program_is_found_by_its_name_then_its_beginning_then_a_part_of_it(string wanted, string? found) =>
        AppNames.Find(wanted, Menu, n => n).Should().Be(found);

    [Fact]
    public void A_desktop_entry_is_read_as_the_menus_read_it()
    {
        var entry = DesktopEntries.Read(["[Desktop Entry]", "Type=Application", "Name=Text Editor", "Name[es]=Editor", "Exec=\"/opt/my editor/run\" --new %F", "", "[Desktop Action new]", "Exec=other"])!;

        (entry.Name, entry.Terminal).Should().Be(("Text Editor", false));
        entry.Command.Should().Equal("/opt/my editor/run", "--new");
    }

    [Theory]
    [InlineData("mousepad", "Mousepad")]
    [InlineData("text editor", "Mousepad")]
    [InlineData("spreadsheet", "Calc")]
    [InlineData("Mousepad (Simple Text Editor)", "Mousepad")]
    [InlineData("photos", null)]
    public void A_program_is_found_by_its_sort_and_its_words_too(string wanted, string? found)
    {
        AppEntry[] menu =
        [
            new("Mousepad", ["m"], false) { Kind = "Simple Text Editor", Keywords = ["Text", "Notes"] },
            new("Calc", ["c"], false) { Keywords = ["Spreadsheet", "Table"] },
        ];
        DesktopEntries.Find(wanted, menu)?.Name.Should().Be(found);
    }

    [Theory]
    [InlineData("NoDisplay=true")]
    [InlineData("Hidden=true")]
    public void An_entry_the_menus_leave_out_is_no_program(string line) =>
        DesktopEntries.Read(["[Desktop Entry]", "Type=Application", "Name=x", "Exec=x", line]).Should().BeNull();

    [Fact]
    public void The_person_s_own_entry_stands_for_the_system_s()
    {
        var root = Directory.CreateTempSubdirectory("entries-").FullName;
        void Put(string folder, string name) =>
            File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(root, folder, "applications")).FullName, "a.desktop"), $"[Desktop Entry]\nType=Application\nName={name}\nExec=a\n");
        Put("system", "System's");
        Put("home", "Mine");
        var set = new Dictionary<string, string> { ["XDG_DATA_HOME"] = Path.Combine(root, "home"), ["XDG_DATA_DIRS"] = Path.Combine(root, "system") };

        DesktopEntries.All(set.GetValueOrDefault).Should().ContainSingle().Which.Name.Should().Be("Mine");
    }

#pragma warning disable CA1416 // The numbering of keys asks nothing of an X server.
    [Theory]
    [InlineData("org.xfce.mousepad", "mousepad")]
    [InlineData("Google-chrome", "google-chrome")]
    [InlineData("Alacritty", "alacritty")]
    [InlineData("", "unknown")]
    public void A_window_s_program_is_named_as_a_person_knows_it(string type, string program) => XWindows.ProgramOf(type).Should().Be(program);

    [Theory]
    [InlineData("Enter", 0xFF0D)]
    [InlineData("f4", 0xFFC1)]
    [InlineData("s", 0x73)]
    [InlineData("ñ", 0xF1)]
    [InlineData("€", 0x010020AC)]
    public void A_key_has_its_number_in_X(string key, int symbol) => XKeyboard.Symbol(key).Should().Be((nuint)symbol);

    [Fact]
    public void What_is_no_key_has_none() => (XKeyboard.Symbol("banana"), XKeyboard.Symbol(new Rune('\u0007'))).Should().Be(((nuint?)null, (nuint?)null));
#pragma warning restore CA1416
}
