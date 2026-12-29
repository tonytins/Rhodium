using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Views;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Menus;

/// <summary>
/// The menu bar: which menus are open, and which line is lit. It's told what the mouse and keyboard did, and answers with the
/// line that was chosen, if one was.
/// </summary>
/// <remarks>
/// A menu opens on a press, and a line is chosen by letting go on it, so both clicking twice and dragging work. A click
/// anywhere else only closes the menu.
/// </remarks>
internal sealed class MenuBar(ITypeface typeface, Rect screen)
{
    /// <summary>
    /// How long the mouse rests on a line before a submenu beside it opens or closes, so that it can cut across another line
    /// on its way there.
    /// </summary>
    public static readonly TimeSpan Rest = TimeSpan.FromSeconds(0.2);

    private const int SideRoom = 6;
    private const int TitleRoom = 9;
    private const int MostTitleWidth = 180;

    private readonly List<OpenMenu> open = [];
    private Rect[] titles = [];
    private bool wasOpenOnPress;
    private int restingOn = -1;
    private OpenMenu? restingIn;
    private TimeSpan restEnds;

    public IReadOnlyList<BarMenu> Menus { get; private set; } = [];

    /// <summary>The open menu and its submenus, from the bar out.</summary>
    public IReadOnlyList<OpenMenu> Open => open;

    /// <summary>Which menu is open, or -1.</summary>
    public int OpenIndex { get; private set; } = -1;

    public bool IsOpen => OpenIndex >= 0;

    /// <summary>Whether something changed how it looks since this was last cleared.</summary>
    public bool NeedsDrawing { get; set; } = true;

    /// <summary>Where each title is.</summary>
    public IReadOnlyList<Rect> Titles => titles;

    /// <summary>Puts other menus in the bar, closing any that's open.</summary>
    public void Show(IReadOnlyList<BarMenu> menus)
    {
        Close();
        Menus = menus;
        titles = new Rect[menus.Count];
        var x = SideRoom;
        for (var index = 0; index < titles.Length; index++)
        {
            var width = menus[index].Kind == BarTitle.System
                ? DesktopLook.SystemMarkSize
                : Math.Min(MostTitleWidth, typeface.Measure(menus[index].Title, OpenMenu.TextSize) + 1);
            titles[index] = new Rect(x, 0, width + (TitleRoom * 2), DesktopLook.MenuBarHeight);
            x = titles[index].Right;
        }

        NeedsDrawing = true;
    }

    /// <summary>Where a title's words go.</summary>
    public static Rect Inside(Rect title) => title.Inset(TitleRoom, 0);

    /// <summary>The line with a shortcut, whether or not it's turned off.</summary>
    public MenuLine? Find(KeyPress key)
    {
        if (key.Key != DesktopKey.Character || !(key.Control || key.Alt))
            return null;

        Shortcut shortcut = new(char.ToLowerInvariant(key.Character), key.Control, key.Shift, key.Alt);
        foreach (var menu in Menus)
        {
            if (FindIn(menu.Lines, shortcut, isOff: false) is { } found)
                return found;
        }

        return null;
    }

    // What's in a submenu that's turned off is turned off too.
    private static MenuLine? FindIn(IReadOnlyList<MenuLine> lines, Shortcut shortcut, bool isOff)
    {
        foreach (var line in lines)
        {
            if (line.Shortcut == shortcut)
                return isOff ? line with { Disabled = () => true } : line;
            if (line.Submenu is { } submenu && FindIn(submenu, shortcut, isOff || line.IsDisabled) is { } found)
                return found;
        }

        return null;
    }

    public void Close()
    {
        NeedsDrawing |= IsOpen;
        OpenIndex = -1;
        open.Clear();
        StopResting();
    }

    /// <summary>Opens a menu from the keyboard, with its first line lit.</summary>
    public void OpenFirst() => OpenAt(0, isLit: true);

    /// <summary>The mouse button went down at a point on the bar, or anywhere while a menu is open.</summary>
    public void PointerDown(int x, int y)
    {
        wasOpenOnPress = IsOpen;
        var title = TitleAt(x, y);
        if (title >= 0 && title != OpenIndex)
        {
            wasOpenOnPress = false;
            OpenAt(title, isLit: false);
        }
        else if (title < 0 && LevelAt(x, y) < 0)
        {
            Close();
        }
    }

