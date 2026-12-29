using System.Runtime.Versioning;

using TheKrystalShip.Desktop.App;
using TheKrystalShip.Desktop.Linux.Common.Gtk;
using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Linux.X11;

/// <summary>
/// The window of the words on X11, at the top of the screen in the middle, over the bubble. It is see-through where a compositor blends the windows. Without one it would be a black
/// sheet, so it stands off the screen there: the page hears and speaks, and shows nothing.
/// </summary>
[SupportedOSPlatform("linux")]
internal sealed class XPage : IPageWindow
{
    // Room for a side at its widest and the shadow around it, twice, and for the card below the bubble with an answer and what was captured.
    private const int Width = 800, Height = 600;

    private readonly XEyes _eyes;
    private readonly string _kept;
    private readonly nint _window;
    private WebKitView? _view;

    public XPage(XEyes eyes, string kept)
    {
        const int over = 1, notification = 11;
        (_eyes, _kept) = (eyes, kept);
        _window = G.gtk_window_new(over);
        G.gtk_window_set_type_hint(_window, notification);
        G.gtk_widget_set_app_paintable(_window, 1);
        if (G.gdk_screen_get_rgba_visual(G.gtk_widget_get_screen(_window)) is var visual and not 0)
            G.gtk_widget_set_visual(_window, visual);
        G.gtk_window_set_default_size(_window, Width, Height);
        G.gtk_widget_realize(_window);
        var shown = G.gtk_widget_get_window(_window);
        Id = (nint)G.gdk_x11_window_get_xid(shown);
        var nowhere = G.cairo_region_create();
        G.gdk_window_input_shape_combine_region(shown, nowhere, 0, 0);
        G.cairo_region_destroy(nowhere);
        // Its number is the server's, and what is said of it is said over the app's own connection.
        lock (eyes.Gate)
        {
            eyes.Properties.DrawsItsOwnShadow(Id);
            eyes.Properties.IsTheAssistants(Id);
            X.XSync(eyes.Display, 0);
        }
    }

    /// <summary>The X server's number of it.</summary>
    public nint Id { get; }

    public Area Area { get; private set; }

    public double Scale { get; private set; } = 1;

    public bool Stand(MonitorInfo monitor)
    {
        Area room;
        bool blended;
        lock (_eyes.Gate)
            (room, blended) = (_eyes.Properties.Room(monitor), _eyes.Properties.Composited);
        var (width, height) = ((int)(Width * monitor.Scale), (int)(Height * monitor.Scale));
        var area = new Area(blended ? room.X + (room.Width - width) / 2 : -width - 100, room.Y, width, height);
        if (area == Area)
            return false;
        (Area, Scale) = (area, monitor.Scale);
        // GTK counts in units of its own where the person's desktop has it draw twice as large.
        var unit = G.gdk_window_get_scale_factor(G.gtk_widget_get_window(_window));
        G.gtk_window_move(_window, area.X / unit, area.Y / unit);
        G.gtk_window_resize(_window, width / unit, height / unit);
        G.gtk_widget_show_all(_window);
        _view?.Zoom(Scale / unit);
        return true;
    }

    public IPageView Open(Uri page, Action<string> heard, Action<string> failed) =>
        _view = new WebKitView(_window, Scale / G.gdk_window_get_scale_factor(G.gtk_widget_get_window(_window)), default, _kept, page, heard, failed);

    public void Copy(string text)
    {
        const nint clipboard = 69;
        G.gtk_clipboard_set_text(G.gtk_clipboard_get(clipboard), text, -1);
    }

    public void Dispose() => G.gtk_widget_destroy(_window);
}
