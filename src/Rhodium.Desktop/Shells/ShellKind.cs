namespace Rhodium.Desktop.Shells;

/// <summary>An arrangement of the desktop: where the system's bar and the panel are, and where a window's buttons and menus go.</summary>
public enum ShellKind
{
    /// <summary>
    /// The bar is along the top, with the menus of the window in front. The panel floats above the bottom. It's what the system starts
    /// with, and goes back to.
    /// </summary>
    Dock,

    /// <summary>The bar is along the bottom, with the panel in it. Each window has its own menus, under a title bar of its own.</summary>
    Taskbar,
}
