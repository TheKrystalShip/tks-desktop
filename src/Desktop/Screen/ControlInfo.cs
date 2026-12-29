namespace TheKrystalShip.Desktop.Screen;

/// <summary>What sort of thing a control is, as a person would call it.</summary>
public enum ControlKind
{
    Button,
    Link,
    Item,
    Tab,
    Menu,
    Check,
    Radio,
    Field,
    Choice,
    Slider,
    Text,

    /// <summary>A document that is only read, such as a web page: it holds the others that stand within it.</summary>
    Page,
}

/// <summary>A thing in a window as its program names it to the system, for those who cannot see it.</summary>
/// <param name="Name">Its name, on one line.</param>
/// <param name="Area">Where it stands, in the desktop's pixels, cut to what its window shows of it.</param>
/// <param name="Enabled">Whether it can be used.</param>
/// <param name="Focused">Whether it has the keyboard.</param>
/// <param name="Selected">Whether it is chosen among those beside it.</param>
/// <param name="On">Whether it is ticked or switched on; null for what is never either.</param>
/// <param name="Value">What a field holds; null when it has no value or keeps it secret.</param>
/// <param name="Opens">Whether it does something more than being selected, as a file in a list opens.</param>
/// <param name="Dialog">The dialog within its window that it stands in, by name, empty for one with no name; null when it stands in none.</param>
/// <param name="Busy">Whether it is a page that is still loading.</param>
/// <param name="GoesOn">Whether it is a page with more of it below what its window shows.</param>
/// <param name="Menu">The menu it stands in; null when it stands in none.</param>
public sealed record ControlInfo(
    string Name, ControlKind Kind, Area Area, bool Enabled = true, bool Focused = false, bool Selected = false, bool? On = null, string? Value = null,
    bool Opens = false, string? Dialog = null, bool Busy = false, bool GoesOn = false, MenuInfo? Menu = null);

/// <summary>A menu that drops down or stands beside the pointer, and no bar of menus.</summary>
/// <param name="Area">What it covers.</param>
/// <param name="Apart">Whether it is a window of its own, which is there only while it is open. A web page draws its menus within itself, and may have one that always stands there.</param>
public sealed record MenuInfo(Area Area, bool Apart);
