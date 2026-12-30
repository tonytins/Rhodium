using Rhodium.Desktop.Drawing;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Views.Controls;

/// <summary>What a control can ask of the view it's in.</summary>
internal interface IControlHost
{
    ITypeface Typeface { get; }

    /// <summary>Says something happened, for whoever listens to the window.</summary>
    void Report(ViewEvent happened);

    /// <summary>Says it looks different.</summary>
    void Redraw();

    /// <summary>Says it may need another size, or shows another pane, so everything has to be placed again.</summary>
    void Rearrange();

    /// <summary>Says how far something is scrolled has changed, so what's on it has moved.</summary>
    void Scrolled();

    /// <summary>Asks for what a popup has to choose from to be opened over it.</summary>
    void OpenChoices(PopupControl popup);

    /// <summary>Shows the pane a button is for.</summary>
    void ShowPane(ButtonControl button);
}

/// <summary>
/// Something in a view that can be used: what it holds now, and what the mouse and the keyboard do to it. The view decides
/// which one gets them. How it looks is its painter's.
/// </summary>
internal abstract class Control(InterfaceElement element, IControlHost host)
{
    public InterfaceElement Element { get; } = element;

    /// <summary>Where it is in the view, or empty while it isn't shown.</summary>
    public Rect Area { get; private set; }

    public bool IsDisabled { get; private set; }

    /// <summary>Whether Tab stops at it.</summary>
    public virtual bool TakesKeyboard => true;

    /// <summary>The part of it the keyboard is on, which is kept in sight on a page that scrolls.</summary>
    public virtual Rect KeyboardPlace => Area;

    protected IControlHost Host { get; } = host;

    /// <summary>Tells it where it is. It comes before anything else can happen to it, and whenever that changes.</summary>
    /// <param name="corner">The corner that resizes the window, which nothing can be used under.</param>
    public void Arrange(Rect area, Rect corner)
    {
        Area = area;
        Arranged(corner);
    }

    /// <returns>Whether that's different.</returns>
    public bool SetDisabled(bool value)
    {
        var isDifferent = IsDisabled != value;
        IsDisabled = value;
        if (value)
            PointerLost();
        return isDifferent;
    }

    /// <summary>How tall it is when its document doesn't say.</summary>
    public abstract int HeightAt(int width);

    /// <summary>Whether the mouse is on it at a point, rather than on what it holds.</summary>
    public virtual bool Covers(int x, int y) => Area.Contains(x, y);

    /// <param name="clicks">2 for the second of a double click.</param>
    public virtual void PointerDown(int x, int y, int clicks)
    {
    }

    /// <summary>The mouse moved, with the button that went down on it still down.</summary>
    public virtual void PointerMoved(int x, int y)
    {
    }

    public virtual void PointerUp(int x, int y) => PointerLost();

    /// <summary>The mouse is let go without its button coming up, such as when the window goes behind another.</summary>
    public virtual void PointerLost()
    {
    }

    /// <summary>The mouse is over it, with no button down.</summary>
    public virtual void PointerOver(int x, int y)
    {
    }

    /// <summary>The mouse isn't over it any more, or its button is busy elsewhere.</summary>
    public virtual void PointerGone()
    {
    }

    /// <summary>The wheel turned over it.</summary>
    /// <param name="distance">How far down to go, in pixels.</param>
    /// <returns>Whether it scrolls at all. If it doesn't, the page it's on can.</returns>
    public virtual bool Scroll(int distance) => false;

    /// <summary>Gives it a key, while it has the keyboard.</summary>
    /// <returns>Whether it had a use for it. If it didn't, the key can press a button.</returns>
    public virtual bool Press(KeyPress key, TimeSpan now) => false;

    /// <param name="isFromKeyboard">Whether Tab brought it, rather than a click.</param>
    public virtual void KeyboardCame(bool isFromKeyboard)
    {
    }

    public virtual void KeyboardLeft()
    {
    }

    public virtual void Tick(TimeSpan now)
    {
    }

    protected virtual void Arranged(Rect corner)
    {
    }

    // The reader has made sure that what reports anything has a name.
    protected void Report(ViewEventKind kind) => Host.Report(new ViewEvent(Element.Name!, kind));
}
