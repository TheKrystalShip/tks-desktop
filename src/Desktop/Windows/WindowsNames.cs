using System.Runtime.Versioning;

using TheKrystalShip.Desktop.Clipboards;
using TheKrystalShip.Desktop.Screen;

namespace TheKrystalShip.Desktop.Windows;

/// <summary>What stands in a window and in the menus it has open, by UI Automation.</summary>
[SupportedOSPlatform("windows10.0.19041")]
internal sealed class WindowsNames : INames, IDisposable
{
    private readonly Automation _automation = new();

    public IReadOnlyList<ControlInfo> Controls(WindowInfo window) => _automation.Read([.. OpenWindows.PopupsOf(window), window.Id], OpenWindows.BoundsOf);

    /// <summary>What stands in a window alone, without its menus.</summary>
    public IReadOnlyList<ControlInfo> Within(WindowInfo window) => _automation.Read([window.Id], OpenWindows.BoundsOf);

    // Windows has every text of a page among the names.
    public IReadOnlyList<ControlInfo> Written(WindowInfo window) => [];

    public IReadOnlyList<ShapeInfo> Shapes(WindowInfo window) => _automation.Shapes(window.Id);

    public IReadOnlyList<ScrollPart> Scrolling(WindowInfo window) => _automation.Scrolling([.. OpenWindows.PopupsOf(window), window.Id]);

    public string? Selected(WindowInfo window) => _automation.SelectedText(window.Id, ClipboardHistory.MostText);

    public bool CursorAtStart(WindowInfo window) => _automation.CursorAtStart();

    public void Dispose() => _automation.Dispose();
}
