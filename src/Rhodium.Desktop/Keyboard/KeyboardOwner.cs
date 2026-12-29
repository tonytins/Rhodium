using Rhodium.Desktop.Views;

namespace Rhodium.Desktop.Keyboard;

/// <summary>What a key press is for.</summary>
internal enum KeyOwner
{
    /// <summary>The way back to the prompt, which nothing can take.</summary>
    Exit,

    /// <summary>The menu that's open.</summary>
    Menu,

    /// <summary>The menu bar, which it opens.</summary>
    MenuBar,

    /// <summary>The windows: which is in front, and where it is.</summary>
    Windows,

    /// <summary>The menu item with that shortcut.</summary>
    Shortcut,

    /// <summary>The window in front.</summary>
    Window,
}

/// <summary>
/// Decides who gets a key. It's the only place that does, and it gives each press to one of them, so a press never does two
/// things.
/// </summary>
internal static class KeyboardOwner
{
    /// <param name="isShortcut">Whether a menu item has it as its shortcut, even one that's turned off.</param>
    /// <param name="isWanted">Whether what has the keyboard has a use for it that comes before a shortcut.</param>
    public static KeyOwner Of(KeyPress key, bool isMenuOpen, bool isShortcut, bool isWanted = false) => key switch
    {
        { Key: DesktopKey.Character, Character: 'q', Control: true, Shift: true, Alt: false } => KeyOwner.Exit,
        _ when isMenuOpen => KeyOwner.Menu,
        { Key: DesktopKey.F10 } => KeyOwner.MenuBar,
        { Key: DesktopKey.Tab, Alt: true, Control: false } => KeyOwner.Windows,
        { Key: DesktopKey.Left or DesktopKey.Right or DesktopKey.Up or DesktopKey.Down, Control: true, Alt: true } =>
            KeyOwner.Windows,
        _ when isWanted => KeyOwner.Window,
        _ when isShortcut => KeyOwner.Shortcut,
        _ => KeyOwner.Window,
    };
}
