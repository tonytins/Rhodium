using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Shells;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Windows;

/// <summary>
/// Decides which windows are open, their order, which are minimized, and where they are. It lasts as long as the system does, so windows are still
/// there after a visit to the prompt.
/// </summary>
public sealed class WindowManager
{
    // How far down and across each new window is from the one before, so its title can be seen.
    private const int Step = 26;
    private const int StepsBeforeRepeating = 6;

    /// <summary>How much of a window's title bar stays on the screen, so there's always something to drag it back by.</summary>
    internal const int LeastShown = 60;

    // How far above the bottom of the screen the panel is, and the room between it and a new window.
    private const int PanelLift = 9;
    private const int PanelRoom = 6;

    private readonly List<DesktopWindow> windows = [];
    private readonly List<DesktopWindow> minimized = [];
    private readonly List<DesktopWindow> all = [];
    private readonly List<DesktopWindow> statusItems = [];
    private int placed;
    private int lastId;

    // Whether the keyboard went to the desktop with windows still open, and how many windows have had their turn since one was last
    // brought forward. The desktop's turn comes after them all.
    private bool isOnDesktop;

    // An alert that opened while someone was on the desktop, which is where they go back to once it's answered.
    private DesktopWindow? askedOnDesktop;
    private int turnsTaken;

    /// <summary>The open windows that show, from the back to the front.</summary>
    public IReadOnlyList<DesktopWindow> Windows => windows;

    /// <summary>The ones that are minimized, in the order they were.</summary>
    public IReadOnlyList<DesktopWindow> Minimized => minimized;

    /// <summary>What's behind every window, over the wallpaper, or <see langword="null"/>. It's in neither list.</summary>
    public DesktopWindow? Desktop { get; private set; }

    /// <summary>The system's own window that comes before everything until it's closed, or <see langword="null"/>. It's in neither list.</summary>
    public DesktopWindow? Above { get; private set; }

    /// <summary>How the desktop is arranged. The windows take it up the next time they're given places.</summary>
    public ShellKind Shell { get; set; }

    /// <summary>What's at the bottom of the screen, over every window, or <see langword="null"/>. It's in neither list.</summary>
    public DesktopWindow? Panel { get; private set; }

    /// <summary>The drawer an app has open, or <see langword="null"/>. It's in neither list.</summary>
    public DesktopWindow? Drawer { get; private set; }

    /// <summary>What apps have put in the menu bar, oldest first. They're in neither list.</summary>
    public IReadOnlyList<DesktopWindow> StatusItems => statusItems;

    /// <summary>Goes up whenever there's another status item, or one fewer, or one says something else.</summary>
    internal int StatusChanges { get; private set; }

    /// <summary>Everything that's open, whether or not it shows, in the order it was opened.</summary>
    internal IReadOnlyList<DesktopWindow> All => all;

    /// <summary>Goes up whenever which windows are minimized, or what one of them is called, changes.</summary>
    internal int MinimizedChanges { get; private set; }

    /// <summary>Goes up whenever a window opens, closes, is minimized, comes forward, or is called something else.</summary>
    internal int Changes { get; private set; }

    /// <summary>
    /// The windows someone could go to, minimized or not, in the order they were opened. An alert is found by going to the window it's
    /// about, so it's only one of them when it isn't about any.
    /// </summary>
    internal IEnumerable<DesktopWindow> Listed =>
        all.Where(window => (windows.Contains(window) || minimized.Contains(window)) && !all.Exists(other => IsAbout(window, other)));

    /// <summary>The one of <see cref="Listed"/> that's in front, or that the alert in front is about.</summary>
    internal DesktopWindow? FrontListed => FrontBelow is not { IsDesktop: false } front ? null
        : windows.FindLast(window => IsAbout(front, window)) ?? front;

    private static bool IsAbout(DesktopWindow alert, DesktopWindow window) =>
        BlocksWith(alert, window) && window is { IsAlert: false, IsDesktop: false, Kind: DocumentKind.Window or DocumentKind.Shell };

    /// <summary>
    /// The one in front, which has the keyboard. It's never one that's waiting on an alert. With no window to be in front, it's the
    /// desktop, which can also be gone to while there are some.
    /// </summary>
    public DesktopWindow? Front => Above ?? FrontBelow;

    /// <summary>The same, but for what's over everything: the one that's in front once that closes.</summary>
    internal DesktopWindow? FrontBelow => isOnDesktop || windows.Count == 0 ? Desktop : windows[^1];

