using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Keyboard;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Menus;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Windows;

namespace Rhodium.Desktop;

/// <summary>What the mouse and keyboard did since the last frame.</summary>
/// <param name="Keys">The keys pressed, in order.</param>
/// <param name="Now">The time since the desktop opened.</param>
public readonly record struct DesktopInput(int X, int Y, bool IsButtonDown, IReadOnlyList<KeyPress> Keys, TimeSpan Now);

/// <summary>
/// One visit to the desktop. It's told what the mouse and keyboard did, passes it to whichever part it's for, and says
/// whether there's anything new to draw. The parts have the rules.
/// </summary>
public sealed class DesktopSession
{
    // How far a window goes for one press of a key.
    private const int KeyStep = 24;

    private readonly int width;
    private readonly int height;
    private readonly WindowManager windows;
    private readonly DesktopLook look;
    private readonly Dialogs dialogs;
    private readonly MenuBar menus;
    private readonly WindowMouse mouse;
    private DesktopWindow? menusAreFor;
    private (int X, int Y) pointer;
    private bool wasButtonDown;
    private bool menusHaveMouse;
    private bool isFirstFrame = true;

    public DesktopSession(int width, int height, WindowManager windows, DesktopLook look, Dialogs dialogs)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        ArgumentNullException.ThrowIfNull(windows);
        ArgumentNullException.ThrowIfNull(look);
        ArgumentNullException.ThrowIfNull(dialogs);
        this.width = width;
        this.height = height;
        this.windows = windows;
        this.look = look;
        this.dialogs = dialogs;
        menus = new MenuBar(dialogs.Typeface, new Rect(0, 0, width, height));
        mouse = new WindowMouse(windows, width, height);
    }

    /// <summary>Whether someone asked to go back to the prompt.</summary>
    public bool IsFinished { get; private set; }

    internal MenuBar Menus => menus;

    /// <summary>Takes what happened since the last frame.</summary>
    /// <returns>Whether the desktop looks different, and needs drawing.</returns>
    public bool Update(DesktopInput input)
    {
        KeepUp();
        UpdatePointer(input);
        foreach (var key in input.Keys)
        {
            // What came before may have closed a window, or brought another forward.
            KeepUp();
            Press(key, input.Now);
        }

        KeepUp();
        menus.Tick(input.Now);

        var needsDrawing = isFirstFrame || windows.NeedsDrawing || menus.NeedsDrawing;
        isFirstFrame = false;
        windows.NeedsDrawing = false;
        menus.NeedsDrawing = false;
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
            WindowPainter.Draw(painter, look, window, window == windows.Front, window == mouse.Closing);
        MenuPainter.Draw(painter, look, menus, width);
    }

    // New windows get a place, and the bar shows the front one's menus.
    private void KeepUp()
    {
        windows.PlaceNew(width, height);
        if (menus.Menus.Count > 0 && menusAreFor == windows.Front)
            return;

        menusAreFor = windows.Front;
        menus.Show(StandardMenus.For(menusAreFor, windows, dialogs, () => IsFinished = true));
    }

    // Whichever part the button went down on has the mouse until it comes up.
    private void UpdatePointer(DesktopInput input)
    {
        var (x, y) = (input.X, input.Y);
        var wentDown = input.IsButtonDown && !wasButtonDown;
        var cameUp = !input.IsButtonDown && wasButtonDown;
        var hasMoved = (x, y) != pointer;
        wasButtonDown = input.IsButtonDown;
        pointer = (x, y);

        if (wentDown)
        {
            menusHaveMouse = menus.IsOpen || y < DesktopLook.MenuBarHeight;
            if (menusHaveMouse)
                menus.PointerDown(x, y);
            else
                mouse.Down(x, y);
            return;
        }

        // A menu opened from the keyboard keeps the line that's lit until the mouse really moves.
        if (hasMoved && menus.IsOpen)
            menus.PointerMoved(x, y, input.Now);
        if (cameUp && menusHaveMouse)
            Choose(menus.PointerUp(x, y));
        else if (cameUp)
            mouse.Up(x, y);
        else if (input.IsButtonDown && !menusHaveMouse)
            mouse.Moved(x, y);
        if (cameUp)
            menusHaveMouse = false;
    }

    private void Press(KeyPress key, TimeSpan now)
    {
        var shortcut = menus.Find(key);
        switch (KeyboardOwner.Of(key, menus.IsOpen, shortcut is not null))
        {
            case KeyOwner.Exit:
                IsFinished = true;
                break;
            case KeyOwner.Menu:
                Choose(menus.Press(key));
                break;
            case KeyOwner.MenuBar:
                menus.OpenFirst();
                break;
            case KeyOwner.Windows when key.Key == DesktopKey.Tab:
                windows.Cycle(isBackward: key.Shift);
                break;
            case KeyOwner.Windows:
                MoveFront(key);
                break;
            case KeyOwner.Shortcut:
                Choose(shortcut);
                break;
            default:
                if (windows.Front is { } window && window.View.Press(key, now)?.Name is { } name)
                    window.Pressed?.Invoke(name);
                break;
        }
    }

    private static void Choose(MenuLine? line)
    {
        if (line is { CanChoose: true })
            line.Chosen?.Invoke();
    }

    // With Shift, the arrows change its size instead.
    private void MoveFront(KeyPress key)
    {
        if (windows.Front is not { } window)
            return;

        var (x, y) = key.Key switch
        {
            DesktopKey.Left => (-KeyStep, 0),
            DesktopKey.Right => (KeyStep, 0),
            DesktopKey.Up => (0, -KeyStep),
            _ => (0, KeyStep),
        };
        if (key.Shift)
            windows.Resize(window, window.View.Width + x, window.View.Height + y);
        else
            windows.Move(window, window.Area.X + x, window.Area.Y + y, width, height);
    }
}
