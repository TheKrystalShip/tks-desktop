using TheKrystalShip.Desktop.Tools;

namespace Desktop.Tests;

public sealed class PathsTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("tks-desktop-").FullName;

    private string With(string name)
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllText(path, "");
        return path;
    }

    [Fact]
    public void A_folder_and_a_document_are_found_the_document_without_its_ending_too()
    {
        var letter = With("letter to Ana.txt");

        Paths.Find(_folder).Path.Should().Be(_folder);
        Paths.Find(letter).Path.Should().Be(letter);
        Paths.Find(Path.Combine(_folder, "Letter to Ana")).Path.Should().Be(letter);
    }

    [Theory]
    [InlineData("setup.exe")]
    [InlineData("run.BAT")]
    [InlineData("shortcut.lnk")]
    [InlineData("script.ps1")]
    [InlineData("noending")]
    public void What_would_run_is_not_opened(string name)
    {
        With(name);

        Paths.Find(Path.Combine(_folder, name)).Why.Should().Contain("Start a program with open_app");
        Paths.Find(Path.Combine(_folder, Path.GetFileNameWithoutExtension(name))).Path.Should().BeNull();
    }

    [Fact]
    public void What_is_not_there_and_what_could_be_two_files_say_so()
    {
        With("budget.txt");
        With("budget.xlsx");

        Paths.Find(Path.Combine(_folder, "nothing")).Why.Should().StartWith("There is no ");
        Paths.Find(Path.Combine(_folder, "budget")).Why.Should().Contain("More than one");
    }

    [Theory]
    [InlineData("Documents", false)]
    [InlineData("/home/ana", true)]
    public void A_name_on_the_screen_is_no_path(string text, bool path) => Paths.Is(text).Should().Be(path && !OperatingSystem.IsWindows());

    public void Dispose() => Directory.Delete(_folder, true);
}
