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

    // The right end is closer together, and what's in it isn't a word.
    private const int ItemRoom = 7;
    private const int BellRoom = 11;
    private const int ClockRoom = 5;

    /// <summary>How far across a status item's picture is, and the room between it and its title.</summary>
    public const int PictureSize = 16;
    public const int PictureGap = 5;

    private readonly List<OpenMenu> open = [];
    private Rect[] titles = [];
    private int pressing = -1;
    private bool wasOpenOnPress;
    private int restingOn = -1;
    private OpenMenu? restingIn;
    private TimeSpan restEnds;

    public IReadOnlyList<BarMenu> Menus { get; private set; } = [];

    /// <summary>What's at the right, from left to right: status items, then the bell. Places are counted on from the menus.</summary>
    public IReadOnlyList<BarMenu> Items { get; private set; } = [];

    /// <summary>The time, in words, or empty when nobody knows it.</summary>
    public string Clock { get; private set; } = "";

    /// <summary>Where the time goes. It isn't something to click.</summary>
    public Rect ClockArea { get; private set; }

    /// <summary>The open menu and its submenus, from the bar out.</summary>
    public IReadOnlyList<OpenMenu> Open => open;

    /// <summary>Which menu is open, or which button the keyboard is on, or -1.</summary>
    public int OpenIndex { get; private set; } = -1;

    public bool IsOpen => OpenIndex >= 0;

    /// <summary>Whether something changed how it looks since this was last cleared.</summary>
    public bool NeedsDrawing { get; set; } = true;

    /// <summary>The button that the mouse went down on and is still on, or -1.</summary>
    public int Pushed { get; private set; } = -1;

    /// <summary>Where each title is, the ones at the right included. One there was no room for is empty.</summary>
    public IReadOnlyList<Rect> Titles => titles;

    /// <summary>Puts other menus in the bar, closing any that's open.</summary>
    public void Show(IReadOnlyList<BarMenu> menus)
    {
        Close();
        Menus = menus;
        Arrange();
    }

    /// <summary>Puts other things at the right, closing any that's open.</summary>
    public void ShowItems(IReadOnlyList<BarMenu> items)
    {
        if (OpenIndex >= Menus.Count || pressing >= Menus.Count)
            Close();
        Items = items;
        Arrange();
    }

    /// <summary>Changes the time. A menu that's open stays open.</summary>
    public void ShowClock(string clock)
    {
        if (clock == Clock)
            return;
        Clock = clock;
        Arrange();
    }

    /// <summary>Where something in the bar is, or empty when it isn't there.</summary>
    public Rect PlaceOf(BarMenu item)
    {
        for (var index = 0; index < Items.Count; index++)
        {
            if (Items[index] == item)
                return titles[Menus.Count + index];
        }

        return default;
    }

    private BarMenu At(int index) => index < Menus.Count ? Menus[index] : Items[index - Menus.Count];

    private void Arrange()
    {
        var menus = Menus;
        titles = new Rect[menus.Count + Items.Count];
        var x = SideRoom;
        for (var index = 0; index < menus.Count; index++)
        {
            var width = menus[index].Kind == BarTitle.System
                ? DesktopLook.SystemMarkSize
                : Math.Min(MostTitleWidth, typeface.Measure(menus[index].Title, OpenMenu.TextSize) + 1);
            titles[index] = new Rect(x, 0, width + (TitleRoom * 2), DesktopLook.MenuBarHeight);
            x = titles[index].Right;
        }

        // From the right end in, so what there's no room for is what's nearest the menus.
        var right = screen.Right;
        ClockArea = default;
        for (var index = Items.Count - 1; index >= 0; index--)
        {
            var width = Items[index].Kind switch
            {
                BarTitle.Bell => Bell.Width + ItemRoom + BellRoom,
                BarTitle.Plug => Plug.Width + (ItemRoom * 2),
                _ => WidthOf(Items[index]) + (ItemRoom * 2),
            };
            if (right - width < x)
                break;
            right -= width;
            titles[menus.Count + index] = new Rect(right, 0, width, DesktopLook.MenuBarHeight);
            if (Items[index].Kind != BarTitle.Bell || Clock.Length == 0)
                continue;

            var clock = typeface.Measure(Clock, OpenMenu.TextSize) + 1 + (ClockRoom * 2);
            if (right - clock < x)
                break;
            right -= clock;
            ClockArea = new Rect(right + ClockRoom, 0, clock - (ClockRoom * 2), DesktopLook.MenuBarHeight);
        }

        NeedsDrawing = true;
    }

    private int WidthOf(BarMenu item)
    {
        var words = item.Title.Length == 0 ? 0 : Math.Min(MostTitleWidth, typeface.Measure(item.Title, OpenMenu.TextSize) + 1);
        return item.Picture is null ? words : PictureSize + (words == 0 ? 0 : words + PictureGap);
    }

    /// <summary>Where a title's words go.</summary>
    public static Rect Inside(Rect title) => title.Inset(TitleRoom, 0);

    /// <summary>Where what's in something at the right goes.</summary>
    public static Rect InsideItem(Rect title) => title.Inset(ItemRoom, 0);

    /// <summary>The line with a shortcut, whether or not it's turned off.</summary>
    public MenuLine? Find(KeyPress key)
    {
        foreach (var menu in Menus)
        {
            if (FindIn(menu.Lines, key) is { } found)
                return found;
        }

        return null;
    }

    /// <summary>The line with a shortcut in some of a menu's lines, whether or not it's turned off.</summary>
    public static MenuLine? FindIn(IReadOnlyList<MenuLine> lines, KeyPress key) =>
        key.Key == DesktopKey.Character && (key.Control || key.Alt)
            ? FindIn(lines, new Shortcut(char.ToLowerInvariant(key.Character), key.Control, key.Shift, key.Alt), isOff: false)
            : null;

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
        NeedsDrawing |= IsOpen || pressing >= 0;
        OpenIndex = pressing = Pushed = -1;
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
        if (title >= 0 && At(title).IsButton)
        {
            Close();
            pressing = Pushed = title;
            NeedsDrawing = true;
        }
        else if (title >= 0 && title != OpenIndex)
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
        var title = TitleAt(x, y);
        if (pressing >= 0)
        {
            var pushed = title == pressing ? title : -1;
            NeedsDrawing |= pushed != Pushed;
            Pushed = pushed;
        }

        // With no menu open, there's only a button that the keyboard is on.
        if (open.Count == 0)
            return;

        if (title >= 0)
        {
            if (title != OpenIndex && !At(title).IsButton)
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
        if (pressing >= 0)
        {
            var button = pressing;
            Close();
            return TitleAt(x, y) == button ? Press(button) : null;
        }

        if (open.Count == 0)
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
        if (open.Count == 0)
            return PressOnButton(key);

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
                OpenAt(Next(1), isLit: true);
                break;
            case DesktopKey.Left or DesktopKey.Escape when open.Count > 1:
                CloseAfter(open.Count - 2);
                break;
            case DesktopKey.Left:
                OpenAt(Next(-1), isLit: true);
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

    // The keyboard is on something with nothing to drop down.
    private MenuLine? PressOnButton(KeyPress key)
    {
        switch (key.Key)
        {
            case DesktopKey.Left or DesktopKey.Right:
                OpenAt(Next(key.Key == DesktopKey.Left ? -1 : 1), isLit: true);
                return null;
            case DesktopKey.Enter or DesktopKey.Down:
            case DesktopKey.Character when key.Character == ' ':
                var button = OpenIndex;
                Close();
                return Press(button);
            case DesktopKey.Escape or DesktopKey.F10:
                Close();
                return null;
            default:
                return null;
        }
    }

    private MenuLine Press(int button) => new(At(button).Title) { Chosen = At(button).Pressed };

    // The next one along that there was room for, going around past the end.
    private int Next(int step)
    {
        var next = OpenIndex;
        do
            next = (next + step + titles.Length) % titles.Length;
        while (titles[next].IsEmpty && next != OpenIndex);
        return next;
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
        if (index >= titles.Length)
            return;

        OpenIndex = index;
        NeedsDrawing = true;
        if (At(index).IsButton)
            return;
        open.Add(OpenMenu.Under(titles[index], At(index).Lines, typeface, screen));
        if (isLit)
            open[0].Move(1);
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
