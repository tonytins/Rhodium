using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Windows;
using Rhodium.Interface;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Menus;

/// <summary>Draws the system's bar, a window's own row of menus, and what's open from either. It changes nothing.</summary>
internal static class MenuPainter
{
    private const int MarkTextSize = 9;

    /// <summary>Draws the bar, without what's open from it.</summary>
    public static void DrawBar(IPainter painter, DesktopLook look, MenuBar bar)
    {
        // Its line is along the side that faces the windows.
        var area = bar.Room.Bar;
        var isAtBottom = bar.Room.IsBarAtBottom;
        var inside = area with { Y = isAtBottom ? area.Y + 1 : area.Y, Height = area.Height - 1 };
        var line = area with { Y = isAtBottom ? area.Y : area.Bottom - 1, Height = 1 };
        if (look.MenuBarGlass is { } glass)
        {
            glass.Draw(painter, inside, Corners.Square, area.Height * 58 / 100);
            painter.Fill(line, Corners.Square, new Paint(look.WindowEdge with { Alpha = 128 }));
        }
        else if (isAtBottom)
        {
            painter.Fill(line, Corners.Square, new Paint(look.WindowEdge));
            painter.Fill(inside, Corners.Square, look.MenuBar with { LastRow = default });
        }
        else
        {
            painter.Fill(area, Corners.Square, look.MenuBar);
        }

        if (!bar.Box.IsEmpty)
            ViewPainter.DrawBox(painter, look, bar.Box);
        for (var index = 0; index < bar.InBar; index++)
        {
            if (isAtBottom && bar.Menus[index].Kind == BarTitle.System)
                DrawSystemKey(painter, look, bar.Menus[index], MenuBar.KeyOf(bar.Titles[index], isFirst: true), index == bar.OpenIndex);
            else
                DrawTitle(painter, look, bar.Menus[index], bar.Titles[index], index == bar.OpenIndex);
        }

        for (var index = 0; index < bar.Items.Count; index++)
        {
            var place = index + bar.Menus.Count;
            if (!bar.Titles[place].IsEmpty)
                DrawItem(painter, look, bar.Items[index], isAtBottom ? MenuBar.KeyOf(bar.Titles[place], isFirst: false).Inset(0, 1) : bar.Titles[place] with { Height = area.Height - 1 }, bar.Items[index].IsOpened || place == bar.OpenIndex || place == bar.Pushed);
        }

        if (!bar.ClockArea.IsEmpty)
            DrawLine(painter, bar.Clock, bar.ClockArea.X, isAtBottom ? bar.ClockArea : bar.ClockArea with { Height = area.Height - 1 }, look.Role(ColorRole.Text), isBold: false);
    }

    /// <summary>Draws what's open from the bar, or from the window in front.</summary>
    public static void DrawOpen(IPainter painter, DesktopLook look, MenuBar bar)
    {
        for (var level = 0; level < bar.Open.Count; level++)
        {
            var menu = bar.Open[level];
            DrawMenu(painter, look, menu, level > 0 ? look.MenuCorners : menu.IsUpwards ? look.MenuCorners with { Bottom = 0 } : look.MenuCorners with { Top = 0 });
        }
    }

    /// <summary>Draws a window's own menus in the row it has for them, if it has one.</summary>
    /// <param name="open">Which of them is open, or -1.</param>
    public static void DrawRow(IPainter painter, DesktopLook look, DesktopWindow window, int open)
    {
        var row = window.MenuRow;
        if (row.IsEmpty)
            return;
        painter.Fill(row, Corners.Square, look.TitleBarBehind);
        if (window.Menus is not { } menus)
            return;
        for (var index = 0; index < menus.Titles.Count; index++)
            DrawTitle(painter, look, menus.Shown[index], menus.Titles[index].Offset(row.X, row.Y), index == open);
    }

