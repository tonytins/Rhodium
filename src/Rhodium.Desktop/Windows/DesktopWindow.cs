using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Views;

namespace Rhodium.Desktop.Windows;

/// <summary>A window: an interface with a frame, a title, and a button that closes it.</summary>
public sealed class DesktopWindow
{
    public DesktopWindow(string title, InterfaceView view)
    {
        ArgumentNullException.ThrowIfNull(title);
        ArgumentNullException.ThrowIfNull(view);
        Title = title;
        View = view;
    }

    public string Title { get; }

    public InterfaceView View { get; }

    /// <summary>Told the name of each button that's pressed.</summary>
    public Action<string>? Pressed { get; init; }

    /// <summary>Told once it has closed, however that happened.</summary>
    public Action? Closed { get; init; }

    /// <summary>Whether it has been given a place on the screen.</summary>
    public bool IsPlaced { get; private set; }

    /// <summary>Where it is, title bar included, without the line around it or its shadow.</summary>
    public Rect Area { get; private set; }

    /// <summary>Where its interface goes.</summary>
    public Rect Content => new(
        Area.X, Area.Y + DesktopLook.TitleBarHeight, Area.Width, Area.Height - DesktopLook.TitleBarHeight);

    /// <summary>The button that closes it, at the left of its title bar.</summary>
    public Rect CloseButton => new(
        Area.X + 9,
        Area.Y + ((DesktopLook.TitleBarHeight - DesktopLook.WindowButtonSize) / 2),
        DesktopLook.WindowButtonSize,
        DesktopLook.WindowButtonSize);

    /// <summary>What a click has to land on to close it, which is easier to hit than the button is.</summary>
    public Rect CloseTarget => new(Area.X, Area.Y, 28, DesktopLook.TitleBarHeight);

    internal void Place(int x, int y)
    {
        Area = new Rect(x, y, View.Document.Width, View.Document.Height + DesktopLook.TitleBarHeight);
        IsPlaced = true;
    }
}
