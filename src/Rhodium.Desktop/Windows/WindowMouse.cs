using Rhodium.Desktop.Look;

namespace Rhodium.Desktop.Windows;

/// <summary>
/// What the mouse does to windows: raising, closing, moving, and resizing them, and pressing what's in them. What it went
/// down on has it until its button comes up, wherever it goes in between.
/// </summary>
internal sealed class WindowMouse(WindowManager windows, int screenWidth, int screenHeight)
{
    private enum Grab
    {
        None,
        Content,
        Close,
        Move,
        Resize,
    }

    private Grab grab;
    private DesktopWindow? window;
    private (int X, int Y) held;

    /// <summary>The window whose close button is held down with the mouse on it.</summary>
    public DesktopWindow? Closing { get; private set; }

    public void Down(int x, int y, TimeSpan now)
    {
        if (windows.At(x, y) is not { } found)
            return;

        var isWaiting = windows.IsWaiting(found);
        windows.Raise(found);
        if (isWaiting)
            return;

        window = found;
        if (found.CloseTarget.Contains(x, y))
        {
            (grab, Closing) = (Grab.Close, found);
            windows.NeedsDrawing = true;
        }
        else if (found.TitleBar.Contains(x, y) && found.View.ControlAt(x - found.Content.X, y - found.Content.Y) is null)
        {
            // It's still a click away from whatever was being typed in.
            found.View.PointerDown(x - found.Content.X, y - found.Content.Y, now);
            (grab, held) = (Grab.Move, (x - found.Area.X, y - found.Area.Y));
        }
        else if (found.Grip.Contains(x, y))
        {
            (grab, held) = (Grab.Resize, (found.Area.Right - x, found.Area.Bottom - y));
        }
        else
        {
            grab = Grab.Content;
            found.View.PointerDown(x - found.Content.X, y - found.Content.Y, now);
        }

        found.Report();
    }

    /// <summary>The wheel turned over a point, which scrolls what's there, even in a window that's behind.</summary>
    /// <param name="distance">How far down to go, in pixels.</param>
    public void Wheel(int x, int y, int distance)
    {
        if (windows.At(x, y) is not { } found || windows.IsWaiting(found))
            return;
        found.View.Scroll(x - found.Content.X, y - found.Content.Y, distance);
        found.Report();
    }

    /// <summary>The mouse may have moved with its button down.</summary>
    public void Moved(int x, int y)
    {
        if (window is null)
            return;

        // A key, or its app, may have closed it while the mouse was still down.
        if (!windows.Windows.Contains(window))
        {
            Forget();
            return;
        }

        switch (grab)
        {
            case Grab.Content:
                window.View.PointerMoved(x - window.Content.X, y - window.Content.Y);
                break;
            case Grab.Close:
                var closing = window.CloseTarget.Contains(x, y) ? window : null;
                windows.NeedsDrawing |= closing != Closing;
                Closing = closing;
                break;
            case Grab.Move:
                windows.Move(window, x - held.X, y - held.Y, screenWidth, screenHeight);
                break;
            case Grab.Resize:
                windows.Resize(window, x + held.X - window.Content.X, y + held.Y - window.Content.Y);
                break;
        }

        window.Report();
    }

    public void Up(int x, int y)
    {
        Moved(x, y);
        var (was, on, closing) = (grab, window, Closing);
        Forget();
        if (on is null)
            return;

        if (was == Grab.Content)
        {
            on.View.PointerUp(x - on.Content.X, y - on.Content.Y);
            on.Report();
        }
        else if (closing is not null)
        {
            windows.AskToClose(closing);
        }
    }

    private void Forget()
    {
        windows.NeedsDrawing |= Closing is not null;
        (grab, window, Closing) = (Grab.None, null, null);
    }
}
