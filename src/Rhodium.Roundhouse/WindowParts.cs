using Rhodium.Roundhouse.TitleBars;

namespace Rhodium.Roundhouse;

/// <summary>Which parts of a window are the computer's, and which are Roundhouse's to draw.</summary>
/// <param name="IsBarMerged">Whether the bar is the window's title bar.</param>
/// <param name="HasMenuBar">Whether the menus go in the computer's own menu bar, which also has their keys.</param>
public sealed record WindowParts(bool IsBarMerged, bool HasMenuBar)
{
    public static WindowParts ForThisComputer { get; } = new(TitleBarRules.Merges(), OperatingSystem.IsMacOS());
}
