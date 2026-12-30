using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;

namespace Rhodium.Desktop.Shells;

/// <summary>
/// The screen, and what the system's own bar leaves of it. Whatever has to stay clear of the bar asks this, so only one place knows
/// where the bar is.
/// </summary>
/// <param name="Width">How wide the screen is.</param>
/// <param name="Height">How tall the screen is.</param>
/// <param name="Top">How much of its top is taken.</param>
public readonly record struct DesktopRoom(int Width, int Height, int Top)
{
    /// <summary>What there is under the menu bar.</summary>
    public static DesktopRoom UnderMenuBar(int width, int height) => new(width, height, DesktopLook.MenuBarHeight);

    /// <summary>All of the screen.</summary>
    public Rect Screen => new(0, 0, Width, Height);

    /// <summary>What's left. It's empty rather than less than nothing on a screen with no room at all.</summary>
    public Rect Inside => new(0, Top, Width, Math.Max(0, Height - Top));
}
