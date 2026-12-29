using Cosmos.Kernel.System.Input;
using Rhodium.Desktop.Views;

namespace Rhodium.Kernel.Desktop;

/// <summary>Turns what Cosmos' keyboard reports into the keys the desktop knows.</summary>
internal static class DesktopKeys
{
    /// <summary>Takes every key that's waiting. With none, it makes nothing, since each frame asks.</summary>
    public static IReadOnlyList<KeyPress> Read()
    {
        List<KeyPress>? keys = null;
        while (KeyboardManager.TryReadKey(out var key))
        {
            if (key.Type == KeyEvent.KeyEventType.Make && Translate(key) is { } press)
                (keys ??= []).Add(press);
        }

        return keys ?? (IReadOnlyList<KeyPress>)[];
    }

    private static KeyPress? Translate(KeyEvent key)
    {
        var control = key.Modifiers.HasFlag(ConsoleModifiers.Control);
        var shift = key.Modifiers.HasFlag(ConsoleModifiers.Shift);
        var alt = key.Modifiers.HasFlag(ConsoleModifiers.Alt);
        DesktopKey? special = key.Key switch
        {
            Key.Backspace => DesktopKey.Backspace,
            Key.Delete => DesktopKey.Delete,
            Key.Enter => DesktopKey.Enter,
            Key.Escape => DesktopKey.Escape,
            Key.Tab => DesktopKey.Tab,
            Key.LeftArrow => DesktopKey.Left,
            Key.RightArrow => DesktopKey.Right,
            Key.UpArrow => DesktopKey.Up,
            Key.DownArrow => DesktopKey.Down,
            Key.Home => DesktopKey.Home,
            Key.End => DesktopKey.End,
            Key.PageUp => DesktopKey.PageUp,
            Key.PageDown => DesktopKey.PageDown,
            Key.F10 => DesktopKey.F10,
            _ => null,
        };
        if (special is { } known)
            return new KeyPress(known, '\0', control, shift, alt);

        // With Ctrl or Alt held, a key may type a control code or a symbol, so shortcuts go by what's on the key.
        var character = control || alt ? Letter(key.Key) : key.KeyChar;
        return character == '\0' ? null : new KeyPress(DesktopKey.Character, character, control, shift, alt);
    }

    private static char Letter(Key key) => key switch
    {
        Key.A => 'a', Key.B => 'b', Key.C => 'c', Key.D => 'd', Key.E => 'e', Key.F => 'f', Key.G => 'g',
        Key.H => 'h', Key.I => 'i', Key.J => 'j', Key.K => 'k', Key.L => 'l', Key.M => 'm', Key.N => 'n',
        Key.O => 'o', Key.P => 'p', Key.Q => 'q', Key.R => 'r', Key.S => 's', Key.T => 't', Key.U => 'u',
        Key.V => 'v', Key.W => 'w', Key.X => 'x', Key.Y => 'y', Key.Z => 'z',
        Key.D0 => '0', Key.D1 => '1', Key.D2 => '2', Key.D3 => '3', Key.D4 => '4',
        Key.D5 => '5', Key.D6 => '6', Key.D7 => '7', Key.D8 => '8', Key.D9 => '9',
        _ => '\0',
    };
}
