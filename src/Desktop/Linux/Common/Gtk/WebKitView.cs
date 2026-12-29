using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.App;

namespace TheKrystalShip.Desktop.Linux.Common.Gtk;

/// <summary>A web view of WebKitGTK for a page that hears and speaks. Made and used on the app's thread.</summary>
[SupportedOSPlatform("linux")]
internal sealed unsafe class WebKitView : IPageView
{
    // The pages share what they keep, so that a choice made on the one holds on the other.
    private static nint s_context;
    private static readonly Lazy<string> Link = new(() =>
    {
        using var from = new StreamReader(typeof(WebKitView).Assembly.GetManifestResourceStream("link.js")!);
        return from.ReadToEnd();
    });

    private readonly nint _window;
    private readonly nint _view;
    private readonly Action<string> _heard;
    private readonly Action<string> _failed;
    private GCHandle _self;

    /// <param name="window">The window of GTK's it fills.</param>
    /// <param name="zoom">How many pixels of the desktop one of the page's takes.</param>
    /// <param name="ground">What shows where the page draws nothing.</param>
    /// <param name="kept">The folder of what its pages keep.</param>
    /// <param name="heard">Told each message of the page, as JSON.</param>
    /// <param name="failed">Told why, when its browser has gone.</param>
    public WebKitView(nint window, double zoom, G.Colour ground, string kept, Uri page, Action<string> heard, Action<string> failed)
    {
        (_window, _heard, _failed) = (window, heard, failed);
        _self = GCHandle.Alloc(this);
        var self = GCHandle.ToIntPtr(_self);
        if (s_context == 0)
            s_context = G.webkit_web_context_new_with_website_data_manager(
                G.New(G.webkit_website_data_manager_get_type(), ("base-data-directory", G.Text, Path.Combine(kept, "data")), ("base-cache-directory", G.Text, Path.Combine(kept, "cache"))));

        const int topFrame = 1, atStart = 0, allowed = 0;
        var messages = G.webkit_user_content_manager_new();
        G.g_signal_connect_data(messages, "script-message-received::app", (nint)(delegate* unmanaged<nint, nint, nint, void>)&OnMessage, self, 0, 0);
        _ = G.webkit_user_content_manager_register_script_message_handler(messages, "app");
        var script = G.webkit_user_script_new(Link.Value, topFrame, atStart, 0, 0);
        G.webkit_user_content_manager_add_script(messages, script);
        G.webkit_user_script_unref(script);

        // The page plays with no press, which an app may do and a site may not.
        var policies = G.New(G.webkit_website_policies_get_type(), ("autoplay", G.webkit_autoplay_policy_get_type(), allowed));
        _view = G.New(G.webkit_web_view_get_type(), ("web-context", G.webkit_web_context_get_type(), s_context), ("user-content-manager", G.webkit_user_content_manager_get_type(), messages),
            ("website-policies", G.webkit_website_policies_get_type(), policies));
        G.g_object_unref(messages);
        G.g_object_unref(policies);
        var settings = G.webkit_web_view_get_settings(_view);
        G.webkit_settings_set_enable_media_stream(settings, 1);
        G.webkit_settings_set_media_playback_requires_user_gesture(settings, 0);
        G.webkit_web_view_set_background_color(_view, ground);
        G.webkit_web_view_set_zoom_level(_view, zoom);
        G.g_signal_connect_data(_view, "permission-request", (nint)(delegate* unmanaged<nint, nint, nint, int>)&OnPermission, self, 0, 0);
        G.g_signal_connect_data(_view, "web-process-terminated", (nint)(delegate* unmanaged<nint, int, nint, void>)&OnEnded, self, 0, 0);
        G.gtk_container_add(window, _view);
        G.gtk_widget_show_all(_view);
        G.webkit_web_view_load_uri(_view, page.AbsoluteUri);
    }

    private static WebKitView? Of(nint self) => self == 0 ? null : GCHandle.FromIntPtr(self).Target as WebKitView;

    [UnmanagedCallersOnly]
    private static void OnMessage(nint manager, nint result, nint self) => GtkApp.Try(() =>
    {
        if (G.Take(G.jsc_value_to_string(G.webkit_javascript_result_get_js_value(result))) is { } json)
            Of(self)?._heard(json);
    });

    // Nothing but the app's own pages opens in it, and they ask for the microphone alone.
    [UnmanagedCallersOnly]
    private static int OnPermission(nint view, nint request, nint self)
    {
        G.webkit_permission_request_allow(request);
        return 1;
    }

    [UnmanagedCallersOnly] private static void OnEnded(nint view, int why, nint self) => GtkApp.Try(() => Of(self)?._failed("The web view's browser ended"));

    public void Zoom(double zoom) => G.webkit_web_view_set_zoom_level(_view, zoom);

    public void Tell(string json) => G.webkit_web_view_evaluate_javascript(_view, $"window.tksTell({json})", -1, 0, 0, 0, 0, 0);

    public void Dispose()
    {
        if (!_self.IsAllocated)
            return;
        G.gtk_container_remove(_window, _view);
        // Its signals carry the handle, and are gone with the view.
        _self.Target = null;
    }
}
