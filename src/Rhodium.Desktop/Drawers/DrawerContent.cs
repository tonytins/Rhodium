using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Windows;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Drawers;

/// <summary>
/// Something that opens beside the windows for a moment: an app's drawer, the notification history, or what's under a status item.
/// <see cref="OpenDrawer"/> has the rules they share, and this is what each does with the mouse and the keyboard.
/// </summary>
/// <remarks>Points are measured from its top left corner.</remarks>
internal abstract class DrawerContent
{
    /// <summary>Which side it slides in from, or <see langword="null"/> for what opens from the system's bar, which is there at once.</summary>
    public virtual DrawerEdge? Edge => null;

    /// <summary>Whether it opens upwards, from a bar along the bottom.</summary>
    public virtual bool IsUpwards => false;

    /// <summary>The app it belongs to, or <see langword="null"/> when it's the system's.</summary>
    public virtual DesktopApp? App => null;

    /// <summary>Where it goes once it's open.</summary>
    /// <param name="room">What the system's bar leaves of the screen.</param>
    public abstract Rect Place(Rect room);

    /// <summary>It's open now.</summary>
    public virtual void Opened()
    {
    }

    /// <summary>It's closed, or about to slide away, and nothing more will be asked of it but to be drawn.</summary>
    public virtual void Closed()
    {
    }

    public abstract void PointerDown(int x, int y, TimeSpan now);

    public abstract void PointerMoved(int x, int y);

    public abstract void PointerUp(int x, int y);

    public abstract void Wheel(int x, int y, int distance);

    public abstract void Press(KeyPress key, TimeSpan now);

    /// <summary>Whether it has a use for a key that comes before a menu's shortcut.</summary>
    public virtual bool Wants(KeyPress key) => false;

    /// <returns>Whether it looks different from when this was last asked.</returns>
    public abstract bool TakeNeedsDrawing();

    /// <summary>Draws what's on it. What it's made of is drawn already.</summary>
    public abstract void Draw(IPainter painter, DesktopLook look, Rect area);
}
