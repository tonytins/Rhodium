namespace Rhodium.Interface.Documents;

/// <summary>One of the menus every app's fit into, so the same things are always in the same place.</summary>
public enum MenuRole
{
    File,
    Edit,
    View,
    Help,
}

/// <summary>Keys held together that choose a menu item from anywhere. Ctrl or Alt is always one of them.</summary>
/// <param name="Key">A letter in lower case, or a digit.</param>
public readonly record struct Shortcut(char Key, bool Control, bool Shift, bool Alt)
{
    /// <summary>The shortcut as people read it, such as <c>Ctrl+Shift+S</c>.</summary>
    public override string ToString() =>
        $"{(Control ? "Ctrl+" : "")}{(Alt ? "Alt+" : "")}{(Shift ? "Shift+" : "")}{char.ToUpperInvariant(Key)}";
}

/// <summary>A line in a menu: an item, a submenu, or a separator.</summary>
public abstract record MenuEntry(int Line);

/// <summary><c>&lt;MenuSeparator&gt;</c>, a line between groups of items.</summary>
public sealed record MenuSeparator(int Line) : MenuEntry(Line);

/// <summary><c>&lt;MenuItem&gt;</c>, something to choose. It always has a name, since choosing it reports one.</summary>
public sealed record MenuItem(string Name, string Title, Shortcut? Shortcut, int Line) : MenuEntry(Line);

/// <summary><c>&lt;Menu&gt;</c>, in the menu bar or inside another.</summary>
/// <param name="Name">What code calls it to turn it off, or <see langword="null"/>.</param>
/// <param name="Title">Its title, which is empty when <paramref name="Role"/> gives it one.</param>
/// <param name="Role">Which standard menu it adds to, or <see langword="null"/> for a menu of the app's own.</param>
public sealed record InterfaceMenu(string? Name, string Title, MenuRole? Role, IReadOnlyList<MenuEntry> Entries, int Line)
    : MenuEntry(Line);
