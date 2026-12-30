using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Views;
using Rhodium.Interface;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Menus;

/// <summary>Draws the menu bar and what's open under it. It changes nothing.</summary>
internal static class MenuPainter
{
    private const int MarkTextSize = 9;

    public static void Draw(IPainter painter, DesktopLook look, MenuBar bar, int width)
    {
        Rect area = new(0, 0, width, DesktopLook.MenuBarHeight);
        if (look.MenuBarGlass is { } glass)
        {
            glass.Draw(painter, area with { Height = area.Height - 1 }, Corners.Square, area.Height * 58 / 100);
            painter.Fill(area with { Y = area.Bottom - 1, Height = 1 }, Corners.Square, new Paint(look.WindowEdge with { Alpha = 128 }));
        }
        else
        {
            painter.Fill(area, Corners.Square, look.MenuBar);
        }

        for (var index = 0; index < bar.Menus.Count; index++)
            DrawTitle(painter, look, bar.Menus[index], bar.Titles[index], index == bar.OpenIndex);
        for (var index = 0; index < bar.Items.Count; index++)
        {
            var place = index + bar.Menus.Count;
            if (!bar.Titles[place].IsEmpty)
                DrawItem(painter, look, bar.Items[index], bar.Titles[place], bar.Items[index].IsOpened || place == bar.OpenIndex || place == bar.Pushed);
        }

        if (!bar.ClockArea.IsEmpty)
            DrawLine(painter, bar.Clock, bar.ClockArea.X, bar.ClockArea with { Height = bar.ClockArea.Height - 1 }, look.Role(ColorRole.Text), isBold: false);
        for (var level = 0; level < bar.Open.Count; level++)
            DrawMenu(painter, look, bar.Open[level], level == 0 ? look.MenuCorners with { Top = 0 } : look.MenuCorners);
    }

    /// <summary>Draws what a popup has open. It sits on its button, with all of its corners round.</summary>
    public static void Draw(IPainter painter, DesktopLook look, ChoiceMenu menu)
    {
        DrawBackground(painter, look, menu.Area, look.MenuCorners);
        var clip = painter.Clip;
        painter.Clip = clip.Intersect(menu.Inside);
        for (var index = 0; index < menu.Lines.Count; index++)
        {
            var row = menu.RowAt(index);
            if (!row.Intersect(menu.Inside).IsEmpty)
                DrawRow(painter, look, menu.Lines[index], row, index == menu.Lit);
        }

        ScrollBarPainter.Draw(painter, look, menu.Bar, (0, 0), isFront: true);
        painter.Clip = clip;
    }

    private static void DrawTitle(IPainter painter, DesktopLook look, BarMenu menu, Rect area, bool isOpen)
    {
        if (isOpen)
            painter.Fill(area with { Height = area.Height - 1 }, Corners.Square, look.Accent.Paint);

        var color = isOpen ? look.Accent.Text : look.Role(ColorRole.Text);
        var inside = MenuBar.Inside(area);
        if (menu.Kind == BarTitle.System)
        {
            DrawMark(painter, menu.Title, inside, color, isOpen ? look.Accent.Paint : look.MenuBarGlass is null ? look.MenuBar : new Paint(look.Pane));
            return;
        }

        var title = TextLines.Break(menu.Title, inside.Width, OpenMenu.TextSize, TextOverflow.Shorten, painter.Typeface)[0];
        DrawLine(painter, title, inside.X, area with { Height = area.Height - 1 }, color, menu.Kind == BarTitle.App);
    }

    private static void DrawItem(IPainter painter, DesktopLook look, BarMenu item, Rect area, bool isOpen)
    {
        var row = area with { Height = area.Height - 1 };
        if (isOpen)
            painter.Fill(row, Corners.Square, look.Accent.Paint);

        var color = isOpen ? look.Accent.Text : look.Role(ColorRole.Text);
        var inside = MenuBar.InsideItem(area);
        if (item.Kind == BarTitle.Bell)
        {
            painter.DrawMask(item.HasNews?.Invoke() == true ? Bell.Filled : Bell.Outline, inside.X, (row.Height - Bell.Height) / 2, color);
            return;
        }

        if (item.Kind == BarTitle.Plug)
        {
            painter.DrawMask(Plug.Shape, inside.X, (row.Height - Plug.Height) / 2, color);
            return;
        }

        if (item.Picture is { } picture)
        {
            painter.DrawPicture(picture, new Rect(inside.X, (row.Height - MenuBar.PictureSize) / 2, MenuBar.PictureSize, MenuBar.PictureSize));
            var used = MenuBar.PictureSize + MenuBar.PictureGap;
            inside = inside with { X = inside.X + used, Width = Math.Max(0, inside.Width - used) };
        }

        if (item.Title.Length > 0)
            DrawLine(painter, TextLines.Break(item.Title, inside.Width, OpenMenu.TextSize, TextOverflow.Shorten, painter.Typeface)[0], inside.X, row, color, isBold: false);
    }

