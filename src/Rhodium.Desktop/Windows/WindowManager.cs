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

    private readonly List<DesktopWindow> windows = [];
    private int placed;

    /// <summary>The open windows, from the back to the front.</summary>
    public IReadOnlyList<DesktopWindow> Windows => windows;

    /// <summary>The one in front, which has the keyboard.</summary>
    public DesktopWindow? Front => windows.Count == 0 ? null : windows[^1];

    /// <summary>Whether something changed how the windows look since this was last cleared.</summary>
    public bool NeedsDrawing { get; set; }

    /// <summary>Opens a window in front of the others.</summary>
    public void Open(DesktopWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (windows.Contains(window))
            throw new InvalidOperationException($"{window.Title} is already open.");

        Front?.View.ReleasePointer();
        windows.Add(window);
        NeedsDrawing = true;
    }

    /// <summary>Brings a window to the front.</summary>
    public void Raise(DesktopWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (window == Front || !windows.Remove(window))
            return;

        Front?.View.ReleasePointer();
        windows.Add(window);
        NeedsDrawing = true;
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

    /// <summary>Gives a place to each window that hasn't one: the middle of the screen, a step from the last.</summary>
    public void PlaceNew(int screenWidth, int screenHeight)
    {
        if (!windows.Exists(window => window.IsPlaced))
            placed = 0;

        foreach (var window in windows)
        {
            if (window.IsPlaced)
                continue;

            var offset = placed++ % StepsBeforeRepeating * Step;
            var width = window.View.Document.Width;
            var height = window.View.Document.Height + DesktopLook.TitleBarHeight;

            // A window bigger than the screen keeps its title bar on it, so it can still be closed.
            window.Place(
                Math.Max(0, Math.Min(((screenWidth - width) / 2) + offset, screenWidth - width)),
                Math.Max(0, Math.Min(((screenHeight - height) / 2) + offset, screenHeight - height)));
        }
    }
}
