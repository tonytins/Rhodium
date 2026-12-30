using Rhodium.Desktop.Views;

namespace Rhodium.Desktop.Automation;

/// <summary>Reads keys written as words, such as <c>7</c>, <c>Enter</c>, or <c>Ctrl+W</c>.</summary>
internal static class KeyNames
{
    private static readonly Dictionary<string, KeyPress> Named = new(StringComparer.Ordinal)
    {
        ["Backspace"] = new(DesktopKey.Backspace),
        ["Delete"] = new(DesktopKey.Delete),
        ["Enter"] = new(DesktopKey.Enter),
        ["Escape"] = new(DesktopKey.Escape),
        ["Tab"] = new(DesktopKey.Tab),
        ["Left"] = new(DesktopKey.Left),
        ["Right"] = new(DesktopKey.Right),
        ["Up"] = new(DesktopKey.Up),
        ["Down"] = new(DesktopKey.Down),
        ["Home"] = new(DesktopKey.Home),
        ["End"] = new(DesktopKey.End),
        ["PageUp"] = new(DesktopKey.PageUp),
        ["PageDown"] = new(DesktopKey.PageDown),
        ["F10"] = new(DesktopKey.F10),
        ["Space"] = new(DesktopKey.Character, ' '),
    };

    /// <exception cref="WindowUseException">It isn't a key.</exception>
    public static KeyPress Read(string keys)
    {
        var (control, shift, alt) = (false, false, false);
        var key = keys;
        while (true)
        {
            if (TakeFrom(ref key, "Ctrl+"))
                control = true;
            else if (TakeFrom(ref key, "Shift+"))
                shift = true;
            else if (TakeFrom(ref key, "Alt+"))
                alt = true;
            else
                break;
        }

        if (!Named.TryGetValue(key, out var press))
        {
            if (key is not [var character])
                throw new WindowUseException($"\"{keys}\" isn't a key, such as 7, Enter, or Ctrl+W");

            // The desktop hears which key it is when Ctrl or Alt is held, and what it types otherwise.
            press = new(DesktopKey.Character, control || alt ? char.ToLowerInvariant(character) : shift ? char.ToUpperInvariant(character) : character);
        }

        return press with { Control = control, Shift = shift, Alt = alt };
    }

    private static bool TakeFrom(ref string keys, string held)
    {
        if (!keys.StartsWith(held, StringComparison.Ordinal) || keys.Length == held.Length)
            return false;
        keys = keys[held.Length..];
        return true;
    }
}
