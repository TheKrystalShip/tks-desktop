using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace TheKrystalShip.Desktop.Linux.Common.Gtk;

/// <summary>GTK 3, and WebKitGTK that goes with it, as far as the app calls them. Both are loaded with the first call, so the agent runs without them.</summary>
[SupportedOSPlatform("linux")]
internal static unsafe partial class G
{
    private const string Glib = "libglib-2.0.so.0", GObject = "libgobject-2.0.so.0", Gtk = "libgtk-3.so.0", Gdk = "libgdk-3.so.0", Cairo = "libcairo.so.2";
    private const string WebKit = "libwebkit2gtk-4.1.so.0", Script = "libjavascriptcoregtk-4.1.so.0";

    /// <summary>A value of any type, as a property is given one.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct Value { public nuint Type; public long One, Two; }

    [StructLayout(LayoutKind.Sequential)]
    public struct Colour { public double Red, Green, Blue, Alpha; }

    [StructLayout(LayoutKind.Sequential)]
    public struct Error { public uint Domain; public int Code; public byte* Message; }

    [LibraryImport(Glib)] public static partial uint g_idle_add_full(int priority, delegate* unmanaged<nint, int> what, nint data, nint gone);
    [LibraryImport(Glib)] public static partial void g_free(nint memory);
    [LibraryImport(Glib)] public static partial void g_error_free(Error* error);

    [LibraryImport(GObject, StringMarshalling = StringMarshalling.Utf8)] public static partial nuint g_signal_connect_data(nint of, string signal, nint how, nint data, nint gone, int flags);
    [LibraryImport(GObject)] public static partial void g_object_unref(nint one);
    [LibraryImport(GObject)] public static partial nint g_object_ref_sink(nint one);
    [LibraryImport(GObject, StringMarshalling = StringMarshalling.Utf8)] public static partial void g_object_set_property(nint of, string name, in Value value);
    [LibraryImport(GObject)] public static partial nint g_object_new_with_properties(nuint type, uint count, byte** names, Value* values);
    [LibraryImport(GObject)] public static partial Value* g_value_init(Value* value, nuint type);
    [LibraryImport(GObject)] public static partial void g_value_set_object(Value* value, nint one);
    [LibraryImport(GObject)] public static partial void g_value_set_enum(Value* value, int one);
    [LibraryImport(GObject, StringMarshalling = StringMarshalling.Utf8)] public static partial void g_value_set_string(Value* value, string text);
    [LibraryImport(GObject)] public static partial void g_value_unset(Value* value);

    /// <summary>The type of a text, which GObject fixes for good.</summary>
    public const nuint Text = 16 << 2;

    [LibraryImport(Gtk)] public static partial int gtk_init_check(nint count, nint arguments);
    [LibraryImport(Gtk)] public static partial void gtk_main();
    [LibraryImport(Gtk)] public static partial void gtk_main_quit();
    [LibraryImport(Gtk)] public static partial nint gtk_window_new(int kind);
    [LibraryImport(Gtk, StringMarshalling = StringMarshalling.Utf8)] public static partial void gtk_window_set_title(nint window, string title);
    [LibraryImport(Gtk, StringMarshalling = StringMarshalling.Utf8)] public static partial void gtk_window_set_wmclass(nint window, string name, string type);
    [LibraryImport(Gtk, StringMarshalling = StringMarshalling.Utf8)] public static partial void gtk_window_set_role(nint window, string role);
    [LibraryImport(Gtk, StringMarshalling = StringMarshalling.Utf8)] public static partial int gtk_window_set_icon_from_file(nint window, string file, nint error);
    [LibraryImport(Gtk)] public static partial void gtk_window_set_default_size(nint window, int width, int height);
    [LibraryImport(Gtk)] public static partial void gtk_window_set_type_hint(nint window, int hint);
    [LibraryImport(Gtk)] public static partial void gtk_window_move(nint window, int x, int y);
    [LibraryImport(Gtk)] public static partial void gtk_window_resize(nint window, int width, int height);
    [LibraryImport(Gtk)] public static partial void gtk_window_present(nint window);
    [LibraryImport(Gtk)] public static partial void gtk_container_add(nint container, nint one);
    [LibraryImport(Gtk)] public static partial void gtk_container_remove(nint container, nint one);
    [LibraryImport(Gtk)] public static partial void gtk_widget_set_app_paintable(nint widget, int on);
    [LibraryImport(Gtk)] public static partial void gtk_widget_set_visual(nint widget, nint visual);
    [LibraryImport(Gtk)] public static partial void gtk_widget_set_size_request(nint widget, int width, int height);
    [LibraryImport(Gtk)] public static partial nint gtk_widget_get_screen(nint widget);
    [LibraryImport(Gtk)] public static partial nint gtk_widget_get_window(nint widget);
    [LibraryImport(Gtk)] public static partial void gtk_widget_realize(nint widget);
    [LibraryImport(Gtk)] public static partial void gtk_widget_show_all(nint widget);
    [LibraryImport(Gtk)] public static partial void gtk_widget_destroy(nint widget);
    [LibraryImport(Gtk)] public static partial void gtk_widget_set_sensitive(nint widget, int on);