    /// <summary>Whether something changed how the windows look since this was last cleared.</summary>
    public bool NeedsDrawing { get; set; }

    /// <summary>Opens a window in front of the others, or behind its app's alert.</summary>
    public void Open(DesktopWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (IsOpen(window))
            throw new InvalidOperationException($"{window.Title} is already open.");
        if (window.IsPanel && Panel is not null)
            throw new InvalidOperationException($"{Panel.Title} is already the panel.");

        // There's one drawer at a time. The app whose drawer it was hears that it's closing.
        if (window.Kind == DocumentKind.Drawer && Drawer is { } before)
        {
            before.Closing?.Invoke();
            Close(before);
        }

        window.Id = ++lastId;
        all.Add(window);
        switch (window.Kind)
        {
            case DocumentKind.Panel:
                (Panel, NeedsDrawing) = (window, true);
                break;
            case DocumentKind.Drawer:
                Drawer = window;
                break;
            case DocumentKind.StatusItem:
                statusItems.Add(window);
                StatusChanges++;
                break;
            default:
                if (window.IsAlert && Desktop is not null && Front == Desktop)
                    askedOnDesktop = window;
                BringForward(window);
                break;
        }
    }

    /// <summary>Opens a shell screen as the desktop, behind every window.</summary>
    public void OpenDesktop(DesktopWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (!window.IsScreen)
            throw new ArgumentException("Only a shell screen can be the desktop.", nameof(window));
        if (Desktop is not null)
            throw new InvalidOperationException($"{Desktop.Title} already has the desktop.");
        window.IsDesktop = true;
        OpenApart(window);
        Desktop = window;
    }

    /// <summary>Opens a window of the system's over everything. Until it's closed, it has the mouse and the keyboard to itself.</summary>
    public void OpenAbove(DesktopWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (window.App is not null)
            throw new ArgumentException("Only the system can open a window over everything.", nameof(window));
        if (Above is not null)
            throw new InvalidOperationException($"{Above.Title} is already over everything.");
        Front?.View.ReleasePointer();
        OpenApart(window);
        Above = window;
    }

    private void OpenApart(DesktopWindow window)
    {
        if (IsOpen(window))
            throw new InvalidOperationException($"{window.Title} is already open.");
        window.Id = ++lastId;
        all.Add(window);
        NeedsDrawing = true;
    }

    /// <summary>Whether a window is open, minimized or not.</summary>
    public bool IsOpen(DesktopWindow window) => all.Contains(window);

    /// <summary>Whether a window is somewhere on the screen. What opens beside the windows isn't one of them.</summary>
    public bool IsShown(DesktopWindow window) => window == Panel || window == Desktop || window == Above || windows.Contains(window);

    /// <summary>
    /// Brings a window to the front, with any alert it's waiting on in front of it. One that's minimized comes back where it was.
    /// </summary>
    public void Raise(DesktopWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (window == Desktop)
        {
            GoToDesktop();
            return;
        }

        if (minimized.Remove(window))
            MinimizedChanges++;
        else if (window == Front || !windows.Contains(window))
            return;
        BringForward(window);
    }

    /// <summary>Takes a window off the screen without closing it. One that's waiting on an alert stays, so the alert makes sense.</summary>
    /// <returns>Whether it did.</returns>
    public bool Minimize(DesktopWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (!window.CanMinimize || !windows.Contains(window) || IsWaiting(window))
            return false;

        window.View.ReleasePointer();
        windows.Remove(window);
        minimized.Add(window);
        MinimizedChanges++;
        Changes++;
        turnsTaken = 0;
        NeedsDrawing = true;
        return true;
    }

