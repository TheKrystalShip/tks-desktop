using TheKrystalShip.Desktop.Windows;

namespace Desktop.Tests;

public class ProgramsTests
{
#pragma warning disable CA1416 // The choice among names asks nothing of Windows.
    private static readonly StartApp[] Menu =
    [
        new("Uninstall Notepad++", "u"), new("Notepad++", "npp"), new("Notepad", "np"), new("Google Chrome", "chrome"), new("Microsoft Edge", "edge"),
    ];

    [Theory]
    [InlineData("notepad", "np")]
    [InlineData("Notepad+", "npp")]
    [InlineData("chrome", "chrome")]
    [InlineData("word", null)]
    public void A_program_is_found_by_its_name_then_its_beginning_then_a_part_of_it(string wanted, string? id) =>
        Programs.Find(wanted, Menu)?.AppId.Should().Be(id);
#pragma warning restore CA1416
}
