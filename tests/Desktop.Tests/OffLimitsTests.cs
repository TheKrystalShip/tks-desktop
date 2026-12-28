using TheKrystalShip.Desktop.Screen;
using TheKrystalShip.Desktop.Tools;

namespace Desktop.Tests;

/// <summary>The list of what the agent does not use is a file: the person's own when there is one.</summary>
public class OffLimitsTests
{
    private readonly string _program = Directory.CreateTempSubdirectory("program-").FullName;
    private readonly string _settings = Directory.CreateTempSubdirectory("settings-").FullName;

    private void Shipped(string json) => File.WriteAllText(Path.Combine(_program, OffLimits.FileName), json);

    private void Own(string json) =>
        File.WriteAllText(Path.Combine(Directory.CreateDirectory(Path.Combine(_settings, "tks-desktop")).FullName, OffLimits.FileName), json);

    private static WindowInfo Window(string program, string title = "x", bool elevated = false) => new(1, title, program, "Window", default, Elevated: elevated);

    [Fact]
    public void The_person_s_own_file_stands_for_the_one_that_came_along()
    {
        Shipped("""{ "programs": [{ "group": "a", "reason": "no", "programs": ["cmd"] }] }""");
        OffLimits.Read(_program, _settings).Reason(Window("cmd")).Should().Be("no");

        Own("""
            {
              // Terminals are fine; the bank is not.
              "tools": ["drag"],
              "programs": [{ "group": "bank", "reason": "{name} is the person's bank.", "programs": ["Bank"], "names": ["savings"], }],
            }
            """);
        var own = OffLimits.Read(_program, _settings);

        own.Reason(Window("cmd")).Should().BeNull();
        own.Reason(Window("bank", "My account")).Should().Be("'My account' is the person's bank.");
        own.ReasonToOpen("Savings Manager").Should().Be("'Savings Manager' is the person's bank.");
        own.Tools.Should().Equal("drag");
    }

    [Fact]
    public void An_administrator_s_window_is_off_limits_whatever_the_file_says()
    {
        Shipped("{}");
        OffLimits.Read(_program, _settings).Reason(Window("regedit", elevated: true)).Should().Contain("runs as administrator");
    }

    [Fact]
    public void A_page_off_limits_leaves_its_browser_to_be_opened()
    {
        Shipped("""{ "programs": [{ "group": "chat", "reason": "no", "programs": ["chrome"], "title": "Assistant" }] }""");
        var list = OffLimits.Read(_program, _settings);

        list.ReasonToOpen("chrome").Should().BeNull();
        list.Reason(Window("chrome", "News - Google Chrome")).Should().BeNull();
        list.Reason(Window("chrome", "Assistant - Google Chrome")).Should().Be("no");
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("""{ "program": [] }""")]
    [InlineData("""{ "programs": [{ "group": "a", "programs": ["cmd"] }] }""")]
    [InlineData("""{ "programs": null }""")]
    [InlineData("null")]
    public void A_file_that_does_not_read_is_named_and_never_taken_for_an_empty_one(string json)
    {
        Shipped("{}");
        Own(json);

        FluentActions.Invoking(() => OffLimits.Read(_program, _settings)).Should().Throw<FormatException>().WithMessage($"*{_settings}*");
    }

    [Fact]
    public void With_no_file_at_all_there_is_nothing_to_go_by() =>
        FluentActions.Invoking(() => OffLimits.Read(_program, _settings)).Should().Throw<FormatException>();

    [Fact]
    public void What_the_person_chooses_holds_from_the_next_turn_on_and_the_list_beside_it_stays()
    {
        Shipped("""{ "programs": [{ "group": "terminals", "reason": "no", "programs": ["cmd"] }, { "group": "chat", "reason": "no", "programs": ["chrome"], "title": "Assistant" }] }""");
        var list = OffLimits.Read(_program, _settings);
        var path = OffLimitsChoices.PathIn(_settings);
        list.HasTerminals.Should().BeTrue();

        new OffLimitsChoices { Terminals = false }.With(new ChosenProgram("KeePass", "keepass")).Write(path);
        list.Reason(Window("cmd")).Should().Be("no");
        list.Refresh();

        list.Reason(Window("cmd")).Should().BeNull();
        list.Reason(Window("keepass", "Passwords")).Should().StartWith("'Passwords' is a program the person keeps you out of");
        list.ReasonToOpen("KeePass").Should().NotBeNull();
        list.Reason(Window("chrome", "Assistant - Google Chrome")).Should().Be("no");
        OffLimitsChoices.Read(path).Without("KeePass").Programs.Should().BeEmpty();
    }

    [Fact]
    public void Choices_that_do_not_read_lift_nothing()
    {
        Shipped("""{ "programs": [{ "group": "terminals", "reason": "no", "programs": ["cmd"] }] }""");
        var list = OffLimits.Read(_program, _settings);
        Directory.CreateDirectory(Path.Combine(_settings, "tks-desktop"));
        File.WriteAllText(OffLimitsChoices.PathIn(_settings), "{ \"terminals\": fal");

        FluentActions.Invoking(list.Refresh).Should().Throw<FormatException>();
        list.Reason(Window("cmd")).Should().Be("no");
        FluentActions.Invoking(() => OffLimits.Read(_program, _settings)).Should().Throw<FormatException>();
    }

    [Fact]
    public void The_assistant_does_not_change_its_own_settings() =>
        new OffLimits(new OffLimitsFile()).Reason(new WindowInfo(1, "TKS Assistant settings", "tks-desktop", OffLimits.SettingsWindow, default)).Should().Contain("your own settings");
}