    /// <summary>Changes what a window is called.</summary>
    public void Rename(DesktopWindow window, string title)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (title != window.Title && minimized.Contains(window))
            MinimizedChanges++;
        if (title != window.Title && statusItems.Contains(window))
            StatusChanges++;
        if (title != window.Title)
            Changes++;
        window.SetTitle(title);
    }

    /// <summary>Whether a window can't be used until an alert is answered.</summary>
    public bool IsWaiting(DesktopWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        return windows.Exists(alert => BlocksWith(alert, window) && windows.IndexOf(alert) > windows.IndexOf(window));
    }

    /// <summary>
    /// Sends the front window to the back, so the next one is in front, or brings the back one forward. Doing it over and
    /// over comes to every window, then to the desktop. When none shows, the last one that was minimized comes back.
    /// </summary>
    public void Cycle(bool isBackward)
    {
        if (windows.Count == 0 && minimized.Count > 0)
        {
            Raise(minimized[^1]);
            return;
        }

        var usable = windows.FindAll(window => !IsWaiting(window));
        if (usable.Count == 0)
            return;

        // The desktop has a turn too, before the first window's comes around again.
        var hasDesktop = CanGoToDesktop;
        var turns = turnsTaken;
        if (isOnDesktop)
        {
            BringForward(isBackward ? usable[0] : usable[^1]);
            turnsTaken = isBackward ? usable.Count - 1 : 0;
            return;
        }

        if (isBackward && hasDesktop && turns == 0)
        {
            GoToDesktop();
            return;
        }

        if (usable.Count < 2 && !hasDesktop)
            return;
        if (isBackward)
        {
            BringForward(usable[0]);
            turnsTaken = Math.Max(0, turns - 1);
            return;
        }

        // What waits on an alert goes back with it, and stays behind it.
        var front = usable[^1];
        Front?.View.ReleasePointer();
        var going = windows.FindAll(window => window == front || BlocksWith(front, window));
        windows.RemoveAll(going.Contains);
        windows.InsertRange(0, going);
        NeedsDrawing = true;
        if (hasDesktop && turns + 1 >= usable.Count)
        {
            GoToDesktop();
            return;
        }

        BringForward(usable[^2]);
        turnsTaken = turns + 1;
    }

    // It waits on its app's alerts as a window does, and under a shell screen there's nothing of it to see.
    private bool CanGoToDesktop => Desktop is not null && !windows.Exists(window => window.IsScreen) && !IsWaiting(Desktop);

    private void GoToDesktop()
    {
        if (Front == Desktop)
            return;

        // Whatever it's waiting for is what someone has to answer.
        if (!CanGoToDesktop)
        {
            if (Desktop is not null && windows.FindLast(alert => BlocksWith(alert, Desktop)) is { } alert)
                Raise(alert);
            return;
        }

        Front?.View.ReleasePointer();
        (isOnDesktop, turnsTaken, NeedsDrawing) = (true, 0, true);
        Changes++;
    }

    /// <summary>Closes a window because someone asked to, unless it has a reason to stay open.</summary>
    public void AskToClose(DesktopWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (window.Closing?.Invoke() != false)
            Close(window);
    }

    /// <summary>Closes a window. One that's closed already stays that way.</summary>
    public void Close(DesktopWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        var wasFront = window == FrontBelow;
        if (!all.Remove(window))
            return;

        if (window == Panel)
            Panel = null;
        else if (window == Desktop)
            (Desktop, isOnDesktop) = (null, false);
        else if (window == Above)
            Above = null;
        else if (window == Drawer)
            Drawer = null;
        else if (statusItems.Remove(window))
            StatusChanges++;
        else if (minimized.Remove(window))
            MinimizedChanges++;
        else
            windows.Remove(window);

        turnsTaken = 0;
        Changes++;
        if (window == askedOnDesktop)
        {
            askedOnDesktop = null;
            isOnDesktop = wasFront && CanGoToDesktop;
        }

        NeedsDrawing = true;
        window.Closed?.Invoke();
    }

    /// <summary>Where in <see cref="Windows"/> to start drawing from. Nothing under a shell screen can be seen, the wallpaper included.</summary>
    internal int FirstSeen => Math.Max(0, windows.FindLastIndex(window => window.IsScreen));

    /// <summary>How many of the windows are behind the alerts at the front, which a drawer goes under.</summary>
    internal int BehindAlerts => windows.FindLastIndex(window => !window.IsAlert) + 1;

    /// <summary>
    /// The window at a point on the screen, title bar included, or the panel, which is over them all. Behind them is the desktop.
    /// </summary>
    public DesktopWindow? At(int x, int y)
    {
        if (Above is not null)
            return Above.Area.Contains(x, y) ? Above : null;
        if (Panel?.Area.Contains(x, y) == true)
            return Panel;
        for (var index = windows.Count - 1; index >= 0; index--)
        {
            if (windows[index].Area.Contains(x, y))
                return windows[index];
        }

        return Desktop?.Area.Contains(x, y) == true ? Desktop : null;
    }

    /// <summary>
    /// Moves a window's corner to a point, as near as keeps it clear of the system's bar and leaves enough of its title bar on the
    /// screen to move it again. A shell screen stays where it is.
    /// </summary>
    public void Move(DesktopWindow window, int x, int y, DesktopRoom room)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (window.IsScreen)
            return;
        var inside = room.Inside;
        var shown = Math.Min(LeastShown, window.Area.Width);
        x = Math.Clamp(x, shown - window.Area.Width, Math.Max(0, room.Width - shown));
        y = Math.Clamp(y, inside.Y, Math.Max(inside.Y, inside.Bottom - DesktopLook.TitleBarHeight));
        NeedsDrawing |= (x, y) != (window.Area.X, window.Area.Y);
        window.Place(x, y);
    }

    /// <summary>Makes a window's content a size, as near as its document allows. One that keeps its size isn't changed.</summary>
    public void Resize(DesktopWindow window, int width, int height)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (!window.View.Document.Window.IsResizable)
            return;

        var before = window.Area;
        window.Resize(width, height);
        NeedsDrawing |= window.Area != before;
    }

    /// <summary>
    /// Gives a place to each window that hasn't one: the middle of the room above the panel, a step from the last. The panel stays
    /// in the middle of the bottom, whatever size it is, and a shell screen keeps to the room there is. When the shell has changed, every
    /// window gets the frame it has there.
    /// </summary>
    /// <param name="barRest">What the system's bar has to spare for the panel, in a shell with the panel in it.</param>
    public void PlaceNew(DesktopRoom room, Rect barRest = default)
    {
        foreach (var window in all)
        {
            NeedsDrawing |= window.Shell != room.Shell;
            window.MoveTo(room.Shell, room.Inside);
        }

        var (left, top, screenWidth, _) = room.Inside;
        var bottom = room.Inside.Bottom;
        if (room.IsBarAtBottom)
        {
            if (Panel is { } row && (row.Area != barRest || row.View.NeedsDrawing))
            {
                row.View.FitInBar(barRest.Width, barRest.Height);
                row.Place(barRest.X, barRest.Y);
            }
        }
        else if (Panel is { } panel && (!panel.IsPlaced || panel.View.NeedsDrawing))
        {
            panel.View.Fit(screenWidth - (PanelLift * 2));
            panel.Place((screenWidth - panel.View.Width) / 2, bottom - PanelLift - panel.View.Height);
        }

        // A window can still be moved under the panel. It only starts clear of it.
        if (!room.IsBarAtBottom && Panel is { Area.IsEmpty: false } inTheWay)
            bottom = inTheWay.Area.Y - PanelRoom;
        if (!windows.Exists(window => window is { IsPlaced: true, IsScreen: false }))
            placed = 0;

        if (Above is { IsPlaced: false } above)
            above.Place(Math.Max(0, (screenWidth - above.FrameSize.Width) / 2), Math.Max(top, top + ((bottom - top - above.FrameSize.Height) / 2)));
        Rect forScreens = new(left, top, screenWidth, Math.Max(0, bottom - top));
        if (Desktop is not null)
            NeedsDrawing |= Desktop.Fill(room.Screen, forScreens);
        foreach (var window in windows)
        {
            if (window.IsScreen)
            {
                NeedsDrawing |= window.Fill(room.Screen, forScreens);
                continue;
            }

            if (window.IsPlaced)
                continue;

            // An alert is in the middle, where it's looked for, and doesn't use up a step.
            var offset = window.IsAlert ? 0 : placed++ % StepsBeforeRepeating * Step;
            window.Shorten(room.Inside);
            var (width, height) = window.FrameSize;

            // A window bigger than the screen keeps its title bar on it, so it can still be closed.
            window.Place(
                Math.Max(0, Math.Min(((screenWidth - width) / 2) + offset, screenWidth - width)),
                Math.Max(top, Math.Min(top + ((bottom - top - height) / 2) + offset, bottom - height)));
        }
    }

    private void BringForward(DesktopWindow window)
    {
        Front?.View.ReleasePointer();
        (isOnDesktop, turnsTaken) = (false, 0);
        Changes++;
        windows.Remove(window);
        windows.Add(window);

        // Its app's alerts stay over it, in the order they came.
        if (!window.IsAlert)
        {
            var alerts = windows.FindAll(alert => BlocksWith(alert, window));
            windows.RemoveAll(alerts.Contains);
            windows.AddRange(alerts);
        }

        NeedsDrawing = true;
    }

    // The system's own windows have no app, and never wait on each other.
    private static bool BlocksWith(DesktopWindow alert, DesktopWindow window) =>
        alert.IsAlert && alert != window && alert.App is not null && alert.App == window.App;
}
