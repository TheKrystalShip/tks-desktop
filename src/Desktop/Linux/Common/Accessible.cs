using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Linux.Common;

/// <summary>What sort a thing says it is, by the numbers of AT-SPI (<c>atspi-constants.h</c>).</summary>
internal enum Role
{
    Alert = 2, CheckBox = 7, CheckMenuItem = 8, ColumnHeader = 10, ComboBox = 11, Dialog = 16, FileChooser = 19, Frame = 23, Icon = 26, Image = 27, InternalFrame = 28, Label = 29, List = 31, ListItem = 32,
    Menu = 33, MenuBar = 34, MenuItem = 35, PageTab = 37, Panel = 39, Password = 40, PopupMenu = 41, Button = 43, RadioButton = 44, RadioMenuItem = 45, ScrollPane = 49, Separator = 50, Slider = 51, SpinButton = 52,
    Table = 55, TableCell = 56, TableColumnHeader = 57, TearoffMenuItem = 59, Text = 61, ToggleButton = 62, TreeTable = 66, Viewport = 68, Window = 69, Paragraph = 73, Entry = 79, Chart = 80, DocumentFrame = 82,
    Heading = 83, Section = 85, Link = 88, TableRow = 90, TreeItem = 91, DocumentText = 94, DocumentWeb = 95, DocumentEmail = 96, Grouping = 99, Static = 116, ButtonWithMenu = 129, Switch = 130,
}

/// <summary>What a thing says of how it is, by the places of AT-SPI's bits.</summary>
[Flags]
internal enum States : ulong
{
    None = 0,
    Active = 1UL << 1, Busy = 1UL << 3, Checked = 1UL << 4, Editable = 1UL << 7, Enabled = 1UL << 8, Focused = 1UL << 12, Modal = 1UL << 16, Pressed = 1UL << 20, Selected = 1UL << 23, Sensitive = 1UL << 24,
    Showing = 1UL << 25,
}

/// <summary>A thing in a window as its program tells of it over AT-SPI, with what stands in it.</summary>
/// <param name="Area">Where it stands on the desktop; empty when it does not say.</param>
internal sealed record Accessible(Role Role, States States, string Name, Area Area)
{
    /// <summary>What it is called; for a field without a name of its own, what the label beside it says.</summary>
    public string Name { get; set; } = Name;

    /// <summary>What a field holds; null for what holds nothing, or was not asked.</summary>
    public string? Value { get; set; }

    /// <summary>The words that stand in it itself, where it has no name; empty when nobody asked.</summary>
    public string Words { get; set; } = "";

    /// <summary>Whether it may hold words of a page without being called by them.</summary>
    public bool MayHoldWords => Name.Length == 0 && !Is(States.Editable) && Role is Role.Paragraph or Role.Section or Role.Static or Role.Text or Role.ListItem or Role.TableCell;

    public List<Accessible> Within { get; } = [];

    public bool Is(States state) => (States & state) != 0;

    private static readonly HashSet<Role> InMenus = [Role.MenuItem, Role.CheckMenuItem, Role.RadioMenuItem, Role.Menu, Role.Separator, Role.TearoffMenuItem];

    /// <summary>What a person sees of it and of all that stands in it, in the order the program has them.</summary>
    /// <param name="folder">Whether its window shows a folder, whose things open.</param>
    public List<ControlInfo> Controls(bool folder)
    {
        var found = new List<ControlInfo>();
        foreach (var thing in Within)
            thing.Tell(found, new Around(Area, null, null, null, folder, Role == Role.FileChooser));
        return found;
    }

    /// <param name="Room">The area of the nearest thing around it that says its own.</param>
    /// <param name="Cut">What shows of the part that scrolls and that it stands in.</param>
    /// <param name="Folder">Whether its window shows a folder.</param>
    /// <param name="Files">Whether it stands in a dialog that lists files, beside places that a click goes to at once.</param>
    private readonly record struct Around(Area Room, Area? Cut, string? Dialog, MenuInfo? Menu, bool Folder, bool Files);

