using Avalonia.Controls;
using Avalonia.Input;

namespace Rhodium.Roundhouse.Menus;

/// <summary>Has a letter go to the next thing in an open menu that starts with it, as Rhodium's menus do. Avalonia's don't.</summary>
internal static class MenuLetters
{
    public static void Listen() => InputElement.KeyDownEvent.AddClassHandler<MenuItem>(Go);

    private static void Go(MenuItem at, KeyEventArgs e)
    {
        if (e.KeyModifiers is not (KeyModifiers.None or KeyModifiers.Shift) || e.KeySymbol is not [var letter] || !char.IsLetterOrDigit(letter))
            return;

        // Just opened, a menu has nothing chosen in it, and its title still has the keyboard.
        ItemsControl? menu = at.IsSubMenuOpen ? at : ItemsControl.ItemsControlFromItemContainer(at);
        if (menu is null or Menu)
            return;

        var items = menu.Items.OfType<MenuItem>().Where(item => item.IsEffectivelyEnabled).ToList();
        var start = items.IndexOf(at);
        var next = Enumerable.Range(1, items.Count).Select(step => items[(start + step) % items.Count])
            .FirstOrDefault(item => NameOf(item).StartsWith($"{letter}", StringComparison.CurrentCultureIgnoreCase));
        if (next is null)
            return;
        next.Focus(NavigationMethod.Directional);
        e.Handled = true;
    }

    private static string NameOf(MenuItem item) => item.Header switch
    {
        string words => words,
        TextBlock { Text: { } words } => words,
        _ => "",
    };
}
