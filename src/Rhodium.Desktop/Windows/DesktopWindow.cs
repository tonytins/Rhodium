using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Views;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Windows;

/// <summary>A button of a window's own, at the left of its title bar.</summary>
internal enum WindowButton
{
    Close,
    Minimize,
}

/// <summary>A window: an interface with a frame, a title, and buttons that close and minimize it.</summary>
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

    /// <summary>How big it is around a view, title bar and sidebar included.</summary>
    public (int Width, int Height) FrameSize => (View.Width + SidebarWidth, View.Height + BarHeight);

    public Rect TitleBar => Area with { Height = BarHeight };

    /// <summary>What's down its left, from the top of the window, or empty.</summary>
    public Rect Sidebar => Area with { Width = SidebarWidth };

    /// <summary>Where its interface goes. What the interface puts in the title bar and the sidebar is outside this.</summary>
    public Rect Content => IsScreen ? room : new(Area.X + SidebarWidth, Area.Y + BarHeight, View.Width, View.Height);

    /// <summary>The button that closes it, at the left of its title bar.</summary>
    public Rect CloseButton => ButtonAfter(0);

    /// <summary>The button that minimizes it, beside the one that closes it. It's empty when it can't be.</summary>
    public Rect MinimizeButton => CanMinimize ? ButtonAfter(1) : default;

    /// <summary>What a click has to land on to close it, which is easier to hit than the button is.</summary>
    public Rect CloseTarget => new(Area.X, Area.Y, CloseButton.Right + (ButtonGap / 2) - Area.X, BarHeight);

    /// <inheritdoc cref="CloseTarget"/>
    public Rect MinimizeTarget =>
        CanMinimize ? new(CloseTarget.Right, Area.Y, DesktopLook.WindowButtonsWidth - CloseTarget.Width, BarHeight) : default;

    /// <summary>What resizes it, in its bottom right corner. It's empty when the window keeps its size.</summary>
    public Rect Grip => View.Document.Window.IsResizable
        ? new(Area.Right - DesktopLook.GripSize, Area.Bottom - DesktopLook.GripSize, DesktopLook.GripSize, DesktopLook.GripSize)
        : default;

    private const int ButtonGap = 6;

    // What a shell screen has for its controls, which is less than all of the screen.
    private Rect room;

    private int BarHeight => InterfaceLayout.TitleBarHeight(View.Document);

    private int SidebarWidth => View.Document.Sidebar?.Width ?? 0;

    /// <summary>Which of its own buttons a point is on.</summary>
    internal WindowButton? ButtonAt(int x, int y) =>
        CloseTarget.Contains(x, y) ? WindowButton.Close
        : MinimizeTarget.Contains(x, y) ? WindowButton.Minimize
        : null;

    private Rect ButtonAfter(int others) => new(
        Area.X + 9 + (others * (DesktopLook.WindowButtonSize + ButtonGap)),
        Area.Y + ((BarHeight - DesktopLook.WindowButtonSize) / 2),
        DesktopLook.WindowButtonSize,
        DesktopLook.WindowButtonSize);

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

    /// <summary>Gives a shell screen all of the screen, with its controls in the room there is.</summary>
    /// <returns>Whether that's any different.</returns>
    internal bool Fill(Rect screen, Rect inside)
    {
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
