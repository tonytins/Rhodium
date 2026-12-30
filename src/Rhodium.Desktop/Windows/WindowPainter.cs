using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Menus;
using Rhodium.Desktop.Views;
using Rhodium.Interface;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Windows;

/// <summary>Draws a window: its shadow, its frame, and what's in it.</summary>
internal static class WindowPainter
{
    private const int TitleSize = 13;

    /// <param name="down">The button of its own that's held down.</param>
    /// <param name="openMenu">Which of its own menus is open, or -1.</param>
    public static void Draw(IPainter painter, DesktopLook look, DesktopWindow window, bool isFront, WindowButton? down, int openMenu = -1)
    {
        if (window.IsScreen)
        {
            DrawScreen(painter, look, window, isFront, openMenu);
            return;
        }

        var area = window.Area;
        var corners = look.WindowCorners;
        painter.DrawShadow(area, isFront ? look.FrontShadow : look.BehindShadow);
        painter.Fill(area.Inset(-1), corners.Outset(1), new Paint(look.WindowEdge));
        painter.KeepCorners(area, corners with { Top = 0 });
        painter.Fill(area with { Y = window.Content.Y, Height = window.Content.Height }, Corners.Square, look.WindowBody);
        DrawBar(painter, look, window, isFront);
        MenuPainter.DrawRow(painter, look, window, openMenu);
        DrawSidebar(painter, look, window);
        DrawOwnButton(painter, window.CloseButton, isFront ? look.CloseButton : look.WindowButtonBehind, down == WindowButton.Close);
        if (window.CanMinimize)
            DrawOwnButton(painter, window.MinimizeButton, isFront ? look.MinimizeButton : look.WindowButtonBehind, down == WindowButton.Minimize);
        DrawTitle(painter, look, window, isFront);
        ViewPainter.Draw(painter, look, window.View, window.Content, isFront);
        painter.RoundCorners();
        if (!window.Grip.IsEmpty)
            DrawGrip(painter, look, window.Grip);
    }

    // It has no frame, so there's only what's behind its controls, which reaches under the system's bar and the panel.
    private static void DrawScreen(IPainter painter, DesktopLook look, DesktopWindow window, bool isFront, int openMenu)
    {
        var style = window.View.Document.Window.Style;
        var own = look.For(style);
        var color = own.Background(style);

        // What the desktop doesn't colour is the wallpaper's.
        if (color is not null || !window.IsDesktop)
            painter.Fill(window.Area, Corners.Square, color is { } known ? new Paint(known) : own.WindowBody);
        MenuPainter.DrawRow(painter, look, window, openMenu);
        ViewPainter.Draw(painter, own, window.View, window.Content, isFront);
    }

    // Three lines across the corner, to take hold of.
    private static void DrawGrip(IPainter painter, DesktopLook look, Rect grip)
    {
        for (var line = 0; line < 3; line++)
        {
            var length = 3 + (line * 4);
            for (var dot = 0; dot < length; dot++)
            {
                Rect at = new(grip.Right - 3 - dot, grip.Bottom - 2 - length + dot, 1, 1);
                painter.Fill(at, Corners.Square, new Paint(look.Role(ColorRole.DisabledText)));
            }
        }
    }

    // A toolbar with a row of its own is flat, so there's one title bar to a window.
    private static void DrawBar(IPainter painter, DesktopLook look, DesktopWindow window, bool isFront)
    {
        painter.Fill(window.TitleBar, look.WindowCorners with { Bottom = 0 }, isFront ? look.TitleBar : look.TitleBarBehind);
        if (!window.ToolbarRow.IsEmpty)
            painter.Fill(window.ToolbarRow, Corners.Square, look.TitleBarBehind);
    }

    // It runs the height of the window, under any rows of its own, with the window's corners at its left and a line at its right.
    private static void DrawSidebar(IPainter painter, DesktopLook look, DesktopWindow window)
    {
        var sidebar = window.Sidebar;
        if (sidebar.IsEmpty)
            return;

        var clip = painter.Clip;
        painter.Clip = clip.Intersect(sidebar);
        painter.Fill(window.Area, look.WindowCorners with { Bottom = 0 }, new Paint(look.Sidebar));
        painter.Fill(sidebar with { X = sidebar.Right - 1, Width = 1 }, Corners.Square, new Paint(look.Line));
        painter.Clip = clip;
    }

    private static void DrawOwnButton(IPainter painter, Rect button, Face face, bool isDown)
    {
        painter.Fill(button, Corners.All(button.Width / 2), new Paint(face.Edge));
        painter.Fill(button.Inset(1), Corners.All(button.Width / 2), isDown ? new Paint(face.Paint.Bottom) : face.Paint);
    }

    private static void DrawTitle(IPainter painter, DesktopLook look, DesktopWindow window, bool isFront)
    {
        var room = window.TitleRoom;
        if (room.IsEmpty)
            return;

        // Centred on the whole bar, unless that would run into something.
        var bar = window.TitleBar;
        var title = TextLines.Break(window.Title, room.Width, TitleSize, TextOverflow.Shorten, painter.Typeface)[0];
        var width = painter.Typeface.Measure(title, TitleSize) + 1;
        var start = window.Sidebar.IsEmpty || window.Sidebar.Y > bar.Y ? bar.X : window.Content.X;
        var x = Math.Clamp(start + ((bar.Right - start - width) / 2), room.X, Math.Max(room.X, room.Right - width));
        var y = bar.Y + ((bar.Height - 1 - painter.Typeface.LineHeight(TitleSize)) / 2);
        painter.DrawText(
            title, x, y, TitleSize, isBold: true, look.Role(isFront ? ColorRole.Text : ColorRole.DisabledText));
    }
}
