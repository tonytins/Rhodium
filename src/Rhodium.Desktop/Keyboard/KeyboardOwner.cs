using Rhodium.Desktop.Views;

namespace Rhodium.Desktop.Keyboard;

/// <summary>What a key press is for.</summary>
internal enum KeyOwner
{
    /// <summary>The lock screen, which has every key while it's up.</summary>
    LockScreen,

    /// <summary>What puts the lock screen up.</summary>
    Lock,

    /// <summary>The way back to the prompt, which only the lock screen can take.</summary>
    Exit,

    /// <summary>What's open, to end some of it.</summary>
    RunningApps,

    /// <summary>What a popup has open to choose from.</summary>
    Choices,

    /// <summary>The menu that's open.</summary>
    Menu,

    /// <summary>The menu bar, which it opens.</summary>
    MenuBar,

    /// <summary>The panel, which it puts the keyboard on or takes it off.</summary>
    PanelToggle,

    /// <summary>The panel, while the keyboard is on it.</summary>
    Panel,

    /// <summary>What's open beside the windows: a drawer, or what's under a status item.</summary>
    Drawer,

    /// <summary>The windows: which is in front, and where it is.</summary>
    Windows,

    /// <summary>The menu item with that shortcut.</summary>
    Shortcut,

    /// <summary>The window in front.</summary>
    Window,
}

/// <summary>What there is that could have a key.</summary>
/// <param name="IsShortcut">Whether a menu item has it as its shortcut, even one that's turned off.</param>
/// <param name="IsWanted">Whether what has the keyboard has a use for it that comes before a shortcut.</param>
/// <param name="IsOnPanel">Whether the keyboard is on the panel.</param>
/// <param name="IsOnDrawer">Whether it's on what's open beside the windows, rather than the one in front.</param>
/// <param name="IsChoosing">Whether a popup is open.</param>
/// <param name="IsCovered">Whether a window of the system's is over everything.</param>
/// <param name="IsLocked">Whether the lock screen has it.</param>
internal readonly record struct KeyChoices(
    bool IsMenuOpen, bool IsShortcut, bool IsWanted = false, bool IsOnPanel = false, bool IsOnDrawer = false, bool IsChoosing = false,
    bool IsCovered = false, bool IsLocked = false);

/// <summary>
/// Decides who gets a key. It's the only place that does, and it gives each press to one of them, so a press never does two
/// things.
/// </summary>
internal static class KeyboardOwner
{
    public static KeyOwner Of(KeyPress key, KeyChoices choices) => key switch
    {
        _ when choices.IsLocked => KeyOwner.LockScreen,
        { Key: DesktopKey.Character, Character: 'l', Control: true, Alt: true, Shift: false } => KeyOwner.Lock,
        { Key: DesktopKey.Character, Character: 'q', Control: true, Shift: true, Alt: false } => KeyOwner.Exit,

        // Cosmos' keyboard for ARM64 has no Delete, and a Mac's delete key is Backspace.
        { Key: DesktopKey.Delete or DesktopKey.Backspace, Control: true, Alt: true } => KeyOwner.RunningApps,
        _ when choices.IsCovered => KeyOwner.Window,
        _ when choices.IsChoosing => KeyOwner.Choices,
        _ when choices.IsMenuOpen => KeyOwner.Menu,
        { Key: DesktopKey.F10 } => KeyOwner.MenuBar,
        { Key: DesktopKey.Tab, Alt: true, Control: true } => KeyOwner.PanelToggle,
        { Key: DesktopKey.Tab, Alt: true, Control: false } => KeyOwner.Windows,
        { Key: DesktopKey.Left or DesktopKey.Right or DesktopKey.Up or DesktopKey.Down, Control: true, Alt: true } =>
            KeyOwner.Windows,
        _ when choices.IsOnPanel => KeyOwner.Panel,
        { Key: DesktopKey.Character, Character: 'w', Control: true, Shift: false, Alt: false } when choices.IsOnDrawer => KeyOwner.Drawer,
        _ when choices.IsWanted => choices.IsOnDrawer ? KeyOwner.Drawer : KeyOwner.Window,
        _ when choices.IsShortcut => KeyOwner.Shortcut,
        _ => choices.IsOnDrawer ? KeyOwner.Drawer : KeyOwner.Window,
    };
}
