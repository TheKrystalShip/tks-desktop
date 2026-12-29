using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.Marshalling;
using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Windows;

/// <summary>A program of the Start menu: what it is called, and what Windows starts it by.</summary>
internal sealed record StartApp(string Name, string AppId);

/// <summary>Starts a program by the name a person calls it: the Start menu's, or a program file Windows knows.</summary>
[SupportedOSPlatform("windows10.0.19041")]
internal static partial class Programs
{
    public static bool Open(string name)
    {
        var wanted = name.Trim();
        return wanted.Length > 0 && (AppNames.Find(wanted, StartMenu(), a => a.Name) is { } app ? Start(@"shell:AppsFolder\" + app.AppId) : Start(wanted));
    }

    /// <summary>Has the shell open a program or an address; false when it knows no way to.</summary>
    public static bool Start(string what)
    {
        try
        {
            using var _ = Process.Start(new ProcessStartInfo(what) { UseShellExecute = true });
            return true;
        }
        catch (Win32Exception)
        {
            return false;
        }
    }

    /// <summary>Every program of the Start menu, those of the Store included, as Windows' own folder of them lists it.</summary>
    internal static List<StartApp> StartMenu()
    {
        const uint nameShown = 0, nameWithin = 0x80018001;
        var enumItems = new Guid("94f60519-2850-4924-aa5a-d15e84868039");
        CoInitializeEx(0, 0);
        Marshal.ThrowExceptionForHR(SHCreateItemFromParsingName("shell:AppsFolder", 0, typeof(IShellItem).GUID, out var folder));
        folder.BindToHandler(0, enumItems, typeof(IEnumShellItems).GUID, out var items);
        var apps = new List<StartApp>();
        while (items.Next(1, out var item, out _) == 0 && item is not null)
            apps.Add(new StartApp(NameOf(item, nameShown), NameOf(item, nameWithin)));
        return apps;
    }

    /// <summary>What the Start menu calls the program Windows knows by <paramref name="appId"/>; null when it has none.</summary>
    internal static string? NameOf(string appId)
    {
        CoInitializeEx(0, 0);
        return SHCreateItemFromParsingName(@"shell:AppsFolder\" + appId, 0, typeof(IShellItem).GUID, out var item) == 0 ? NameOf(item, 0) : null;
    }

    private static string NameOf(IShellItem item, uint kind)
    {
        item.GetDisplayName(kind, out var text);
        try
        {
            return Marshal.PtrToStringUni(text) ?? "";
        }
        finally
        {
            Marshal.FreeCoTaskMem(text);
        }
    }

    [LibraryImport("ole32")] private static partial int CoInitializeEx(nint reserved, uint kind);

    [LibraryImport("shell32", StringMarshalling = StringMarshalling.Utf16)]
    private static partial int SHCreateItemFromParsingName(string name, nint context, in Guid type, out IShellItem item);
}

[GeneratedComInterface]
[Guid("43826d1e-e718-42ee-bc55-a1e261c37bfe")]
internal partial interface IShellItem
{
    void BindToHandler(nint context, in Guid handler, in Guid type, out IEnumShellItems items);

    void GetParent(out IShellItem parent);

    void GetDisplayName(uint kind, out nint name);
}

[GeneratedComInterface]
[Guid("70629033-e363-4a28-a567-0db78006e6d7")]
internal partial interface IEnumShellItems
{
    [PreserveSig]
    int Next(uint count, out IShellItem? item, out uint fetched);
}
