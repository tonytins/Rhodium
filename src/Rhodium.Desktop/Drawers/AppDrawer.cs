using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Editing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Menus;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Windows;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Drawers;

/// <summary>What an app opens beside its windows: a drawer of its own, or the controls under its status item.</summary>
/// <param name="edit">The Edit menu's lines for it, since the menu bar has those of the window in front.</param>
internal abstract class AppContent(DesktopWindow window, IReadOnlyList<MenuLine> edit) : DrawerContent
{
    public DesktopWindow Window { get; } = window;

    public override DesktopApp? App => Window.App;

    protected InterfaceView View => Window.View;

    public override void PointerDown(int x, int y, TimeSpan now)
    {
        View.PointerDown(x, y, now);
        Window.Report();
    }

    public override void PointerMoved(int x, int y)
    {
        View.PointerMoved(x, y);
        Window.Report();
    }

    public override void PointerUp(int x, int y)
    {
        View.PointerUp(x, y);
        Window.Report();
    }

    public override void Wheel(int x, int y, int distance)
    {
        View.Scroll(x, y, distance);
        Window.Report();
    }

    public override bool Wants(KeyPress key) => View.Wants(key) || (View.HasText && MenuBar.FindIn(edit, key) is not null);

    public override void Press(KeyPress key, TimeSpan now)
    {
        if (!View.Wants(key) && MenuBar.FindIn(edit, key) is { } line)
        {
            if (line.CanChoose)
                line.Chosen?.Invoke();
        }
        else
        {
            View.Press(key, now);
        }

        Window.Report();
    }

    public override bool TakeNeedsDrawing()
    {
        var needed = View.NeedsDrawing;
        View.NeedsDrawing = false;
        return needed;
    }

    public override void Draw(IPainter painter, DesktopLook look, Rect area) => ViewPainter.Draw(painter, look, View, area, isFront: true);
}

/// <summary>What's under a status item. Closing it leaves the item where it is.</summary>
/// <param name="item">Where the item is in the system's bar.</param>
internal sealed class StatusPanel(DesktopWindow window, IReadOnlyList<MenuLine> edit, Rect item) : AppContent(window, edit)
{
    private bool isUpwards;

    public override bool IsUpwards => isUpwards;

    public override Rect Place(Rect room)
    {
        isUpwards = item.Y >= room.Bottom;
        var limits = View.Document.Window;
        var (width, height) = (Math.Min(room.Width, limits.Width), Math.Min(room.Height, limits.Height));
        View.Resize(width, height);
        Window.Place(Math.Clamp(item.Right - width, room.X, room.Right - width), isUpwards ? room.Bottom - height : room.Y);
        return Window.Area;
    }

    public override void Closed()
    {
        View.ReleasePointer();
        View.Unfocus();
    }
}

/// <summary>An app's drawer. The app opened it, and closing it closes it for the app too.</summary>
internal sealed class AppDrawer(DesktopWindow window, WindowManager windows, IReadOnlyList<MenuLine> edit) : AppContent(window, edit)
{
    public override DrawerEdge? Edge => Window.View.Document.Window.Edge;

    public override Rect Place(Rect room)
    {
        var width = Math.Min(room.Width, View.Document.Window.Width);
        View.Resize(width, room.Height);
        Window.Place(Edge == DrawerEdge.Left ? room.X : room.Right - width, room.Y);
        return Window.Area;
    }

    // Its app hears that it's closing, as with a window, but has no say in it.
    public override void Closed()
    {
        if (!windows.IsOpen(Window))
            return;
        Window.Closing?.Invoke();
        windows.Close(Window);
    }
}
