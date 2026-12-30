using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;

namespace Rhodium.Desktop.Menus;

/// <summary>
/// A window's own menus, and where their titles go in the row they have there. The titles that don't fit go in one more menu at the end,
/// so a narrow window has all of them.
/// </summary>
internal sealed class WindowMenus(IReadOnlyList<BarMenu> all, ITypeface typeface)
{
    /// <summary>What the menu with the rest of them is called.</summary>
    public const string MoreTitle = "»";

    private const int SideRoom = 4;
    private int fittedTo = -1;

    /// <summary>Every one of them, for finding a shortcut whether or not there's a row to show them in.</summary>
    public IReadOnlyList<BarMenu> All { get; } = all;

    /// <summary>The ones in the row.</summary>
    public IReadOnlyList<BarMenu> Shown { get; private set; } = [];

    /// <summary>Where each of those has its title, from the row's top left corner.</summary>
    public IReadOnlyList<Rect> Titles { get; private set; } = [];

    /// <summary>Works out which fit in a row.</summary>
    public void Fit(int width)
    {
        if (width == fittedTo)
            return;
        fittedTo = width;

        List<Rect> titles = [];
        var x = SideRoom;
        foreach (var menu in All)
        {
            titles.Add(new Rect(x, 0, MenuBar.TitleWidth(menu, typeface), DesktopLook.MenuBarHeight));
            x = titles[^1].Right;
        }

        if (x <= width - SideRoom)
        {
            (Shown, Titles) = (All, titles);
            return;
        }

        BarMenu more = new(MoreTitle, BarTitle.Plain, []);
        var moreWidth = MenuBar.TitleWidth(more, typeface);
        var fit = titles.FindLastIndex(title => title.Right + moreWidth <= width - SideRoom) + 1;
        more = more with { Lines = [.. All.Skip(fit).Select(menu => new MenuLine(menu.Title) { Submenu = menu.Lines })] };
        Shown = [.. All.Take(fit), more];
        Titles = [.. titles.Take(fit), new Rect(fit == 0 ? SideRoom : titles[fit - 1].Right, 0, moreWidth, DesktopLook.MenuBarHeight)];
    }
}
