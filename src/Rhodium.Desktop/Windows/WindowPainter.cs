using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Views;
using Rhodium.Interface;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Windows;

/// <summary>Draws a window: its shadow, its frame, and what's in it.</summary>
internal static class WindowPainter
{
    private const int TitleSize = 13;

    public static void Draw(IPainter painter, DesktopLook look, DesktopWindow window, bool isFront, bool isCloseDown)
    {
        var area = window.Area;
        var corners = look.WindowCorners;
        painter.DrawShadow(area, isFront ? look.FrontShadow : look.BehindShadow);
        painter.Fill(area.Inset(-1), Corners.All(corners.Top + 1), new Paint(look.WindowEdge));
        painter.Fill(window.Content, corners with { Top = 0 }, look.WindowBody);
        DrawTitleBar(painter, look, window, isFront, isCloseDown);

        var clip = painter.Clip;
        painter.Clip = clip.Intersect(window.Content);
        ViewPainter.Draw(painter, look, window.View, window.Content, isFront);
        painter.Clip = clip;
        if (!window.Grip.IsEmpty)
            DrawGrip(painter, look, window.Grip);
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

    private static void DrawTitleBar(
        IPainter painter, DesktopLook look, DesktopWindow window, bool isFront, bool isCloseDown)
    {
        Rect bar = new(window.Area.X, window.Area.Y, window.Area.Width, DesktopLook.TitleBarHeight);
        painter.Fill(bar, look.WindowCorners with { Bottom = 0 }, isFront ? look.TitleBar : look.TitleBarBehind);

        var button = window.CloseButton;
        var face = isFront ? look.CloseButton : look.WindowButtonBehind;
        painter.Fill(button, Corners.All(button.Width / 2), new Paint(face.Edge));
        painter.Fill(button.Inset(1), Corners.All(button.Width / 2), isCloseDown ? new Paint(face.Paint.Bottom) : face.Paint);

        // Centred on the whole bar, unless that would run into the button.
        var left = window.CloseTarget.Width;
        var room = bar.Width - left - 8;
        var title = TextLines.Break(window.Title, room, TitleSize, TextOverflow.Shorten, painter.Typeface)[0];
        var width = painter.Typeface.Measure(title, TitleSize) + 1;
        var x = bar.X + Math.Clamp((bar.Width - width) / 2, left, Math.Max(left, bar.Width - 8 - width));
        var y = bar.Y + ((bar.Height - 1 - painter.Typeface.LineHeight(TitleSize)) / 2);
        painter.DrawText(
            title, x, y, TitleSize, isBold: true, look.Role(isFront ? ColorRole.Text : ColorRole.DisabledText));
    }
}
