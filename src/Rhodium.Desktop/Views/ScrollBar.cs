using Rhodium.Desktop.Drawing;

namespace Rhodium.Desktop.Views;

/// <summary>
/// How far down something is scrolled, and the bar that shows it. Whatever scrolls has one, and asks it where to start
/// drawing.
/// </summary>
internal sealed class ScrollBar
{
    public const int Width = 13;

    /// <summary>The shortest a thumb gets, so it can still be taken hold of.</summary>
    public const int LeastThumb = 26;

    private int content;
    private int room;
    private int? heldAt;

    /// <summary>How much is above what's seen, in pixels.</summary>
    public int Offset { get; private set; }

    /// <summary>Whether there's more than there's room for.</summary>
    public bool IsShown => content > room;

    public bool IsHeld => heldAt is not null;

    public bool IsAtEnd => Offset >= Furthest;

    /// <summary>Where the bar goes. It's empty when there's nothing to scroll.</summary>
    public Rect Track { get; private set; }

    public Rect Thumb
    {
        get
        {
            if (Track.IsEmpty)
                return default;
            var length = ThumbLength;
            var y = Furthest == 0 ? 0 : (int)((long)(Track.Height - length) * Offset / Furthest);
            return new Rect(Track.X + 1, Track.Y + y, Track.Width - 1, length);
        }
    }

    /// <summary>The furthest down it goes.</summary>
    public int Furthest => Math.Max(0, content - room);

    private int ThumbLength =>
        Math.Min(Track.Height, Math.Max(LeastThumb, (int)((long)Track.Height * room / Math.Max(1, content))));

    /// <summary>Says how much there is to see, and how much of it fits.</summary>
    /// <param name="inside">Where it's seen, which the bar takes the right of.</param>
    /// <param name="corner">The corner that resizes the window, which the bar stops above.</param>
    public void Arrange(Rect inside, int contentHeight, int visibleHeight, Rect corner)
    {
        (content, room) = (contentHeight, visibleHeight);
        Offset = Math.Clamp(Offset, 0, Furthest);
        Track = default;
        if (!IsShown)
        {
            heldAt = null;
            return;
        }

        Rect track = new(inside.Right - Width, inside.Y, Width, inside.Height);
        var meets = !track.Intersect(corner).IsEmpty;
        Track = meets ? track with { Height = Math.Max(0, corner.Y - track.Y) } : track;
    }

    /// <returns>Whether it moved.</returns>
    public bool ScrollTo(int offset)
    {
        offset = Math.Clamp(offset, 0, Furthest);
        var moved = offset != Offset;
        Offset = offset;
        return moved;
    }

    /// <returns>Whether it moved.</returns>
    public bool ScrollBy(int distance) => ScrollTo(Offset + distance);

    /// <summary>Moves as little as it can to show a part of what there is.</summary>
    /// <returns>Whether it moved.</returns>
    public bool Reveal(int top, int height)
    {
        if (top < Offset || height > room)
            return ScrollTo(top);
        return top + height > Offset + room && ScrollTo(top + height - room);
    }

    /// <summary>The mouse went down on the bar: it takes the thumb, or moves a page towards the mouse.</summary>
    public void PointerDown(int y)
    {
        var thumb = Thumb;
        if (y >= thumb.Y && y < thumb.Bottom)
            heldAt = y - thumb.Y;
        else
            ScrollBy((y < thumb.Y ? -1 : 1) * Math.Max(1, room * 9 / 10));
    }

    /// <returns>Whether it moved.</returns>
    public bool PointerMoved(int y)
    {
        if (heldAt is not { } held)
            return false;
        var spare = Track.Height - ThumbLength;
        return spare > 0 && ScrollTo((int)Math.Round((double)(y - held - Track.Y) * Furthest / spare));
    }

    public void Release() => heldAt = null;
}