    /// <summary>The mouse moved while a menu is open, whether or not its button is down.</summary>
    public void PointerMoved(int x, int y, TimeSpan now)
    {
        if (!IsOpen)
            return;

        var title = TitleAt(x, y);
        if (title >= 0)
        {
            if (title != OpenIndex)
                OpenAt(title, isLit: false);
            return;
        }

        var level = LevelAt(x, y);
        if (level < 0)
        {
            // Off the menus, a line stays lit only when it holds a submenu open.
            StopResting();
            NeedsDrawing |= open[^1].Light(-1);
            return;
        }

        var menu = open[level];
        var line = menu.At(x, y);
        var isInnermost = level == open.Count - 1;
        if (!isInnermost && line == menu.Lit)
        {
            StopResting();
            NeedsDrawing |= open[^1].Light(-1);
            return;
        }

        if (isInnermost)
            NeedsDrawing |= menu.Light(line);
        if (isInnermost && menu.LitLine?.Submenu is null)
            StopResting();
        else if (restingIn != menu || restingOn != line)
            (restingIn, restingOn, restEnds) = (menu, line, now + Rest);
    }

    /// <summary>The mouse button came up.</summary>
    /// <returns>The line that was chosen.</returns>
    public MenuLine? PointerUp(int x, int y)
    {
        if (!IsOpen)
            return null;

        if (TitleAt(x, y) >= 0)
        {
            if (wasOpenOnPress)
                Close();
            return null;
        }

        var level = LevelAt(x, y);
        if (level < 0)
        {
            Close();
            return null;
        }

        CloseAfter(level);
        NeedsDrawing |= open[level].Light(open[level].At(x, y));
        return Choose(isLit: false);
    }

    /// <summary>Opens or closes a submenu once the mouse has rested on a line for long enough.</summary>
    public void Tick(TimeSpan now)
    {
        if (restingIn is not { } menu || now < restEnds)
            return;

        var line = restingOn;
        StopResting();
        CloseAfter(open.IndexOf(menu));
        menu.Light(line);
        NeedsDrawing = true;
        if (menu.LitLine?.Submenu is not null)
            OpenSubmenu(isLit: false);
    }

    /// <summary>Gives the open menu a key.</summary>
    /// <returns>The line that was chosen.</returns>
    public MenuLine? Press(KeyPress key)
    {
        if (!IsOpen)
            return null;

        StopResting();
        NeedsDrawing = true;
        var menu = open[^1];
        switch (key.Key)
        {
            case DesktopKey.Up:
                menu.Move(-1);
                break;
            case DesktopKey.Down:
                menu.Move(1);
                break;
            case DesktopKey.Right when menu.LitLine?.Submenu is not null:
                OpenSubmenu(isLit: true);
                break;
            case DesktopKey.Right:
                OpenAt((OpenIndex + 1) % Menus.Count, isLit: true);
                break;
            case DesktopKey.Left or DesktopKey.Escape when open.Count > 1:
                CloseAfter(open.Count - 2);
                break;
            case DesktopKey.Left:
                OpenAt((OpenIndex + Menus.Count - 1) % Menus.Count, isLit: true);
                break;
            case DesktopKey.Escape or DesktopKey.F10:
                Close();
                break;
            case DesktopKey.Enter:
            case DesktopKey.Character when key.Character == ' ':
                return Choose(isLit: true);
            case DesktopKey.Character when !key.Control && !key.Alt:
                var letter = char.ToUpperInvariant(key.Character);
                menu.Move(1, line => line.Title.Length > 0 && char.ToUpperInvariant(line.Title[0]) == letter);
                break;
        }

        return null;
    }

    private MenuLine? Choose(bool isLit)
    {
        if (open[^1].LitLine is not { } line)
            return null;
        if (line.Submenu is not null)
        {
            OpenSubmenu(isLit);
            return null;
        }

        Close();
        return line;
    }

    private void OpenAt(int index, bool isLit)
    {
        Close();
        if (index >= Menus.Count)
            return;

        OpenIndex = index;
        open.Add(OpenMenu.Under(titles[index], Menus[index].Lines, typeface, screen));
        if (isLit)
            open[0].Move(1);
        NeedsDrawing = true;
    }

    private void OpenSubmenu(bool isLit)
    {
        var menu = open[^1];
        var submenu = OpenMenu.Beside(menu.RowAt(menu.Lit), menu.LitLine!.Submenu!, typeface, screen);
        if (isLit)
            submenu.Move(1);
        open.Add(submenu);
        NeedsDrawing = true;
    }

    private void CloseAfter(int level)
    {
        StopResting();
        if (open.Count <= level + 1)
            return;
        open.RemoveRange(level + 1, open.Count - level - 1);
        NeedsDrawing = true;
    }

    private void StopResting() => (restingIn, restingOn) = (null, -1);

    private int TitleAt(int x, int y) => Array.FindIndex(titles, title => title.Contains(x, y));

    // A submenu lies over what it came from, so the last is found first.
    private int LevelAt(int x, int y) => open.FindLastIndex(menu => menu.Area.Contains(x, y));
}