    [LibraryImport(Gtk)] public static partial nint gtk_menu_new();
    [LibraryImport(Gtk, StringMarshalling = StringMarshalling.Utf8)] public static partial nint gtk_menu_item_new_with_label(string label);
    [LibraryImport(Gtk)] public static partial nint gtk_separator_menu_item_new();
    [LibraryImport(Gtk)] public static partial void gtk_menu_shell_append(nint menu, nint item);
    [LibraryImport(Gtk)] public static partial void gtk_menu_popup(nint menu, nint shell, nint item, nint place, nint data, uint button, uint time);
    [LibraryImport(Gtk)] public static partial uint gtk_get_current_event_time();

    [LibraryImport(Gtk, StringMarshalling = StringMarshalling.Utf8)] public static partial nint gtk_status_icon_new_from_file(string file);
    [LibraryImport(Gtk, StringMarshalling = StringMarshalling.Utf8)] public static partial void gtk_status_icon_set_tooltip_text(nint icon, string text);
    [LibraryImport(Gtk, StringMarshalling = StringMarshalling.Utf8)] public static partial void gtk_status_icon_set_title(nint icon, string text);
    [LibraryImport(Gtk)] public static partial void gtk_status_icon_set_visible(nint icon, int on);

    [LibraryImport(Gtk)] public static partial nint gtk_message_dialog_new(nint parent, int flags, int kind, int buttons, nint format);
    [LibraryImport(Gtk)] public static partial int gtk_dialog_run(nint dialog);
    [LibraryImport(Gtk, StringMarshalling = StringMarshalling.Utf8)] public static partial nint gtk_file_chooser_native_new(string title, nint parent, int action, nint accept, nint cancel);
    [LibraryImport(Gtk)] public static partial int gtk_native_dialog_run(nint dialog);
    [LibraryImport(Gtk)] public static partial nint gtk_file_chooser_get_filename(nint chooser);
    [LibraryImport(Gtk, StringMarshalling = StringMarshalling.Utf8)] public static partial int gtk_file_chooser_set_current_folder(nint chooser, string folder);
    [LibraryImport(Gtk)] public static partial void gtk_file_chooser_add_filter(nint chooser, nint filter);
    [LibraryImport(Gtk)] public static partial nint gtk_file_filter_new();
    [LibraryImport(Gtk, StringMarshalling = StringMarshalling.Utf8)] public static partial void gtk_file_filter_set_name(nint filter, string name);
    [LibraryImport(Gtk, StringMarshalling = StringMarshalling.Utf8)] public static partial void gtk_file_filter_add_pattern(nint filter, string pattern);
    [LibraryImport(Gtk)] public static partial nint gtk_clipboard_get(nint selection);
    [LibraryImport(Gtk, StringMarshalling = StringMarshalling.Utf8)] public static partial void gtk_clipboard_set_text(nint clipboard, string text, int length);

    [LibraryImport(Gdk, StringMarshalling = StringMarshalling.Utf8)] public static partial void gdk_set_allowed_backends(string names);
    [LibraryImport(Gdk)] public static partial nint gdk_screen_get_rgba_visual(nint screen);
    [LibraryImport(Gdk)] public static partial int gdk_screen_is_composited(nint screen);
    [LibraryImport(Gdk)] public static partial void gdk_window_input_shape_combine_region(nint window, nint region, int x, int y);
    [LibraryImport(Gdk)] public static partial int gdk_window_get_scale_factor(nint window);
    [LibraryImport(Gdk)] public static partial nuint gdk_x11_window_get_xid(nint window);
    [LibraryImport(Cairo)] public static partial nint cairo_region_create();
    [LibraryImport(Cairo)] public static partial void cairo_region_destroy(nint region);

