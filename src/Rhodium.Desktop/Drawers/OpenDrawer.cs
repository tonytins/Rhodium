using Rhodium.Desktop.Drawing;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Drawers;

/// <summary>
/// Decides what's open beside the windows, and where it has slid to. There's one at a time: opening another closes the first.
/// </summary>
/// <param name="room">What the system's bar leaves of the screen.</param>
internal sealed class OpenDrawer(Rect room)
{
    /// <summary>How long one takes to slide in, or away.</summary>
    public static readonly TimeSpan SlideTime = TimeSpan.FromSeconds(0.2);

    private Rect room = room;

    // How much of it is out, from 0 to 1.
    private double shown;
    private TimeSpan? last;
    private bool needsDrawing;
    private Rect place;

    /// <summary>What's open, or <see langword="null"/>. What's on its way out isn't.</summary>
    public DrawerContent? Content { get; private set; }

    /// <summary>What's sliding away.</summary>
    public DrawerContent? Leaving { get; private set; }

    /// <summary>Whether it's where it's going. Until then it doesn't answer the mouse, so nothing on it slides under a click.</summary>
    public bool HasArrived => Content is not null && shown >= 1;

    /// <summary>Where it is now, part of the way in or out.</summary>
    public Rect Area => (Content ?? Leaving) is { } content ? Slid(content) : default;

    /// <summary>Where it is once it has arrived.</summary>
    public Rect Rest => place;

    public void Open(DrawerContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var before = Content;
        (Content, Leaving, last, needsDrawing) = (content, null, null, true);
        shown = content.Edge is null ? 1 : 0;
        before?.Closed();
        content.Opened();
        place = content.Place(room);
    }

    public void Close()
    {
        if (Content is not { } content)
            return;
        (Content, Leaving, last, needsDrawing) = (null, content.Edge is null ? null : content, null, true);
        content.Closed();
    }

    /// <summary>Closes what's open, with nothing left sliding away, since the room for it isn't what it was.</summary>
    public void MoveTo(Rect room)
    {
        Close();
        (Leaving, this.room, needsDrawing) = (null, room, true);
    }

    /// <summary>Puts it where it's going at once, for something that can't wait to use it.</summary>
    public void Arrive()
    {
        if (Content is null || HasArrived)
            return;
        (shown, needsDrawing) = (1, true);
    }

    /// <summary>Slides it as far as it should be by now.</summary>
    public void Tick(TimeSpan now, bool hasMotion)
    {
        var isOpening = Content is not null;
        if (isOpening ? shown >= 1 : Leaving is null)
            return;

        // The first step only starts the time, since whatever opened it may have taken a while.
        var step = !hasMotion ? 1 : last is { } before ? (now - before) / SlideTime : 0;
        last = now;
        shown = Math.Clamp(shown + (isOpening ? step : -step), 0, 1);
        needsDrawing = true;
        if (!isOpening && shown <= 0)
            Leaving = null;
    }

    /// <returns>Whether it looks different from when this was last asked.</returns>
    public bool TakeNeedsDrawing()
    {
        var needed = needsDrawing;
        needsDrawing = false;
        return Content?.TakeNeedsDrawing() == true || needed;
    }

    // Quick at first, then settling.
    private Rect Slid(DrawerContent content)
    {
        var hidden = (int)Math.Round(place.Width * Math.Pow(1 - shown, 3));
        return content.Edge switch
        {
            DrawerEdge.Right => place.Offset(hidden, 0),
            DrawerEdge.Left => place.Offset(-hidden, 0),
            _ => place,
        };
    }
}
