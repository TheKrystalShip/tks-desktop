using Tmds.DBus.Protocol;

using TheKrystalShip.Desktop.Linux.Common;
using TheKrystalShip.Desktop.Screen;

namespace Desktop.Tests;

/// <summary>What is made of what the programs of Linux tell, by AT-SPI and MPRIS.</summary>
public sealed class AccessibleTests
{
    private const States Seen = States.Showing | States.Enabled | States.Sensitive;

    private static Accessible Thing(Role role, string name, Area area, States states = Seen, params Accessible[] within)
    {
        var thing = new Accessible(role, states, name, area);
        thing.Within.AddRange(within);
        return thing;
    }

    private static Accessible Window(params Accessible[] within) => Thing(Role.Frame, "Harbour", new Area(100, 100, 800, 600), Seen, within);

    private static readonly Area Somewhere = new(200, 200, 80, 20);

    [Theory]
    [InlineData((int)Role.Button, ControlKind.Button)]
    [InlineData((int)Role.Link, ControlKind.Link)]
    [InlineData((int)Role.TableCell, ControlKind.Item)]
    [InlineData((int)Role.PageTab, ControlKind.Tab)]
    [InlineData((int)Role.Entry, ControlKind.Field)]
    [InlineData((int)Role.ComboBox, ControlKind.Choice)]
    [InlineData((int)Role.Heading, ControlKind.Text)]
    public void A_thing_is_of_the_kind_its_role_says(int role, ControlKind kind) =>
        Window(Thing((Role)role, "it", Somewhere)).Controls(folder: false).Should().ContainSingle().Which.Kind.Should().Be(kind);

    [Fact]
    public void What_does_not_show_is_left_out_with_all_that_is_in_it() =>
        Window(Thing(Role.Panel, "", Somewhere, States.Enabled, Thing(Role.Button, "Save", Somewhere))).Controls(folder: false).Should().BeEmpty();

    [Fact]
    public void A_text_is_a_field_where_it_can_be_written_in()
    {
        var controls = Window(Thing(Role.Text, "note", Somewhere, Seen | States.Editable), Thing(Role.Text, "read", Somewhere)).Controls(folder: false);

        controls.Select(c => c.Kind).Should().Equal(ControlKind.Field, ControlKind.Text);
    }

    [Fact]
    public void A_password_is_never_told()
    {
        var field = Thing(Role.Password, "Password", Somewhere);
        field.Value = "secret";

        Window(field).Controls(folder: false).Should().ContainSingle().Which.Value.Should().BeNull();
    }

    [Fact]
    public void What_is_ticked_chosen_or_grey_is_told()
    {
        var controls = Window(
            Thing(Role.CheckBox, "Return", Somewhere, Seen | States.Checked), Thing(Role.CheckBox, "Meal", Somewhere), Thing(Role.RadioButton, "First", Somewhere, Seen | States.Checked),
            Thing(Role.ToggleButton, "Bold", Somewhere), Thing(Role.Button, "Pay", Somewhere, States.Showing)).Controls(folder: false);

        controls.Select(c => c.On).Should().Equal(true, false, null, null, null);
        controls[2].Selected.Should().BeTrue();
        controls[4].Enabled.Should().BeFalse();
    }

    [Fact]
    public void A_page_without_a_place_fills_what_it_stands_in_and_says_whether_it_goes_on()
    {
        var pane = new Area(100, 180, 800, 520);
        Accessible Page(int bottom) => Window(Thing(Role.InternalFrame, "", pane, Seen, Thing(Role.DocumentWeb, "Harbour", default, Seen | States.Busy, Thing(Role.Section, "", new Area(100, 180, 800, bottom - 180)))));

        var page = Page(3000).Controls(folder: false).Should().ContainSingle().Subject;
        (page.Kind, page.Area, page.Busy, page.GoesOn).Should().Be((ControlKind.Page, pane, true, true));
        Page(700).Controls(folder: false)[0].GoesOn.Should().BeFalse();
    }

    [Fact]
    public void What_is_scrolled_out_of_its_part_is_cut_to_what_shows()
    {
        var controls = Window(Thing(Role.ScrollPane, "", new Area(100, 200, 300, 100), Seen,
            Thing(Role.ListItem, "half", new Area(100, 290, 300, 20)), Thing(Role.ListItem, "gone", new Area(100, 400, 300, 20)))).Controls(folder: true);

        controls.Should().ContainSingle().Which.Should().Match<ControlInfo>(c => c.Name == "half" && c.Area == new Area(100, 290, 300, 10) && c.Opens);
    }