    [LibraryImport(WebKit)] public static partial nuint webkit_web_view_get_type();
    [LibraryImport(WebKit)] public static partial nuint webkit_website_policies_get_type();
    [LibraryImport(WebKit)] public static partial nuint webkit_autoplay_policy_get_type();
    [LibraryImport(WebKit)] public static partial nuint webkit_website_data_manager_get_type();
    [LibraryImport(WebKit)] public static partial nuint webkit_web_context_get_type();
    [LibraryImport(WebKit)] public static partial nuint webkit_user_content_manager_get_type();
    [LibraryImport(WebKit)] public static partial nint webkit_web_context_new_with_website_data_manager(nint manager);
    [LibraryImport(WebKit)] public static partial nint webkit_user_content_manager_new();
    [LibraryImport(WebKit, StringMarshalling = StringMarshalling.Utf8)] public static partial int webkit_user_content_manager_register_script_message_handler(nint manager, string name);
    [LibraryImport(WebKit, StringMarshalling = StringMarshalling.Utf8)] public static partial nint webkit_user_script_new(string source, int frames, int when, nint allowed, nint blocked);
    [LibraryImport(WebKit)] public static partial void webkit_user_script_unref(nint script);
    [LibraryImport(WebKit)] public static partial void webkit_user_content_manager_add_script(nint manager, nint script);
    [LibraryImport(WebKit)] public static partial nint webkit_javascript_result_get_js_value(nint result);
    [LibraryImport(WebKit)] public static partial nint webkit_web_view_get_settings(nint view);
    [LibraryImport(WebKit)] public static partial void webkit_settings_set_enable_media_stream(nint settings, int on);
    [LibraryImport(WebKit)] public static partial void webkit_settings_set_media_playback_requires_user_gesture(nint settings, int on);
    [LibraryImport(WebKit)] public static partial void webkit_settings_set_enable_developer_extras(nint settings, int on);
    [LibraryImport(WebKit)] public static partial void webkit_settings_set_enable_write_console_messages_to_stdout(nint settings, int on);
    [LibraryImport(WebKit)] public static partial void webkit_web_view_set_background_color(nint view, in Colour colour);
    [LibraryImport(WebKit)] public static partial void webkit_web_view_set_zoom_level(nint view, double zoom);
    [LibraryImport(WebKit, StringMarshalling = StringMarshalling.Utf8)] public static partial void webkit_web_view_load_uri(nint view, string address);
    [LibraryImport(WebKit, StringMarshalling = StringMarshalling.Utf8)]
    public static partial void webkit_web_view_evaluate_javascript(nint view, string script, nint length, nint world, nint source, nint cancellable, nint done, nint data);
    [LibraryImport(WebKit)] public static partial void webkit_permission_request_allow(nint request);
    [LibraryImport(Script)] public static partial nint jsc_value_to_string(nint value);

    /// <summary>A text GLib made, which is let go of.</summary>
    public static string? Take(nint text)
    {
        var taken = Marshal.PtrToStringUTF8(text);
        g_free(text);
        return taken;
    }

    /// <summary>Makes an object with what it can only be given as it is made.</summary>
    public static nint New(nuint type, params ReadOnlySpan<(string Name, nuint Type, object Is)> properties)
    {
        var names = stackalloc byte*[properties.Length];
        var values = stackalloc Value[properties.Length];
        for (var i = 0; i < properties.Length; i++)
        {
            var (name, kind, given) = properties[i];
            names[i] = (byte*)Marshal.StringToCoTaskMemUTF8(name);
            values[i] = default;
            g_value_init(&values[i], kind);
            switch (given)
            {
                case nint one: g_value_set_object(&values[i], one); break;
                case int one: g_value_set_enum(&values[i], one); break;
                case string text: g_value_set_string(&values[i], text); break;
            }
        }

        var made = g_object_new_with_properties(type, (uint)properties.Length, names, values);
        for (var i = 0; i < properties.Length; i++)
        {
            Marshal.FreeCoTaskMem((nint)names[i]);
            g_value_unset(&values[i]);
        }

        return made;
    }
}
