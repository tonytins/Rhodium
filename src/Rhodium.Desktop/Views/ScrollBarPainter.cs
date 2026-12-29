using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;

namespace Rhodium.Desktop.Views;

/// <summary>Draws a scroll bar, for whatever has one.</summary>
internal static class ScrollBarPainter
{
    /// <param name="offset">Where what it scrolls starts on the screen.</param>
    public static void Draw(IPainter painter, DesktopLook look, ScrollBar bar, (int X, int Y) offset, bool isFront)
    {
        if (bar.Track.IsEmpty)
            return;

        var track = bar.Track.Offset(offset.X, offset.Y);
        painter.Fill(track, Corners.Square, new Paint(look.Track) { FirstRow = look.InsetShade });
        painter.Fill(track with { Width = 1 }, Corners.Square, new Paint(look.TrackEdge));

        var thumb = bar.Thumb.Offset(offset.X, offset.Y);
        var (left, right, edge) = look.Thumb;
        if (!isFront)
            (left, right, edge) = (look.Disabled.Paint.Top, look.Disabled.Paint.Bottom, look.Disabled.Edge);
        else if (bar.IsHeld)
            (left, right) = (look.Alternate.Paint.Top, look.Alternate.Paint.Bottom);
        painter.Fill(thumb, look.ControlCorners, new Paint(edge));

        // It's round from side to side, so it's filled a column at a time. The ones at each side stop short of the corners.
        var inside = thumb.Inset(1);
        for (var column = 0; column < inside.Width; column++)
        {
            var ends = Math.Max(0, 2 - Math.Min(column, inside.Width - 1 - column));
            var color = Paint.Mix(left, right, column * 255 / Math.Max(1, inside.Width - 1));
            painter.Fill(new Rect(inside.X + column, inside.Y + ends, 1, inside.Height - (ends * 2)), Corners.Square, new Paint(color));
        }

        for (var line = -1; line <= 1; line++)
        {
            Rect grip = new(thumb.X + ((thumb.Width - 5) / 2), thumb.Y + (thumb.Height / 2) + (line * 3), 5, 1);
            painter.Fill(grip, Corners.Square, new Paint(edge));
        }
    }
}
