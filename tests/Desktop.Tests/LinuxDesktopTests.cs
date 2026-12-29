using System.Text;
using System.Text.Json;

using TheKrystalShip.Desktop.Clipboards;
using TheKrystalShip.Desktop.Linux.Common;
using TheKrystalShip.Desktop.Screen;

namespace Desktop.Tests;

public sealed class LinuxDesktopTests
{
    // ---- the clipboard -------------------------------------------------------------------------

    private static ClipboardPart Part(string form, string data) => new(form, Encoding.UTF8.GetBytes(data));

    [Fact]
    public void What_is_copied_is_read_by_its_forms()
    {
        ClipboardForms.SortOf(["TARGETS", "text/html", "UTF8_STRING"]).Should().Be("a text");
        ClipboardForms.SortOf(["TARGETS", "image/bmp", "image/png"]).Should().Be("a picture");
        ClipboardForms.SortOf(["x-special/gnome-copied-files", "UTF8_STRING"]).Should().Be("files");
        ClipboardForms.SortOf(["TARGETS"]).Should().BeNull();
        ClipboardForms.Kept(["TARGETS", "TIMESTAMP", "image/bmp", "image/png", "image/tiff", "text/html"]).Should().Equal("image/png", "text/html");

        var text = ClipboardForms.Of([Part("text/html", "<b>año</b>"), Part("UTF8_STRING", "año")], "geany");
        (text.Text, text.Program, text.Private, text.Parts.Count).Should().Be(("año", "geany", false, 2));
        ClipboardForms.Of([Part("UTF8_STRING", "1234"), Part("x-kde-passwordManagerHint", "secret")], "").Private.Should().BeTrue();
    }

    [Fact]
    public void Files_go_to_a_file_manager_and_come_back_as_they_were()
    {
        string[] files = ["/home/m/My notes/año 100%.txt", "/home/m/b#1.txt"];
        foreach (var cut in new[] { true, false })
        {
            var given = ClipboardForms.Given(new ClipboardContent { Files = files, Cut = cut }, lent: true);
            Encoding.UTF8.GetString(given["x-special/gnome-copied-files"]()).Should().StartWith(cut ? "cut\nfile:///home/m/My%20notes/" : "copy\nfile:///");

            var back = ClipboardForms.Of([.. given.Select(g => new ClipboardPart(g.Key, g.Value()))], "");
            back.Files.Should().Equal(files);
            (back.Cut, back.Text).Should().Be((cut, null));
        }

        ClipboardForms.FilesOf("# from a page\r\nhttps://example.com/a.png\r\nfile:///tmp/a.png\r\n"u8).Files.Should().Equal("/tmp/a.png");
    }

    [Fact]
    public void What_is_lent_for_a_paste_is_kept_out_of_the_person_s_history_and_what_was_theirs_is_given_as_it_was()
    {
        ClipboardForms.Given(new ClipboardContent { Text = "one\r\ntwo" }, lent: true).Should().ContainKey("x-kde-passwordManagerHint").And.ContainKey("UTF8_STRING");
        var theirs = new ClipboardContent { Text = "a", Parts = [Part("text/html", "<i>a</i>"), Part("UTF8_STRING", "a")] };

        var given = ClipboardForms.Given(theirs, lent: false);

        given.Keys.Should().Equal("text/html", "UTF8_STRING");
        Encoding.UTF8.GetString(given["text/html"]()).Should().Be("<i>a</i>");
    }

