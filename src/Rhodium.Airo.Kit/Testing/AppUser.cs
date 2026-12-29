using Rhodium.Airo.Simulation;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Windows;
using Rhodium.Interface.Documents;

namespace Rhodium.Airo.Testing;

/// <summary>Something a test asked for that a person couldn't have done or read, and why.</summary>
internal sealed class AppUseException(string message) : Exception(message);

/// <summary>
/// Uses an app as a person would, for a test: everything is done to the window in front, and nothing can be pressed that
/// a person couldn't press.
/// </summary>
/// <remarks>
/// Things are named as they are in the window's document. The system writes an alert's document itself, so an alert's
/// buttons go by what they say.
/// </remarks>
internal sealed class AppUser(SimulatedSystem system)
{
    private static readonly Dictionary<string, KeyPress> NamedKeys = new(StringComparer.Ordinal)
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
        ["F10"] = new(DesktopKey.F10),
        ["Space"] = new(DesktopKey.Character, ' '),
    };

    private DesktopWindow Front => system.Front ?? throw new AppUseException("no window is open");

    public string Title => Front.Title;

    /// <summary>Clicks a button, or chooses a menu item.</summary>
    public void Press(string name)
    {
        var window = Front;
        if (window.View.Document.FindMenuEntry(name) is { } entry)
        {
            if (entry is not MenuItem)
                throw new AppUseException($"\"{name}\" is a menu, not something in one");
            if (IsMenuItemDisabled(window.View, name))
                throw new AppUseException($"\"{name}\" is disabled");
            system.ChooseMenuItem(name);
            return;
        }

        var button = Button(window, name);
        if (window.View.IsDisabled(button))
            throw new AppUseException($"\"{name}\" is disabled");

        var area = window.View.AreaOf(button);
        var (x, y) = (area.X + (area.Width / 2), area.Y + (area.Height / 2));

        // The last thing in the document is on top.
        var top = window.View.Document.Elements.OfType<ButtonElement>().Last(other => other == button || window.View.AreaOf(other).Contains(x, y));
        if (top != button)
            throw new AppUseException($"\"{name}\" is behind \"{top.Name}\"");

        (x, y) = (x + window.Content.X, y + window.Content.Y);
        if (!window.Content.Contains(x, y) || window.Grip.Contains(x, y) || !system.Click(x, y))
            throw new AppUseException($"\"{name}\" is where it can't be clicked");
    }

    /// <summary>Presses a key, such as <c>7</c>, <c>Enter</c>, or <c>Ctrl+W</c>.</summary>
    public void PressKey(string keys)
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

        if (!NamedKeys.TryGetValue(key, out var press))
        {
            if (key is not [var character])
                throw new AppUseException($"\"{keys}\" isn't a key, such as 7, Enter, or Ctrl+W");

            // The desktop hears which key it is when Ctrl or Alt is held, and what it types otherwise.
            press = new(DesktopKey.Character, control || alt ? char.ToLowerInvariant(character) : shift ? char.ToUpperInvariant(character) : character);
        }

        system.Press(press with { Control = control, Shift = shift, Alt = alt });
    }

    /// <summary>Whether the front window has something with a name.</summary>
    public bool Has(string name) =>
        system.Front is { } window && (window.View.Document.FindMenuEntry(name) is not null || Find(window, name) is not null);

    public string Text(string name)
    {
        var window = Front;
        return Existing(window, name) is LabelledElement labelled
            ? window.View.TextOf(labelled)
            : throw new AppUseException($"\"{name}\" has no text");
    }

    public bool IsChecked(string name)
    {
        var window = Front;
        return window.View.Document.FindMenuEntry(name) is not null
            ? window.View.IsMenuChecked(name)
            : window.View.IsChecked(Button(window, name));
    }

    public bool IsDisabled(string name)
    {
        var window = Front;
        return window.View.Document.FindMenuEntry(name) is not null
            ? IsMenuItemDisabled(window.View, name)
            : window.View.IsDisabled(Button(window, name));
    }

    private static bool TakeFrom(ref string keys, string held)
    {
        if (!keys.StartsWith(held, StringComparison.Ordinal) || keys.Length == held.Length)
            return false;
        keys = keys[held.Length..];
        return true;
    }

    private static InterfaceElement? Find(DesktopWindow window, string name)
    {
        var named = window.View.Document.Find(name);
        if (!window.IsAlert || named is TextElement)
            return named;
        return window.View.Document.Elements.OfType<ButtonElement>().FirstOrDefault(button => window.View.TextOf(button) == name);
    }

    private static InterfaceElement Existing(DesktopWindow window, string name) =>
        Find(window, name) ?? throw new AppUseException(window.IsAlert
            ? $"there's nothing called \"{name}\" in the alert that's open, \"{window.View.TextOf((LabelledElement)window.View.Document.Find("heading")!)}\""
            : $"there's nothing called \"{name}\" in {window.Title}");

    private static ButtonElement Button(DesktopWindow window, string name) =>
        Existing(window, name) as ButtonElement ?? throw new AppUseException($"\"{name}\" isn't a button or a menu item");

    // An item can't be reached while any menu it's in is turned off.
    private static bool IsMenuItemDisabled(InterfaceView view, string name)
    {
        return view.Document.Menus.Any(menu => IsOff(menu, false));

        bool IsOff(MenuEntry entry, bool isOutsideOff)
        {
            var own = entry switch
            {
                MenuItem item => item.Name,
                InterfaceMenu menu => menu.Name,
                _ => null,
            };
            var isOff = isOutsideOff || (own is not null && view.IsMenuDisabled(own));
            return own == name ? isOff : entry is InterfaceMenu inner && inner.Entries.Any(child => IsOff(child, isOff));
        }
    }
}
