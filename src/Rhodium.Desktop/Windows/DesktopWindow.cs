using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Menus;
using Rhodium.Desktop.Shells;
using Rhodium.Desktop.Views;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Windows;

/// <summary>A button of a window's own, in its title bar.</summary>
internal enum WindowButton
{
    Close,
    Minimize,
}

/// <summary>A window: an interface with a frame, a title, and buttons that close and minimize it.</summary>
/// <remarks>
/// What the frame has depends on the shell, and the interface in it doesn't. In <see cref="ShellKind.Dock"/> the title and the buttons share
/// a row with the toolbar. In <see cref="ShellKind.Taskbar"/> they have a row of their own, with the window's menus under it.
/// </remarks>
public sealed class DesktopWindow
{
    public DesktopWindow(string title, InterfaceView view)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(view);
        Title = title;
        View = view;
    }

    public string Title { get; private set; }

    public InterfaceView View { get; }

    /// <summary>What the window manager knows it by, for code outside the desktop to name it with. No two are ever the same.</summary>
    public int Id { get; internal set; }

    /// <summary>Whether it's a panel, which stays at the bottom of the screen with no frame, and is never in front.</summary>
    public bool IsPanel => Kind == DocumentKind.Panel;

    /// <summary>Whether it's a shell screen, which has the whole screen and no frame. It takes its turn in front as a window does.</summary>
    public bool IsScreen => Kind == DocumentKind.Shell;

    /// <summary>Whether it's the desktop: a shell screen behind every window, which stays there.</summary>
    public bool IsDesktop { get; internal set; }

    /// <summary>What it opens as. Only a window has a frame, and only a window or a shell screen has a place among the others.</summary>
    public DocumentKind Kind => View.Document.Window.Kind;

    /// <summary>Whether it can be minimized. An alert is there to be answered, and the desktop stays where it is.</summary>
    public bool CanMinimize => !IsAlert && !IsDesktop && Kind is DocumentKind.Window or DocumentKind.Shell;

    /// <summary>The app it belongs to, or <see langword="null"/> when it's the system's.</summary>
    public DesktopApp? App { get; init; }

    /// <summary>Whether it's an alert, which its app's other windows wait behind until it's answered.</summary>
    public bool IsAlert { get; init; }

    /// <summary>Whether it only says something and is closed, such as what an app is. It has no menus to show in a window.</summary>
    internal bool IsDialog { get; init; }

    /// <summary>The shell its frame is for.</summary>
    internal ShellKind Shell { get; private set; }

    /// <summary>Whether it has a row of its own menus. An alert is answered, a desktop is behind it all, and the system's windows need none.</summary>
    internal bool HasMenuRow =>
        IsFramedApart && App is not null && !IsAlert && !IsDialog && !IsDesktop && Kind is (DocumentKind.Window or DocumentKind.Shell);

    /// <summary>What's in that row, once it has been worked out.</summary>
    internal WindowMenus? Menus { get; set; }

    /// <summary>Told what's done with its controls, and each menu item that's chosen.</summary>
    public Action<ViewEvent>? Reported { get; init; }

    /// <summary>
    /// Asked before someone closes it, and answers whether it may close. Quitting its app doesn't ask, so there's always a way out.
    /// </summary>
    public Func<bool>? Closing { get; init; }

    /// <summary>Told once it has closed, however that happened.</summary>
    public Action? Closed { get; init; }

    /// <summary>Whether it has been given a place on the screen.</summary>
    public bool IsPlaced { get; private set; }

    /// <summary>Where it is, title bar included, without the line around it or its shadow.</summary>
    public Rect Area { get; private set; }

    /// <summary>How big it is around a view, title bar, menus, and sidebar included.</summary>
    public (int Width, int Height) FrameSize => (View.Width + SidebarWidth, RowsHeight + View.BarHeight + View.Height);

    /// <summary>What it's moved by. A toolbar is part of it, unless the title has a row of its own.</summary>
    public Rect TitleBar => Area with { Height = IsFramedApart ? TitleRowHeight : View.BarHeight };

    /// <summary>The row its own menus are in, or empty.</summary>
    internal Rect MenuRow => !HasMenuRow ? default
        : IsScreen ? new(room.X, room.Y - DesktopLook.MenuBarHeight, room.Width, DesktopLook.MenuBarHeight)
        : new(Area.X, Area.Y + TitleRowHeight, Area.Width, DesktopLook.MenuBarHeight);

    /// <summary>What's down its left, or empty. It goes to the top of the window, or to the rows there.</summary>
    public Rect Sidebar => new(Area.X, Area.Y + RowsHeight, SidebarWidth, Area.Height - RowsHeight);

    /// <summary>Its toolbar, when that has a row of its own, or empty.</summary>
    internal Rect ToolbarRow => IsFramedApart && !IsScreen && View.BarHeight > 0
        ? new(Area.X + SidebarWidth, Area.Y + RowsHeight, View.Width, View.BarHeight)
        : default;

    /// <summary>Where its interface goes. What the interface puts in the title bar and the sidebar is outside this.</summary>
    public Rect Content => IsScreen ? room : new(Area.X + SidebarWidth, Area.Y + RowsHeight + View.BarHeight, View.Width, View.Height);

    /// <summary>The room for its title, clear of its buttons and of what's in its toolbar.</summary>
    internal Rect TitleRoom => IsFramedApart
        ? TitleBar with { X = Area.X + TitleSide, Width = Math.Max(0, Area.Width - TitleSide - DesktopLook.WindowButtonsWidth) }
        : View.TitleRoom.Offset(Content.X, Content.Y);

    /// <summary>The button that closes it, at the end of its title bar.</summary>
    public Rect CloseButton => ButtonAfter(0);

    /// <summary>The button that minimizes it, beside the one that closes it. It's empty when it can't be.</summary>
    public Rect MinimizeButton => CanMinimize ? ButtonAfter(1) : default;

    /// <summary>What a click has to land on to close it, which is easier to hit than the button is.</summary>
    public Rect CloseTarget => Target(0, CloseWidth);

    /// <inheritdoc cref="CloseTarget"/>
    public Rect MinimizeTarget =>
        CanMinimize ? Target(CloseWidth, DesktopLook.WindowButtonsWidth - CloseWidth) : default;

    /// <summary>What resizes it, in its bottom right corner. It's empty when the window keeps its size.</summary>
    public Rect Grip => View.Document.Window.IsResizable
        ? new(Area.Right - DesktopLook.GripSize, Area.Bottom - DesktopLook.GripSize, DesktopLook.GripSize, DesktopLook.GripSize)
        : default;

    private const int ButtonGap = 6;

    // The room between the end of the title bar and the first of the buttons, and between a title and the other end.
    private const int ButtonSide = 9;
    private const int TitleSide = 8;
    private const int CloseWidth = ButtonSide + DesktopLook.WindowButtonSize + (ButtonGap / 2);

    // What a shell screen has for its controls, which is less than all of the screen.
    private Rect room;

    // Where it was in the shell before this one, and where that put it, so going back can put it back.
    private (Rect Before, int Height, Rect After)? moved;

    private bool IsFramedApart => Shell == ShellKind.Taskbar;

    private int TitleRowHeight => IsFramedApart && Kind == DocumentKind.Window ? DesktopLook.TitleBarHeight : 0;

    // What's above its interface, which has no say in it.
    private int RowsHeight => TitleRowHeight + (HasMenuRow && !IsScreen ? DesktopLook.MenuBarHeight : 0);

    private int SidebarWidth => View.Document.Sidebar?.Width ?? 0;

    /// <summary>Which of its own buttons a point is on.</summary>
    internal WindowButton? ButtonAt(int x, int y) =>
        CloseTarget.Contains(x, y) ? WindowButton.Close
        : MinimizeTarget.Contains(x, y) ? WindowButton.Minimize
        : null;

    private Rect ButtonAfter(int others)
    {
        const int Size = DesktopLook.WindowButtonSize;
        var before = ButtonSide + (others * (Size + ButtonGap));
        return new(FromTheEnd(before, Size), Area.Y + ((TitleBar.Height - Size) / 2), Size, Size);
    }

    private Rect Target(int before, int width) => new(FromTheEnd(before, width), Area.Y, width, TitleBar.Height);

    // They're at the left, or at the right in the same order from the corner in.
    private int FromTheEnd(int before, int width) => IsFramedApart ? Area.Right - before - width : Area.X + before;

    /// <summary>Passes on what has happened in its view since the last time.</summary>
    internal void Report()
    {
        foreach (var happened in View.TakeEvents())
            Reported?.Invoke(happened);
    }

    /// <summary>Changes its title. <see cref="WindowManager.Rename"/> does it for a window that's open.</summary>
    internal void SetTitle(string title)
    {
        ArgumentNullException.ThrowIfNull(title);
        View.NeedsDrawing |= title != Title;
        Title = title;
    }

    /// <summary>Says that a menu item was chosen.</summary>
    public void ReportMenu(string name) => Reported?.Invoke(new ViewEvent(name, ViewEventKind.Pressed));

    internal void Place(int x, int y)
    {
        var (width, height) = FrameSize;
        Area = new Rect(x, y, width, height);
        IsPlaced = true;
    }

    /// <summary>Makes one that can be resized no taller than the room there is, so its end can be reached.</summary>
    internal void Shorten(Rect inside)
    {
        var over = FrameSize.Height - inside.Height;
        if (over > 0 && View.Document.Window is { IsResizable: true, MinHeight: var least })
            View.Resize(View.Width, Math.Max(least, View.Height - over));
    }

    /// <summary>
    /// Gives it another shell's frame, around the same content. It stays where it is, unless its end would be out of sight. Going back
    /// puts it where it was, if nobody has moved it.
    /// </summary>
    /// <param name="inside">The room that shell leaves.</param>
    internal void MoveTo(ShellKind shell, Rect inside)
    {
        if (shell == Shell)
            return;
        Shell = shell;
        View.IsTitleAbove = IsFramedApart;
        View.NeedsDrawing = true;
        if (!IsPlaced || IsScreen || Kind != DocumentKind.Window)
            return;

        var from = Area;
        if (moved is var (before, height, after) && after == from)
        {
            View.Resize(View.Width, height);
            Place(before.X, before.Y);
            moved = null;
            return;
        }

        var had = View.Height;
        Shorten(inside);
        Place(from.X, Math.Max(inside.Y, Math.Min(from.Y, inside.Bottom - FrameSize.Height)));
        moved = (from, had, Area);
    }

    /// <summary>Gives a shell screen all of the screen, with its controls in the room there is.</summary>
    /// <returns>Whether that's any different.</returns>
    internal bool Fill(Rect screen, Rect inside)
    {
        if (HasMenuRow)
            inside = inside with { Y = inside.Y + DesktopLook.MenuBarHeight, Height = Math.Max(0, inside.Height - DesktopLook.MenuBarHeight) };
        if (IsPlaced && (Area, room) == (screen, inside))
            return false;
        (Area, room, IsPlaced) = (screen, inside, true);
        View.Resize(inside.Width, inside.Height);
        return true;
    }

    /// <summary>Makes its content a size, as near as the document allows.</summary>
    internal void Resize(int width, int height)
    {
        var limits = View.Document.Window;
        View.Resize(Math.Max(limits.MinWidth, width), Math.Max(limits.MinHeight, height));
        Place(Area.X, Area.Y);
    }
}