    [Fact]
    public void A_picture_of_another_program_is_read_whatever_way_its_lines_are_written()
    {
        var pixels = new byte[40 * 30 * 4];
        for (var i = 0; i < pixels.Length; i++)
            pixels[i] = i % 4 == 3 ? (byte)255 : (byte)(i * 7 / 3);
        var shown = new Frame(40, 30, pixels);

        var read = PngFile.Read(shown.Png())!;

        (read.Width, read.Height).Should().Be((40, 30));
        read.Pixels.Where((_, i) => i % 4 != 3).Should().Equal(pixels.Where((_, i) => i % 4 != 3));
        // Two pixels with a palette, the second clear, and a line of the kind that adds what is left of it.
        PngFile.Read(Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAIAAAABCAMAAADD/I+4AAAABlBMVEX/AAAAAP9sof2OAAAAAnRSTlP/AOW3MEoAAAALSURBVHicY2RgBAAABwADTnG/fwAAAABJRU5ErkJggg=="))!
            .Pixels.Should().Equal(0, 0, 255, 255, 255, 255, 255, 255);
        PngFile.Read("not a picture"u8).Should().BeNull();
        PngFile.Read(shown.Png().AsSpan(0, 60)).Should().BeNull();
    }

    // ---- programs ------------------------------------------------------------------------------

    [Fact]
    public void The_text_editor_is_the_one_the_person_chose_and_a_folder_is_never_given_to_a_terminal()
    {
        static AppEntry Entry(string id, string name, string kind, bool shows = false) => new(name, [name.ToLowerInvariant()], Terminal: false) { Id = id, Kind = kind, Shows = shows };
        AppEntry[] all = [Entry("code.desktop", "Code", "Text Editor"), Entry("geany.desktop", "Geany", "Integrated Development Environment"), Entry("kitty-open.desktop", "kitty", ""), Entry("thunar.desktop", "Thunar", "File Manager", shows: true)];
        string? Usual(string type) => type switch { "text/plain" => "geany.desktop", "inode/directory" => "kitty-open.desktop", _ => null };

        DesktopEntries.Find("text editor", all, Usual)!.Name.Should().Be("Geany");
        DesktopEntries.Find("code", all, Usual)!.Name.Should().Be("Code");
        DesktopEntries.Find("file manager", all, Usual)!.Name.Should().Be("Thunar");
        DesktopEntries.ForFolders(all, Usual)!.Name.Should().Be("Thunar");
        DesktopEntries.Find("text editor", all, _ => null)!.Name.Should().Be("Code", "nobody says which it is");
    }

    // ---- i3 ------------------------------------------------------------------------------------

    private static string Window(int number, string more = "") => $$"""{"id":{{100 + number}},"type":"con","layout":"splith","rect":{"x":0,"y":0,"width":9,"height":9},"window":{{number}},"nodes":[],"floating_nodes":[],"focus":[],"fullscreen_mode":0{{more}}}""";

    private static string Split(string layout, params string[] nodes) => $$"""{"id":50,"type":"con","layout":"{{layout}}","rect":{"x":0,"y":0,"width":9,"height":9},"window":null,"nodes":[{{string.Join(',', nodes)}}],"floating_nodes":[],"focus":[],"fullscreen_mode":0}""";

    private static I3Node Desk(string layout, string[] nodes, string floating = "", string hidden = "") => JsonSerializer.Deserialize(
        $$"""
        {"id":1,"type":"root","layout":"splith","rect":{"x":0,"y":0,"width":9,"height":9},"focus":[3,2],"floating_nodes":[],"nodes":[
          {"id":2,"type":"output","name":"__i3","layout":"output","rect":{"x":0,"y":0,"width":9,"height":9},"focus":[],"floating_nodes":[],"nodes":[
            {"id":4,"type":"workspace","name":"__i3_scratch","num":-1,"layout":"splith","rect":{"x":0,"y":0,"width":0,"height":0},"fullscreen_mode":1,"focus":[],"nodes":[],"floating_nodes":[{{hidden}}]}]},
          {"id":3,"type":"output","name":"eDP-1","layout":"output","rect":{"x":0,"y":0,"width":9,"height":9},"focus":[6,5],"floating_nodes":[],"nodes":[
            {"id":5,"type":"workspace","name":"1","num":1,"layout":"splith","rect":{"x":0,"y":0,"width":9,"height":9},"fullscreen_mode":1,"focus":[],"floating_nodes":[],"nodes":[]},
            {"id":6,"type":"workspace","name":"2: mail","num":2,"layout":"{{layout}}","rect":{"x":0,"y":0,"width":9,"height":9},"fullscreen_mode":1,"focus":[],"nodes":[{{string.Join(',', nodes)}}],"floating_nodes":[{{floating}}]}]}]}
        """, I3Json.Default.I3Node)!;

    [Fact]
    public void A_tile_has_a_side_when_it_has_all_of_it()
    {
        var beside = Desk("splith", [Window(1), Window(2), Window(3)]);
        I3.StandOf(beside, 1).Should().Be(new TileStand("2", Has: Side.Left));
        I3.StandOf(beside, 2).Should().Be(new TileStand("2"));
        I3.StandOf(beside, 3)!.Has.Should().Be(Side.Right);
        I3.StandOf(beside, 9).Should().BeNull();

        var stacked = Desk("splith", [Window(1), Split("splitv", Window(2), Window(3))]);
        I3.StandOf(stacked, 2)!.Has.Should().BeNull("it shares the right side");
        // A split that is left with one window in it is that window.
        I3.StandOf(Desk("splitv", [Split("splith", Window(1)), Window(2)]), 1)!.Has.Should().Be(Side.Top);
        I3.StandOf(Desk("tabbed", [Window(1), Window(2)]), 1)!.Has.Should().BeNull();
    }

    [Fact]
    public void One_that_is_alone_floats_fills_the_screen_or_is_out_of_sight_is_told_so()
    {
        I3.StandOf(Desk("splith", [Window(1)]), 1).Should().Be(new TileStand("2", Alone: true));
        I3.StandOf(Desk("splith", [Window(1, ",\"dummy\":1").Replace("\"fullscreen_mode\":0", "\"fullscreen_mode\":1"), Window(2)]), 1)!.Full.Should().BeTrue();
        string Floating(int number) => Split("splith", Window(number)).Replace("\"type\":\"con\",\"layout\":\"splith\",\"rect\":{\"x\":0,\"y\":0,\"width\":9,\"height\":9},\"window\":null", "\"type\":\"floating_con\",\"layout\":\"splith\",\"rect\":{\"x\":0,\"y\":0,\"width\":9,\"height\":9},\"window\":null");
        I3.StandOf(Desk("splith", [Window(1)], floating: Floating(2)), 2).Should().Be(new TileStand("2", Floats: true));
        I3.StandOf(Desk("splith", [Window(1)], hidden: Floating(2)), 2).Should().Be(new TileStand(null));
        I3.ShownIn(Desk("splith", [Window(1)])).Should().Be("2");
    }
}
