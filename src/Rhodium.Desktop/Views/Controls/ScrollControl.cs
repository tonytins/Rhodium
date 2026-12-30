using Rhodium.Desktop.Drawing;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Views.Controls;

/// <summary>A page that can be longer than its room: how far down it is, and its bar. The view moves what's on it.</summary>
internal sealed class ScrollControl(ScrollElement element, IControlHost host) : Control(element, host)
{
    // What an arrow moves it by.
    private const int Line = 20;

    private Rect corner;

    public ScrollBar Bar { get; } = new();

    /// <summary>What of it shows the page, beside the bar.</summary>
    public Rect Inside => Bar.IsShown ? Area with { Width = Math.Max(0, Area.Width - ScrollBar.Width) } : Area;

    // The reader has made sure it has a height of its own.
    public override int HeightAt(int width) => 0;

    /// <summary>Only its bar is its own. A click anywhere else is for what's on the page.</summary>
    public override bool Covers(int x, int y) => Bar.Track.Contains(x, y);

    /// <summary>Says how long the page is, which keeps it from being scrolled past its end.</summary>
    public void SetLength(int length) => Bar.Arrange(Area, length, Area.Height, corner);

    /// <summary>Moves as little as it can to show a part of the page, with the room around the page to spare.</summary>
    /// <param name="place">Where that part is in the view now.</param>
    /// <returns>Whether it moved.</returns>
    public bool Reveal(Rect place)
    {
        // One that's taller than the room can't all be shown, and is left alone while any of it is.
        if (place.Height > Area.Height && !place.Intersect(Area).IsEmpty)
            return false;
        var spare = Math.Max(4, ((ScrollElement)Element).Padding);
        return Bar.Reveal(place.Y - Area.Y + Bar.Offset - spare, Math.Min(place.Height + (spare * 2), Area.Height));
    }

    public override void PointerDown(int x, int y, int clicks)
    {
        Bar.PointerDown(y);
        Host.Scrolled();
    }

    public override void PointerMoved(int x, int y)
    {
        if (Bar.PointerMoved(y))
            Host.Scrolled();
    }

    public override void PointerLost()
    {
        if (Bar.IsHeld)
            Host.Redraw();
        Bar.Release();
    }

    public override bool Scroll(int distance)
    {
        if (Bar.ScrollBy(distance))
            Host.Scrolled();
        return Bar.IsShown;
    }

    public override bool Press(KeyPress key, TimeSpan now)
    {
        if (key.Control || !Bar.IsShown)
            return false;
        var page = Math.Max(Line, Area.Height * 9 / 10);
        int? target = key.Key switch
        {
            DesktopKey.Up => Bar.Offset - Line,
            DesktopKey.Down => Bar.Offset + Line,
            DesktopKey.PageUp => Bar.Offset - page,
            DesktopKey.PageDown => Bar.Offset + page,
            DesktopKey.Home => 0,
            DesktopKey.End => int.MaxValue,
            _ => null,
        };
        if (target is not { } offset)
            return false;
        if (Bar.ScrollTo(offset))
            Host.Scrolled();
        return true;
    }

    protected override void Arranged(Rect corner) => this.corner = corner;
}