    private void Tell(List<ControlInfo> found, Around around)
    {
        if (!Is(States.Showing))
            return;
        // A web page may say nothing of its own area, and fills what it stands in.
        var area = Area.IsEmpty && IsPage ? around.Room : Area;
        if (around.Cut is { } cut)
            area = area.Within(cut);
        if (KindOf() is { } kind && !area.IsEmpty)
        {
            var on = Is(States.Checked | States.Pressed);
            found.Add(new ControlInfo(
                Role == Role.ListItem ? Name.TrimStart(Bullets) : Name, kind, area, Is(States.Enabled | States.Sensitive), Is(States.Focused), Is(States.Selected) || (Role is Role.RadioButton && on),
                kind == ControlKind.Check || (on && Role == Role.ToggleButton) ? on : null, Role == Role.Password ? null : Value,
                Opens: kind == ControlKind.Item && (around.Folder || (around.Files && Role is Role.TableCell or Role.Icon)), around.Dialog, Busy: IsPage && Is(States.Busy), GoesOn: IsPage && Within.Any(t => t.Area.Bottom > area.Bottom + Hair), around.Menu));
        }

        var inner = around with { Room = Area.IsEmpty ? around.Room : Area };
        if (Role is Role.ScrollPane or Role.Viewport || IsPage)
            inner = inner with { Cut = area };
        if (around.Dialog is null && (Role is Role.Dialog or Role.Alert or Role.FileChooser || (Is(States.Modal) && Role is not (Role.Frame or Role.Window))))
            inner = inner with { Dialog = Name, Files = around.Files || Role == Role.FileChooser };
        // A menu that is open has things in it that show. It stands over whatever it was opened from.
        if (Role is Role.Menu or Role.PopupMenu && Within.Where(t => t.Is(States.Showing) && InMenus.Contains(t.Role)).ToList() is { Count: > 0 } open)
            inner = inner with { Menu = new MenuInfo(open.Aggregate(default(Area), (all, t) => all.Around(t.Area)), Apart: true), Cut = null };
        foreach (var thing in Within)
            thing.Tell(found, inner);
    }

    // What a page draws before the lines of a list, and a browser takes for a part of them.
    private static readonly char[] Bullets = ['•', '◦', '▪', '‣', ' '];

    // A page that is scrolled to its end may stop a hair before it.
    private const int Hair = 8;

    private bool IsPage => Role is Role.DocumentWeb or Role.DocumentFrame or Role.DocumentEmail || (Role == Role.DocumentText && !Is(States.Editable));

    private ControlKind? KindOf() => Role switch
    {
        _ when IsPage => ControlKind.Page,
        Role.Button or Role.ToggleButton or Role.ButtonWithMenu => ControlKind.Button,
        Role.CheckBox or Role.Switch => ControlKind.Check,
        Role.ComboBox or Role.SpinButton => ControlKind.Choice,
        Role.Entry or Role.Password => ControlKind.Field,
        Role.Text or Role.DocumentText or Role.Paragraph or Role.Section when Is(States.Editable) => ControlKind.Field,
        Role.Link => ControlKind.Link,
        Role.ListItem or Role.TreeItem or Role.TableCell or Role.TableRow or Role.Icon => ControlKind.Item,
        Role.Menu or Role.MenuItem or Role.CheckMenuItem or Role.RadioMenuItem => ControlKind.Menu,
        Role.RadioButton => ControlKind.Radio,
        Role.Slider => ControlKind.Slider,
        Role.PageTab => ControlKind.Tab,
        Role.Label or Role.Static or Role.Heading or Role.Text or Role.Paragraph => ControlKind.Text,
        _ => null,
    };

    /// <summary>The words that show in it.</summary>
    public IEnumerable<ControlInfo> Written() => Within.Where(t => t.Is(States.Showing)).SelectMany(t =>
        t.Words.Length > 0 && !t.Area.IsEmpty ? t.Written().Prepend(new ControlInfo(t.Words, ControlKind.Text, t.Area)) : t.Written());

    /// <summary>The pictures, tables and groups in it that show.</summary>
    public IEnumerable<ShapeInfo> Shapes()
    {
        foreach (var thing in Within.Where(t => t.Is(States.Showing)))
        {
            ShapeKind? kind = thing.Role switch
            {
                Role.Image or Role.Icon or Role.Chart => ShapeKind.Picture,
                Role.Table or Role.TreeTable => ShapeKind.Table,
                Role.Grouping or Role.Panel or Role.Section => ShapeKind.Group,
                _ => null,
            };
            if (kind is { } it && !thing.Area.IsEmpty)
                yield return new ShapeInfo(it, thing.Area, thing.Name);
            foreach (var shape in thing.Shapes())
                yield return shape;
        }
    }
}