    private static void DrawMark(IPainter painter, string mark, Rect inside, Color color, Paint behind)
    {
        var box = inside with { Y = (DesktopLook.MenuBarHeight - DesktopLook.SystemMarkSize) / 2, Height = DesktopLook.SystemMarkSize };
        painter.Fill(box, Corners.All(3), new Paint(color));
        painter.Fill(box.Inset(1), Corners.All(2), behind);
        var x = box.X + ((box.Width - painter.Typeface.Measure(mark, MarkTextSize) - 1) / 2);
        var y = box.Y + ((box.Height - painter.Typeface.LineHeight(MarkTextSize)) / 2);
        painter.DrawText(mark, x, y, MarkTextSize, isBold: true, color);
    }

    private static void DrawMenu(IPainter painter, DesktopLook look, OpenMenu menu, Corners corners)
    {
        DrawBackground(painter, look, menu.Area, corners);
        for (var index = 0; index < menu.Lines.Count; index++)
        {
            var row = menu.RowAt(index);
            if (menu.Lines[index].IsSeparator)
                painter.Fill(new Rect(row.X, row.Y + OpenMenu.Ends, row.Width, 1), Corners.Square, new Paint(look.Line));
            else
                DrawRow(painter, look, menu.Lines[index], row, index == menu.Lit);
        }
    }

    private static void DrawBackground(IPainter painter, DesktopLook look, Rect area, Corners corners)
    {
        painter.DrawShadow(area, look.FrontShadow);
        painter.Fill(area.Inset(-1), corners.Outset(1), new Paint(look.WindowEdge));
        painter.Fill(area, corners, new Paint(look.Pane));
    }

    private static void DrawRow(IPainter painter, DesktopLook look, MenuLine line, Rect row, bool isLit)
    {
        if (isLit)
            painter.Fill(row, Corners.Square, look.Accent.Paint);

        var isDisabled = line.IsDisabled;
        var color = isDisabled ? look.Role(ColorRole.DisabledText) : isLit ? look.Accent.Text : look.Role(ColorRole.Text);
        if (line.IsChecked)
            CheckMark.Draw(painter, row.X + 8, row.Y + 7, color);

        var right = row.Right - OpenMenu.TextRight;
        if (line.Submenu is not null)
        {
            DrawTriangle(painter, right - 4, row.Y + (row.Height / 2), color);
            right -= 10;
        }
        else if (line.Shortcut is { } shortcut)
        {
            var keys = shortcut.ToString();
            right -= painter.Typeface.Measure(keys, OpenMenu.TextSize);
            DrawLine(painter, keys, right, row, isLit || isDisabled ? color : look.Role(ColorRole.SecondaryText), isBold: false);
            right -= 10;
        }

        var left = row.X + OpenMenu.TextLeft;
        var title = TextLines.Break(line.Title, right - left, OpenMenu.TextSize, TextOverflow.Shorten, painter.Typeface)[0];
        DrawLine(painter, title, left, row, color, isBold: false);
    }

    private static void DrawLine(IPainter painter, string text, int x, Rect row, Color color, bool isBold) => painter.DrawText(
        text, x, row.Y + ((row.Height - painter.Typeface.LineHeight(OpenMenu.TextSize)) / 2), OpenMenu.TextSize, isBold, color);

    private static void DrawTriangle(IPainter painter, int x, int middle, Color color)
    {
        for (var column = 0; column < 4; column++)
            painter.Fill(new Rect(x + column, middle - 3 + column, 1, 7 - (column * 2)), Corners.Square, new Paint(color));
    }
}
