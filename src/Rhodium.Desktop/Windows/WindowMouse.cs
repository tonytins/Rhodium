using Rhodium.Desktop.Shells;

namespace Rhodium.Desktop.Windows;

/// <summary>
/// What the mouse does to windows: raising, closing, minimizing, moving, and resizing them, and pressing what's in them. What it went
/// down on has it until its button comes up, wherever it goes in between.
/// </summary>
internal sealed class WindowMouse(WindowManager windows, DesktopRoom room)
{
    private DesktopRoom room = room;

    private enum Grab
    {
        None,
        Content,
        Button,
        Move,
        Resize,
    }

    private Grab grab;
    private DesktopWindow? window;
    private (int X, int Y) held;

    private WindowButton button;
    private bool isOnButton;

    /// <summary>The button of a window's own that's held down with the mouse on it.</summary>
    public (DesktopWindow Window, WindowButton Button)? Pushed => isOnButton && window is not null ? (window, button) : null;

    public void Down(int x, int y, TimeSpan now)
    {
        if (windows.At(x, y) is not { } found)
            return;

        // The panel has no frame, and leaves the order of the windows alone.
        if (found.IsPanel)
        {
            (window, grab) = (found, Grab.Content);
            found.View.PointerDown(x - found.Content.X, y - found.Content.Y, now);
            return;
        }

        var isWaiting = windows.IsWaiting(found);
        windows.Raise(found);
        if (isWaiting)
            return;

        window = found;
        if (found.ButtonAt(x, y) is { } pushed)
        {
            (grab, button, isOnButton) = (Grab.Button, pushed, true);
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

    /// <summary>Lets go of whatever it has hold of, since the windows are about to be somewhere else.</summary>
    public void MoveTo(DesktopRoom room)
    {
        window?.View.ReleasePointer();
        Forget();
        this.room = room;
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
        if (!windows.IsShown(window))
        {
            Forget();
            return;
        }

        switch (grab)
        {
            case Grab.Content:
                window.View.PointerMoved(x - window.Content.X, y - window.Content.Y);
                break;
            case Grab.Button:
                var isOn = window.ButtonAt(x, y) == button;
                windows.NeedsDrawing |= isOn != isOnButton;
                isOnButton = isOn;
                break;
            case Grab.Move:
                windows.Move(window, x - held.X, y - held.Y, room);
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
        var (was, on, pushed) = (grab, window, Pushed);
        Forget();
        if (on is null)
            return;

        if (was == Grab.Content)
        {
            on.View.PointerUp(x - on.Content.X, y - on.Content.Y);
            on.Report();
        }
        else if (pushed is { Button: WindowButton.Close })
        {
            windows.AskToClose(on);
        }
        else if (pushed is { Button: WindowButton.Minimize })
        {
            windows.Minimize(on);
        }
    }

    /// <summary>The mouse is somewhere, doing nothing. Only the panel shows what it's over.</summary>
    /// <param name="isFree">Whether nothing else has the mouse.</param>
    public void Over(int x, int y, bool isFree)
    {
        if (windows.Panel is not { } panel)
            return;
        if (isFree && panel.Area.Contains(x, y))
            panel.View.PointerOver(x - panel.Content.X, y - panel.Content.Y);
        else
            panel.View.PointerGone();
    }

    private void Forget()
    {
        windows.NeedsDrawing |= isOnButton;
        (grab, window, isOnButton) = (Grab.None, null, false);
    }
}
