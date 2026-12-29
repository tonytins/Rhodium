using Rhodium.Desktop.Look;

namespace Rhodium.Desktop.Windows;

/// <summary>
/// Decides which windows are open, their order, and where they are. It lasts as long as the system does, so windows are still
/// there after a visit to the prompt.
/// </summary>
public sealed class WindowManager
{
    // How far down and across each new window is from the one before, so its title can be seen.
    private const int Step = 26;
    private const int StepsBeforeRepeating = 6;

    /// <summary>How much of a window's title bar stays on the screen, so there's always something to drag it back by.</summary>
    internal const int LeastShown = 60;

    private readonly List<DesktopWindow> windows = [];
    private int placed;

    /// <summary>The open windows, from the back to the front.</summary>
    public IReadOnlyList<DesktopWindow> Windows => windows;

    /// <summary>The one in front, which has the keyboard. It's never one that's waiting on an alert.</summary>
    public DesktopWindow? Front => windows.Count == 0 ? null : windows[^1];

    /// <summary>Whether something changed how the windows look since this was last cleared.</summary>
    public bool NeedsDrawing { get; set; }

    /// <summary>Opens a window in front of the others, or behind its app's alert.</summary>
    public void Open(DesktopWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (windows.Contains(window))
            throw new InvalidOperationException($"{window.Title} is already open.");

        BringForward(window);
    }

    /// <summary>Brings a window to the front, with any alert it's waiting on in front of it.</summary>
    public void Raise(DesktopWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (window != Front && windows.Contains(window))
            BringForward(window);
    }

    /// <summary>Whether a window can't be used until an alert is answered.</summary>
    public bool IsWaiting(DesktopWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        return windows.Exists(alert => BlocksWith(alert, window) && windows.IndexOf(alert) > windows.IndexOf(window));
    }

    /// <summary>
    /// Sends the front window to the back, so the next one is in front, or brings the back one forward. Doing it over and
    /// over comes to every window.
    /// </summary>
    public void Cycle(bool isBackward)
    {
        var usable = windows.FindAll(window => !IsWaiting(window));
        if (usable.Count < 2)
            return;

        if (isBackward)
        {
            BringForward(usable[0]);
            return;
        }

        // What waits on an alert goes back with it, and stays behind it.
        var front = usable[^1];
        Front?.View.ReleasePointer();
        var going = windows.FindAll(window => window == front || BlocksWith(front, window));
        windows.RemoveAll(going.Contains);
        windows.InsertRange(0, going);
        NeedsDrawing = true;
        BringForward(usable[^2]);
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
        if (!windows.Remove(window))
            return;

        NeedsDrawing = true;
        window.Closed?.Invoke();
    }

    /// <summary>The window at a point on the screen, title bar included.</summary>
    public DesktopWindow? At(int x, int y)
    {
        for (var index = windows.Count - 1; index >= 0; index--)
        {
            if (windows[index].Area.Contains(x, y))
                return windows[index];
        }

        return null;
    }

    /// <summary>
    /// Moves a window's corner to a point, as near as keeps it below the menu bar and leaves enough of its title bar on the
    /// screen to move it again.
    /// </summary>
    public void Move(DesktopWindow window, int x, int y, int screenWidth, int screenHeight)
    {
        ArgumentNullException.ThrowIfNull(window);
        var shown = Math.Min(LeastShown, window.Area.Width);
        x = Math.Clamp(x, shown - window.Area.Width, Math.Max(0, screenWidth - shown));
        y = Math.Clamp(y, DesktopLook.MenuBarHeight, Math.Max(DesktopLook.MenuBarHeight, screenHeight - DesktopLook.TitleBarHeight));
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

    /// <summary>Gives a place to each window that hasn't one: the middle of the screen, a step from the last.</summary>
    public void PlaceNew(int screenWidth, int screenHeight)
    {
        if (!windows.Exists(window => window.IsPlaced))
            placed = 0;

        foreach (var window in windows)
        {
            if (window.IsPlaced)
                continue;

            // An alert is in the middle, where it's looked for, and doesn't use up a step.
            var offset = window.IsAlert ? 0 : placed++ % StepsBeforeRepeating * Step;
            var (width, height) = window.FrameSize;
            var top = DesktopLook.MenuBarHeight;

            // A window bigger than the screen keeps its title bar on it, so it can still be closed.
            window.Place(
                Math.Max(0, Math.Min(((screenWidth - width) / 2) + offset, screenWidth - width)),
                Math.Max(top, Math.Min(top + ((screenHeight - top - height) / 2) + offset, screenHeight - height)));
        }
    }

    private void BringForward(DesktopWindow window)
    {
        Front?.View.ReleasePointer();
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