    [Fact]
    public void What_stands_in_a_dialog_is_the_dialogs() =>
        Window(Thing(Role.Dialog, "Cookies?", Somewhere, Seen | States.Modal, Thing(Role.Button, "Refuse", Somewhere)), Thing(Role.Button, "Book", Somewhere))
            .Controls(folder: false).Select(c => c.Dialog).Should().Equal("Cookies?", null);

    [Fact]
    public void What_a_dialog_lists_of_files_opens_and_the_places_beside_it_do_not() =>
        Window(Thing(Role.FileChooser, "Save", Somewhere, Seen, Thing(Role.ListItem, "Home", Somewhere), Thing(Role.TableCell, "Documents", Somewhere)))
            .Controls(folder: false).Select(c => c.Opens).Should().Equal(false, true);

    [Fact]
    public void The_mark_before_a_line_of_a_list_is_no_part_of_its_name() =>
        Window(Thing(Role.ListItem, "• Tide table", Somewhere)).Controls(folder: false).Should().ContainSingle().Which.Name.Should().Be("Tide table");

    [Fact]
    public void An_open_menu_covers_its_things_and_a_closed_one_is_a_name_in_the_bar()
    {
        var (open, pdf) = (new Area(100, 140, 200, 30), new Area(100, 170, 200, 30));
        var bar = Thing(Role.MenuBar, "", new Area(100, 110, 800, 30), Seen,
            Thing(Role.Menu, "File", new Area(100, 110, 50, 30), Seen, Thing(Role.MenuItem, "Open", open), Thing(Role.MenuItem, "Print", pdf)),
            Thing(Role.Menu, "Edit", new Area(150, 110, 50, 30), Seen, Thing(Role.MenuItem, "Undo", Somewhere, States.Enabled)));

        var controls = Window(bar).Controls(folder: false);

        controls.Select(c => c.Name).Should().Equal("File", "Open", "Print", "Edit");
        controls.Where(c => c.Menu is not null).Select(c => (c.Name, c.Menu)).Should().Equal(("Open", new MenuInfo(new Area(100, 140, 200, 60), true)), ("Print", new MenuInfo(new Area(100, 140, 200, 60), true)));
    }

    private static Dictionary<string, VariantValue> Song(string status, string title) => new()
    {
        ["PlaybackStatus"] = status, ["CanPlay"] = true, ["CanPause"] = true, ["CanGoNext"] = false,
        ["Metadata"] = new Dict<string, VariantValue> { ["xesam:title"] = title, ["xesam:artist"] = new Tmds.DBus.Protocol.Array<string>(["Ana", "Bo"]) }.AsVariantValue(),
    };

    [Fact]
    public void A_song_is_told_with_its_makers_and_what_its_program_can_do() =>
        Mpris.Of("org.mpris.MediaPlayer2.firefox.instance_1_2", "Mozilla Firefox", Song("Playing", "Harbour")).Should()
            .Be(new Playing("org.mpris.MediaPlayer2.firefox.instance_1_2", 0, "Mozilla Firefox", "Harbour", "Ana, Bo", true, false, MediaActs.Play | MediaActs.Pause));

    [Fact]
    public void A_program_with_nothing_on_is_left_out() => Mpris.Of("org.mpris.MediaPlayer2.vlc", "VLC", Song("Stopped", "")).Should().BeNull();

    [Fact]
    public void One_song_told_of_twice_is_one_and_what_plays_is_meant()
    {
        Playing One(string source, string title, bool plays) => new(source, 0, source, title, "", plays, false, MediaActs.None);

        Mpris.Ordered([One("a", "Rain", false), One("b", "Harbour", true), One("c", "Harbour", true)]).Select(p => (p.Source, p.Meant)).Should().Equal(("a", false), ("b", true));
        Mpris.Ordered([One("a", "Rain", false)]).Should().ContainSingle().Which.Meant.Should().BeTrue();
    }

    [Fact]
    public void Things_move_unless_one_desktop_says_that_they_should_not()
    {
        Motion.Moves(default, default, default).Should().BeTrue();
        Motion.Moves(1u, true, "1").Should().BeFalse();
        Motion.Moves(0u, false, default).Should().BeFalse();
        Motion.Moves(default, default, "0").Should().BeFalse();
        Motion.Moves(0u, true, "0.5").Should().BeTrue();
    }
}
