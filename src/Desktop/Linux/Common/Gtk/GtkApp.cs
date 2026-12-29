using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.App;

namespace TheKrystalShip.Desktop.Linux.Common.Gtk;

/// <summary>GTK's loop on the app's thread, the icon in the tray where a bar has one, and the menu that the icon and the bubble open.</summary>
[SupportedOSPlatform("linux")]
internal sealed unsafe class GtkApp : IAppWindow
{
    // GTK gives a call one pointer of its own, and the app has one loop.
    private static GtkApp? s_one;

    private readonly ConcurrentQueue<Action> _asked = new();
    private readonly string _title;
    private readonly nint _icon;
    private readonly PosixSignalRegistration[] _ended;
    private int _chosen;
    private bool _choosing;
    private bool _quitting;

    public Action? Menu { get; set; }

    /// <summary>The app's picture, beside the program.</summary>
    public static string Picture => Path.Combine(AppContext.BaseDirectory, "app.png");

    /// <summary>Opens GTK on the screen, once for the program.</summary>
    /// <exception cref="InvalidOperationException">There is no screen.</exception>
    /// <exception cref="DllNotFoundException">GTK is not on this computer.</exception>
    public static void Open()
    {
        if (G.gtk_init_check(0, 0) == 0)
            throw new InvalidOperationException("There is no screen the assistant could be shown on.");
    }

    public GtkApp(string title)
    {
        _title = title;
        s_one = this;
        _icon = G.gtk_status_icon_new_from_file(Picture);
        G.gtk_status_icon_set_title(_icon, title);
        G.gtk_status_icon_set_tooltip_text(_icon, title);
        G.g_signal_connect_data(_icon, "activate", (nint)(delegate* unmanaged<nint, nint, void>)&Pressed, 0, 0, 0);
        G.g_signal_connect_data(_icon, "popup-menu", (nint)(delegate* unmanaged<nint, uint, uint, nint, void>)&Asked, 0, 0, 0);
        // The person's session ends, or somebody ends the app by its process: it closes as by its menu.
        _ended = [.. new[] { PosixSignal.SIGTERM, PosixSignal.SIGINT, PosixSignal.SIGHUP }.Select(s => PosixSignalRegistration.Create(s, context =>
        {
            context.Cancel = true;
            Do(Quit);
        }))];
    }

    public void Do(Action what)
    {
        const int soon = 0;
        _asked.Enqueue(what);
        G.g_idle_add_full(soon, &Handle, 0, 0);
    }

    [UnmanagedCallersOnly]
    private static int Handle(nint _)
    {
        while (s_one?._asked.TryDequeue(out var what) == true)
            Try(what);
        return 0;
    }

    /// <summary>Nothing thrown may pass into GTK.</summary>
    public static void Try(Action what)
    {
        try
        {
            what();
        }
        catch (Exception ex)
        {
            DesktopApp.Log("The app's window failed: " + ex);
        }
    }

    [UnmanagedCallersOnly] private static void Pressed(nint icon, nint data) => Try(() => s_one?.Menu?.Invoke());

    [UnmanagedCallersOnly] private static void Asked(nint icon, uint button, uint time, nint data) => Try(() => s_one?.Menu?.Invoke());

    public void Run() => G.gtk_main();

    // A menu that is open has a loop of its own within this one, and is left first.
    public void Quit()
    {
        _quitting = true;
        G.gtk_main_quit();
    }

    public int Choose(params (string Text, bool Usable)[] items)
    {
        if (_choosing)
            return -1;
        var menu = G.gtk_menu_new();
        G.g_object_ref_sink(menu);
        for (var i = 0; i < items.Length; i++)
        {
            var item = items[i].Text.Length == 0 ? G.gtk_separator_menu_item_new() : G.gtk_menu_item_new_with_label(items[i].Text);
            G.gtk_widget_set_sensitive(item, items[i].Usable ? 1 : 0);
            G.g_signal_connect_data(item, "activate", (nint)(delegate* unmanaged<nint, nint, void>)&Chosen, i, 0, 0);
            G.gtk_menu_shell_append(menu, item);
        }

        (_chosen, _choosing) = (-1, true);
        G.g_signal_connect_data(menu, "selection-done", (nint)(delegate* unmanaged<nint, nint, void>)&Closed, 0, 0, 0);
        G.gtk_widget_show_all(menu);
        G.gtk_menu_popup(menu, 0, 0, 0, 0, 0, G.gtk_get_current_event_time());
        G.gtk_main();
        _choosing = false;
        G.gtk_widget_destroy(menu);
        G.g_object_unref(menu);
        if (_quitting)
            G.gtk_main_quit();
        return _chosen;
    }

    [UnmanagedCallersOnly]
    private static void Chosen(nint item, nint place)
    {
        if (s_one is { } one)
            one._chosen = (int)place;
    }

    [UnmanagedCallersOnly]
    private static void Closed(nint menu, nint data)
    {
        if (s_one is { _choosing: true })
            G.gtk_main_quit();
    }

    public void Tell(string problem) => Say(_title, problem);

    /// <summary>The same where the app has no loop yet.</summary>
    public static void Say(string title, string problem)
    {
        const int warning = 1, close = 2;
        var dialog = G.gtk_message_dialog_new(0, 0, warning, close, 0);
        G.gtk_window_set_title(dialog, title);
        var text = default(G.Value);
        G.g_value_init(&text, G.Text);
        G.g_value_set_string(&text, problem);
        G.g_object_set_property(dialog, "text", text);
        G.g_value_unset(&text);
        G.gtk_window_present(dialog);
        _ = G.gtk_dialog_run(dialog);
        G.gtk_widget_destroy(dialog);
    }

    public void Dispose()
    {
        foreach (var one in _ended)
            one.Dispose();
        G.gtk_status_icon_set_visible(_icon, 0);
        G.g_object_unref(_icon);
        s_one = null;
    }
}
