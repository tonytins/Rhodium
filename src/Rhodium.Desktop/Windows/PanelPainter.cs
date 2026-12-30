using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Views.Controls;
using Rhodium.Interface;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Windows;

/// <summary>Draws the panel at the bottom of the screen, or in the system's bar, and the shelf on it. It changes nothing.</summary>
internal static class PanelPainter
{
    private const int LabelSize = 13;
    private const int LabelHeight = 24;
    private const int LabelPadding = 9;
    private const int LabelGap = 6;
    private const int MostLabelWidth = 300;
    private const int ButtonIconSize = 17;
    private const int ButtonPadding = 8;
    private const int Dash = 3;

    /// <param name="hasKeyboard">Whether the keyboard is on it, which shows on the item it's on.</param>
    /// <param name="screenWidth">What the name over an item has to stay on.</param>
    public static void Draw(IPainter painter, DesktopLook look, DesktopWindow panel, bool hasKeyboard, int screenWidth)
    {
        var area = panel.Area;
        if (area.IsEmpty || Shelf(panel.View) is not { } shelf)
            return;
        if (shelf.IsInBar)
        {
            DrawRow(painter, look, panel, shelf, hasKeyboard, screenWidth);
            return;
        }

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

    private static void DrawRow(IPainter painter, DesktopLook look, DesktopWindow panel, ShelfControl shelf, bool hasKeyboard, int screenWidth)
    {
        var area = panel.Area;
        for (var index = shelf.First; shelf.IsShown(index); index++)
            DrawButton(
                painter, look, panel.View, shelf.Items[index], shelf.PlaceOf(index).Offset(area.X, area.Y), hasKeyboard && shelf.Chosen == index, shelf.Down == index);

        if (shelf.Scrolls)
        {
            DrawArrow(painter, look, shelf.EarlierArrow.Offset(area.X, area.Y), -1, shelf.First > 0);
            DrawArrow(painter, look, shelf.LaterArrow.Offset(area.X, area.Y), 1, shelf.First + shelf.Shown < shelf.Items.Count);
        }

        // The name is on the button already, unless it had to be shortened.
        if ((hasKeyboard ? shelf.Chosen : shelf.Pointed) is not { } named || !shelf.IsShown(named))
            return;
        var place = shelf.PlaceOf(named).Offset(area.X, area.Y);
        var item = shelf.Items[named];
        if (Shorten(painter, item, place) != item.Text)
            DrawName(painter, look, item.Text, place, area.Y, screenWidth);
    }

    private static void DrawButton(IPainter painter, DesktopLook look, InterfaceView view, ShelfItem item, Rect place, bool hasKeyboard, bool isDown)
    {
        var corners = look.ControlCorners;
        var face = item.IsFront ? look.Checked : look.Standard;
        var text = face.Text;
        if (hasKeyboard)
        {
            painter.Fill(place.Inset(-3), corners.Outset(3), new Paint(look.Accent.Middle));
            painter.Fill(place.Inset(-1), corners.Outset(1), new Paint(look.Role(ColorRole.Panel)));
        }

        if (item.IsMinimized && !isDown)
        {
            // There's no window for it to stand for, so it's only the outline of a button.
            text = look.Role(ColorRole.Text);
            DrawDashes(painter, place, look.Role(ColorRole.SecondaryText));
        }
        else
        {
            if (!hasKeyboard)
                painter.Fill(place.Offset(0, 1), corners, new Paint(look.Lip));
            ViewPainter.DrawKey(painter, corners, place, face, default, isDown);
        }

        Rect icon = new(place.X + ButtonPadding, place.Y + ((place.Height - ButtonIconSize) / 2), ButtonIconSize, ButtonIconSize);
        if (item.Icon is { } name && view.FindPicture(name) is { } picture)
            painter.DrawPicture(picture, icon);
        else
            Tile.Draw(painter, look, item.Text, icon);
        painter.DrawText(
            Shorten(painter, item, place), icon.Right + ButtonPadding, place.Y + ((place.Height - painter.Typeface.LineHeight(LabelSize)) / 2), LabelSize,
            item.IsFront, text);
    }

    // Bold is a pixel wider.
    private static string Shorten(IPainter painter, ShelfItem item, Rect place) => TextLines.Break(
        item.Text, Math.Max(0, place.Width - ButtonIconSize - (ButtonPadding * 3) - 1), LabelSize, TextOverflow.Shorten, painter.Typeface)[0];

    private static void DrawDashes(IPainter painter, Rect area, Color color)
    {
        Paint paint = new(color);
        for (var x = area.X + Dash; x < area.Right - Dash; x += Dash * 2)
        {
            var length = Math.Min(Dash, area.Right - Dash - x);
            painter.Fill(new Rect(x, area.Y, length, 1), Corners.Square, paint);
            painter.Fill(new Rect(x, area.Bottom - 1, length, 1), Corners.Square, paint);
        }

        for (var y = area.Y + Dash; y < area.Bottom - Dash; y += Dash * 2)
        {
            var length = Math.Min(Dash, area.Bottom - Dash - y);
            painter.Fill(new Rect(area.X, y, 1, length), Corners.Square, paint);
            painter.Fill(new Rect(area.Right - 1, y, 1, length), Corners.Square, paint);
        }
    }

    private static void DrawArrow(IPainter painter, DesktopLook look, Rect area, int direction, bool canGo)
    {
        const int Length = 5;
        Paint paint = new(look.Role(canGo ? ColorRole.Text : ColorRole.DisabledText));
        var tip = area.X + ((area.Width + (direction * Length)) / 2);
        var middle = area.Y + (area.Height / 2);
        for (var column = 0; column < Length; column++)
            painter.Fill(new Rect(tip - (direction * column), middle - column, 1, (column * 2) + 1), Corners.Square, paint);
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
