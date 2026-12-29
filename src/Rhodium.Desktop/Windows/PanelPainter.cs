using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Views.Controls;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Windows;

/// <summary>Draws the panel at the bottom of the screen, and the shelf on it. It changes nothing.</summary>
internal static class PanelPainter
{
    private const int LabelSize = 13;
    private const int LabelHeight = 24;
    private const int LabelPadding = 9;
    private const int LabelGap = 6;
    private const int MostLabelWidth = 300;

    /// <param name="hasKeyboard">Whether the keyboard is on it, which shows on the item it's on.</param>
    /// <param name="screenWidth">What the name over an item has to stay on.</param>
    public static void Draw(IPainter painter, DesktopLook look, DesktopWindow panel, bool hasKeyboard, int screenWidth)
    {
        var area = panel.Area;
        if (area.IsEmpty || Shelf(panel.View) is not { } shelf)
            return;

        var corners = look.PanelCorners;
        if (look.PanelGlass is { } glass)
        {
            glass.Draw(painter, area, corners, area.Height * 58 / 100, look.PanelShadow);
            painter.Outline(area.Inset(-1), corners.Outset(1), glass.Edge);
        }
        else
        {
            painter.DrawShadow(area, look.PanelShadow);
            painter.Fill(area.Inset(-1), corners.Outset(1), new Paint(look.WindowEdge));
            painter.Fill(area, corners, look.Panel);
        }

        for (var index = 0; index < shelf.Shown; index++)
        {
            var place = shelf.PlaceOf(index).Offset(area.X, area.Y);
            if (shelf.HasLineBefore(index))
            {
                var gap = place.X - shelf.PlaceOf(index - 1).Offset(area.X, area.Y).Right;
                painter.Fill(new Rect(place.X - (gap / 2) - 1, place.Y, 1, place.Height), Corners.Square, new Paint(look.Role(ColorRole.Border)));
            }

            if (hasKeyboard && shelf.Chosen == index)
            {
                painter.Fill(place.Inset(-4), look.ControlCorners.Outset(4), new Paint(look.Accent.Middle));
                painter.Fill(place.Inset(-2), look.ControlCorners.Outset(2), look.Panel);
            }

            DrawItem(painter, look, panel.View, shelf.Items[index], shelf.Down == index ? place.Offset(0, 1) : place);
            if (shelf.Items[index].IsOpen)
                painter.Fill(new Rect(place.X + ((place.Width - 4) / 2), place.Bottom + 2, 4, 4), Corners.All(2), new Paint(look.OpenMark));
        }

        if ((hasKeyboard ? shelf.Chosen : shelf.Pointed) is { } named && named < shelf.Shown)
            DrawName(painter, look, shelf.Items[named].Text, shelf.PlaceOf(named).Offset(area.X, area.Y), area.Y, screenWidth);
    }

    private static ShelfControl? Shelf(InterfaceView view) =>
        view.Document.Roots is [ShelfElement element, ..] ? view.ControlOf(element) as ShelfControl : null;

    private static void DrawItem(IPainter painter, DesktopLook look, InterfaceView view, ShelfItem item, Rect place)
    {
        var picture = item.Icon is { } icon ? view.FindPicture(icon) : null;
        if (!item.IsWindow)
        {
            if (picture is not null)
                painter.DrawPicture(picture, place);
            else
                Tile.Draw(painter, look, item.Text, place.Inset(place.Width / 16));
            return;
        }

        // A small window, with its app's icon in it, so it can't be taken for the app.
        var window = place.Inset(1, place.Height / 10);
        var bar = Math.Max(5, window.Height / 5);
        painter.Fill(window, look.ControlCorners, new Paint(look.WindowEdge));
        painter.Fill(window.Inset(1), look.ControlCorners.Inset(1), new Paint(look.Pane));
        painter.Fill(window.Inset(1) with { Height = bar }, look.ControlCorners.Inset(1) with { Bottom = 0 }, look.TitleBar);
        var room = window.Height - bar - 2;
        Rect inside = new(window.X + ((window.Width - room) / 2), window.Y + bar + 1, room, room);
        if (picture is not null)
            painter.DrawPicture(picture, inside.Inset(2));
        else
            Tile.Draw(painter, look, item.Text, inside.Inset(2));
    }

    private static void DrawName(IPainter painter, DesktopLook look, string name, Rect icon, int top, int screenWidth)
    {
        var typeface = painter.Typeface;
        var text = TextLines.Break(name, MostLabelWidth, LabelSize, TextOverflow.Shorten, typeface)[0];
        var width = typeface.Measure(text, LabelSize) + (LabelPadding * 2);
        Rect label = new(
            Math.Clamp(icon.X + ((icon.Width - width) / 2), 1, Math.Max(1, screenWidth - width - 1)), top - LabelGap - LabelHeight, width, LabelHeight);
        painter.Fill(label.Inset(-1), look.ControlCorners, new Paint(look.WindowEdge));
        painter.Fill(label, look.ControlCorners.Inset(1), new Paint(look.Pane));
        painter.DrawText(
            text, label.X + LabelPadding, label.Y + ((LabelHeight - typeface.LineHeight(LabelSize)) / 2), LabelSize, isBold: false, look.Role(ColorRole.Text));
    }
}
