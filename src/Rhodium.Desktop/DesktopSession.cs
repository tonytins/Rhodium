using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Windows;

namespace Rhodium.Desktop;

/// <summary>What the mouse and keyboard did since the last frame.</summary>
/// <param name="Keys">The keys pressed, in order.</param>
/// <param name="Now">The time since the desktop opened.</param>
public readonly record struct DesktopInput(int X, int Y, bool IsButtonDown, IReadOnlyList<KeyPress> Keys, TimeSpan Now);

/// <summary>
/// One visit to the desktop. It's told what the mouse and keyboard did, passes it to whichever part it's for, and says
/// whether there's anything new to draw.
/// </summary>
public sealed class DesktopSession
{
    private readonly int width;
    private readonly int height;
    private readonly WindowManager windows;
    private readonly DesktopLook look;
    private bool wasButtonDown;
    private DesktopWindow? pointed;
    private DesktopWindow? closing;
    private bool isPointerOnClose;
    private bool isFirstFrame = true;

    public DesktopSession(int width, int height, WindowManager windows, DesktopLook look)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ArgumentNullException.ThrowIfNull(windows);
        ArgumentNullException.ThrowIfNull(look);
        this.width = width;
        this.height = height;
        this.windows = windows;
        this.look = look;
    }

    /// <summary>
    /// Whether it's time to go back to the prompt: someone asked to, or no window is left. Nothing else on the desktop can
    /// open one yet, so staying would be a dead end.
    /// </summary>
    public bool IsFinished { get; private set; }

    /// <summary>Takes what happened since the last frame.</summary>
    /// <returns>Whether the desktop looks different, and needs drawing.</returns>
    public bool Update(DesktopInput input)
    {
        windows.PlaceNew(width, height);
        UpdatePointer(input);
        foreach (var key in input.Keys)
            Press(key, input.Now);

        // Something pressed may have opened a window.
        windows.PlaceNew(width, height);
        if (windows.Windows.Count == 0)
            IsFinished = true;

        var needsDrawing = isFirstFrame || windows.NeedsDrawing;
        isFirstFrame = false;
        windows.NeedsDrawing = false;
        foreach (var window in windows.Windows)
        {
            window.View.Tick(input.Now);
            needsDrawing |= window.View.NeedsDrawing;
            window.View.NeedsDrawing = false;
        }

        return needsDrawing;
    }

    /// <summary>Draws the desktop as it is. It changes nothing.</summary>
    public void Draw(IPainter painter)
    {
        ArgumentNullException.ThrowIfNull(painter);
        painter.Fill(new Rect(0, 0, width, height), Corners.Square, new Paint(look.Backdrop));
        foreach (var window in windows.Windows)
            WindowPainter.Draw(painter, look, window, window == windows.Front, window == closing && isPointerOnClose);
    }

    private void UpdatePointer(DesktopInput input)
    {
        var wentDown = input.IsButtonDown && !wasButtonDown;
        var cameUp = !input.IsButtonDown && wasButtonDown;
        wasButtonDown = input.IsButtonDown;

        if (wentDown)
            PointerDown(input.X, input.Y);
        else if (closing is not null)
            PointerOnClose(closing, input, cameUp);
        else if (pointed is not null)
            PointerOnContent(pointed, input, cameUp);
    }

    private void PointerDown(int x, int y)
    {
        if (windows.At(x, y) is not { } window)
            return;

        windows.Raise(window);
        if (window.CloseTarget.Contains(x, y))
        {
            (closing, isPointerOnClose) = (window, true);
            windows.NeedsDrawing = true;
        }
        else if (window.Content.Contains(x, y))
        {
            pointed = window;
            window.View.PointerDown(x - window.Content.X, y - window.Content.Y);
        }
    }

    private void PointerOnClose(DesktopWindow window, DesktopInput input, bool cameUp)
    {
        var isOn = window.CloseTarget.Contains(input.X, input.Y);
        windows.NeedsDrawing |= isOn != isPointerOnClose || cameUp;
        isPointerOnClose = isOn;
        if (!cameUp)
            return;

        closing = null;
        if (isOn)
            windows.Close(window);
    }

    private void PointerOnContent(DesktopWindow window, DesktopInput input, bool cameUp)
    {
        var (x, y) = (input.X - window.Content.X, input.Y - window.Content.Y);
        if (!cameUp)
        {
            window.View.PointerMoved(x, y);
            return;
        }

        // A key may have closed it while the mouse was still down.
        pointed = null;
        if (window.View.PointerUp(x, y)?.Name is { } name && windows.Windows.Contains(window))
            window.Pressed?.Invoke(name);
    }

    private void Press(KeyPress key, TimeSpan now)
    {
        // The way out comes before anything an app could do with the keys.
        if (key is { Control: true, Key: DesktopKey.Character })
        {
            if (key is { Shift: true, Character: 'q' })
                IsFinished = true;
            else if (key is { Shift: false, Character: 'w' } && windows.Front is { } front)
                windows.Close(front);
            return;
        }

        if (windows.Front is { } window && window.View.Press(key, now)?.Name is { } name)
            window.Pressed?.Invoke(name);
    }
}
