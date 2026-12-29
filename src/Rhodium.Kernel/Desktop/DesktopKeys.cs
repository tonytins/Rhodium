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
        _ => '\0',
    };
}
