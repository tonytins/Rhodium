using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;

namespace Rhodium.Desktop.Shells;

/// <summary>
/// The screen, and what the system's own bar leaves of it. Whatever has to stay clear of the bar asks this, so only one place knows
/// where the bar is.
/// </summary>
/// <param name="Width">How wide the screen is.</param>
/// <param name="Height">How tall the screen is.</param>
/// <param name="Shell">What says which edge the bar is along.</param>
public readonly record struct DesktopRoom(int Width, int Height, ShellKind Shell = ShellKind.Dock)
{
    /// <summary>All of the screen.</summary>
    public Rect Screen => new(0, 0, Width, Height);

    /// <summary>Whether the bar is along the bottom, so what's in it opens upwards.</summary>
    public bool IsBarAtBottom => Shell == ShellKind.Taskbar;

    /// <summary>The system's bar.</summary>
    public Rect Bar => IsBarAtBottom
        ? new(0, Height - DesktopLook.TaskbarHeight, Width, DesktopLook.TaskbarHeight)
        : new(0, 0, Width, DesktopLook.MenuBarHeight);

    /// <summary>What's left. It's empty rather than less than nothing on a screen with no room at all.</summary>
    public Rect Inside => new(0, IsBarAtBottom ? 0 : Bar.Bottom, Width, Math.Max(0, Height - Bar.Height));
}
