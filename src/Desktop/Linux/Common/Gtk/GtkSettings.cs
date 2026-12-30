using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.App;
using TheKrystalShip.Desktop.Tools;

namespace TheKrystalShip.Desktop.Linux.Common.Gtk;

/// <summary>The app's one ordinary window: its settings, and on the first start what it has to get.</summary>
[SupportedOSPlatform("linux")]
internal sealed unsafe class GtkSettings : ISettingsWindow
{
    private const int Width = 900, Height = 680;

    // Krystal Blue Dark's canvas, until the page draws its own palette's.
    private static readonly G.Colour Ground = new() { Red = 0x0B / 255.0, Green = 0x0F / 255.0, Blue = 0x14 / 255.0, Alpha = 1 };

    private readonly SettingsAsked _asked;
    private readonly WebKitView _view;
    private GCHandle _self;

    public GtkSettings(SettingsAsked asked, string kept)
    {
        const int ordinary = 0, dialog = 1;
        _asked = asked;
        _self = GCHandle.Alloc(this);
        Handle = G.gtk_window_new(ordinary);
        var bounds = asked.Monitor.Bounds;
        var (width, height) = (Math.Min(bounds.Width, (int)(Width * asked.Monitor.Scale)), Math.Min(bounds.Height, (int)(Height * asked.Monitor.Scale)));
        G.gtk_window_set_title(Handle, asked.Title);
        // The agent knows by the first name that this window is not for it.
        G.gtk_window_set_wmclass(Handle, OffLimits.SettingsWindow, "tks-assistant");
        // A manager that gives every window a tile of the screen lets this one float.
        G.gtk_window_set_type_hint(Handle, dialog);
        _ = G.gtk_window_set_icon_from_file(Handle, GtkApp.Picture, 0);
        G.gtk_window_set_default_size(Handle, width, height);
        G.gtk_window_move(Handle, bounds.X + (bounds.Width - width) / 2, bounds.Y + (bounds.Height - height) / 2);
        var self = GCHandle.ToIntPtr(_self);
        G.g_signal_connect_data(Handle, "delete-event", (nint)(delegate* unmanaged<nint, nint, nint, int>)&OnClose, self, 0, 0);
        G.g_signal_connect_data(Handle, "focus-in-event", (nint)(delegate* unmanaged<nint, nint, nint, int>)&OnFocus, self, 0, 0);
        _view = new WebKitView(Handle, asked.Monitor.Scale, Ground, kept, asked.Page, asked.Heard, why => DesktopApp.Log("Settings: " + why));
        G.gtk_widget_show_all(Handle);
        Front();
    }

    public nint Handle { get; }

    private static GtkSettings? Of(nint self) => GCHandle.FromIntPtr(self).Target as GtkSettings;

    // The app closes it, once this call has returned.
    [UnmanagedCallersOnly]
    private static int OnClose(nint window, nint e, nint self)
    {
        GtkApp.Try(() => Of(self)?._asked.Closed());
        return 1;
    }

    [UnmanagedCallersOnly]
    private static int OnFocus(nint window, nint e, nint self)
    {
        GtkApp.Try(() => Of(self)?._asked.Fronted());
        return 0;
    }

    public void Front() => G.gtk_window_present(Handle);

    public void Tell(string json) => _view.Tell(json);

    // The title bar is the window manager's.
    public void Dark(bool dark)
    {
    }

    public void Dispose()
    {
        _view.Dispose();
        _self.Target = null;
        G.gtk_widget_destroy(Handle);
    }
}