    // It's a button with the system's name on it, since there's room, and what's at the edge of the screen has to be found.
    private static void DrawSystemKey(IPainter painter, DesktopLook look, BarMenu menu, Rect area, bool isOpen)
    {
        const int Side = 6;
        var face = isOpen ? look.AccentFace : look.Standard;
        painter.Fill(area.Offset(0, 1), look.ControlCorners, new Paint(look.Lip));
        ViewPainter.DrawKey(painter, look.ControlCorners, area, face, default, isDown: false);
        Rect mark = new(area.X + Side, area.Y, DesktopLook.SystemMarkSize, area.Height);
        DrawMark(painter, menu.Title, mark, face.Text, face.Paint);
        DrawLine(painter, SystemVersion.Name, mark.Right + 7, area, face.Text, isBold: false);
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

    private static void DrawItem(IPainter painter, DesktopLook look, BarMenu item, Rect row, bool isOpen)
    {
        if (isOpen)
            painter.Fill(row, Corners.Square, look.Accent.Paint);

        var color = isOpen ? look.Accent.Text : look.Role(ColorRole.Text);
        var inside = MenuBar.InsideItem(row);
        if (item.Kind == BarTitle.Bell)
        {
            painter.DrawMask(item.HasNews?.Invoke() == true ? Bell.Filled : Bell.Outline, inside.X, row.Y + ((row.Height - Bell.Height) / 2), color);
            return;
        }

        if (item.Kind == BarTitle.Plug)
        {
            painter.DrawMask(Plug.Shape, inside.X, row.Y + ((row.Height - Plug.Height) / 2), color);
            return;
        }

        if (item.Picture is { } picture)
        {
            painter.DrawPicture(picture, new Rect(inside.X, row.Y + ((row.Height - MenuBar.PictureSize) / 2), MenuBar.PictureSize, MenuBar.PictureSize));
            var used = MenuBar.PictureSize + MenuBar.PictureGap;
            inside = inside with { X = inside.X + used, Width = Math.Max(0, inside.Width - used) };
        }

        if (item.Title.Length > 0)
            DrawLine(painter, TextLines.Break(item.Title, inside.Width, OpenMenu.TextSize, TextOverflow.Shorten, painter.Typeface)[0], inside.X, row, color, isBold: false);
    }

    private static void DrawMark(IPainter painter, string mark, Rect inside, Color color, Paint behind)
    {
        var box = inside with { Y = inside.Y + ((inside.Height - DesktopLook.SystemMarkSize) / 2), Height = DesktopLook.SystemMarkSize };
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
                DrawRow(painter, look, menu.Lines[index], row, index == menu.Lit, menu.WordsLeft);
        }
    }

    private static void DrawBackground(IPainter painter, DesktopLook look, Rect area, Corners corners)
    {
        painter.DrawShadow(area, look.FrontShadow);
        painter.Fill(area.Inset(-1), corners.Outset(1), new Paint(look.WindowEdge));
        painter.Fill(area, corners, new Paint(look.Pane));
    }

    private static void DrawRow(IPainter painter, DesktopLook look, MenuLine line, Rect row, bool isLit, int wordsLeft = OpenMenu.TextLeft)
    {
        if (isLit)
            painter.Fill(row, Corners.Square, look.Accent.Paint);

        var isDisabled = line.IsDisabled;
        var color = isDisabled ? look.Role(ColorRole.DisabledText) : isLit ? look.Accent.Text : look.Role(ColorRole.Text);
        if (line.IsChecked)
            CheckMark.Draw(painter, row.X + 8, row.Y + 7, color);

        if (line.IsApp)
        {
            const int Size = DesktopLook.SmallIconSize;
            Rect icon = new(row.X + OpenMenu.IconLeft, row.Y + ((row.Height - Size) / 2), Size, Size);
            if (line.Icon is { } picture)
                painter.DrawPicture(picture, icon);
            else
                Tile.Draw(painter, look, line.Title, icon);
        }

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

        var left = row.X + wordsLeft;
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
