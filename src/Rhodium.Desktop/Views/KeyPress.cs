namespace Rhodium.Desktop.Views;

/// <summary>A key as the desktop sees it.</summary>
public enum DesktopKey
{
    /// <summary>One that types something, which <see cref="KeyPress.Character"/> has.</summary>
    Character,
    Backspace,
    Delete,
    Enter,
    Escape,
    Tab,
    Left,
    Right,
    Up,
    Down,
    Home,
    End,
    PageUp,
    PageDown,
    F10,
}

/// <summary>A key that was pressed, with what was held down with it.</summary>
/// <param name="Character">What it types. With Ctrl or Alt held, the letter or digit on the key, in lower case.</param>
public readonly record struct KeyPress(
    DesktopKey Key, char Character = '\0', bool Control = false, bool Shift = false, bool Alt = false);
