using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Interface;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Views;

/// <summary>Draws an interface. It changes nothing about it.</summary>
internal static class ViewPainter
{
    /// <summary>Draws everything in a view.</summary>
    /// <param name="area">Where the window's content is on the screen.</param>
    /// <param name="isFront">Whether it's in the window in front, which is the only one with a button that answers.</param>
    public static void Draw(IPainter painter, DesktopLook look, InterfaceView view, Rect area, bool isFront)
    {
        var clip = painter.Clip;
        foreach (var element in view.Document.Elements)
        {
            if (!view.IsShown(element))
                continue;

            painter.Clip = clip.Intersect(view.PartOf(element).Offset(area.X, area.Y));
            var place = view.AreaOf(element).Offset(area.X, area.Y);

            // Most of a long page is out of sight. A focus ring goes a little past what it's around.
            if ((place.Y - 3 >= painter.Clip.Bottom || place.Bottom + 3 <= painter.Clip.Y) && element is not TextElement { Height: not null })
                continue;
            var own = look.For((element as LabelledElement)?.Style);
            if (element is TextElement text)
                DrawText(painter, own, text, view.TextOf(text), place);
            else if (element is ButtonElement button)
                DrawButton(painter, own, view, button, place, isFront);
            else if (element is StackElement { Kind: StackKind.Box })
                DrawBox(painter, look, place);
            else if (view.ControlOf(element) is { } control)
                new ControlPainter(painter, own, view, (area.X, area.Y), isFront).Draw(control);
        }

        painter.Clip = clip;
    }

    private static void DrawText(IPainter painter, DesktopLook look, TextElement element, string text, Rect area)
    {
        var style = element.Style;
        var inside = area;
        if (element.IsFormatted)
        {
            DrawInset(painter, look, style, area);
            inside = area.Inset(InterfaceLayout.FormattedPadding, 1);
        }

        var typeface = DesktopLook.Font(style, painter.Typeface);
        var size = DesktopLook.Size(style?.FontSize);
        var isBold = style?.IsBold == true;
        var color = look.Text(style) ?? look.Role(ColorRole.Text);
        var lineHeight = typeface.LineHeight(size);
        var lines = TextLines.Break(text, inside.Width, size, element.Overflow, typeface);
        var y = element.IsFormatted ? inside.Y + ((inside.Height - (lines.Count * lineHeight)) / 2) : inside.Y;
        foreach (var line in lines)
        {
            var spare = inside.Width - typeface.Measure(line, size) - (isBold ? 1 : 0);
            var x = inside.X + element.Alignment switch
            {
                TextAlignment.Center => spare / 2,
                TextAlignment.Right => spare,
                _ => 0,
            };
            painter.DrawText(line, x, y, size, isBold, color, typeface);
            y += lineHeight;
        }
    }

    internal static void DrawBox(IPainter painter, DesktopLook look, Rect area)
    {
        painter.Fill(area, look.ControlCorners, new Paint(look.BoxEdge));
        painter.Fill(area.Inset(1), look.ControlCorners.Inset(1), new Paint(look.Box));
    }

    // What holds a value looks sunk in, with a shade along its top.
    private static void DrawInset(IPainter painter, DesktopLook look, InterfaceStyle? style, Rect area)
    {
        var corners = look.ReadoutCorners;
        var background = look.Background(style) ?? look.Role(ColorRole.InputBackground);
        painter.Fill(area, corners, new Paint(look.Border(style) ?? look.Role(ColorRole.Border)));
        painter.Fill(area.Inset(1), corners.Inset(1), new Paint(background) { FirstRow = look.InsetShade });
    }

    private static void DrawButton(
        IPainter painter, DesktopLook look, InterfaceView view, ButtonElement button, Rect area, bool isFront)
    {
        var corners = look.ControlCorners;
        var isDisabled = view.IsDisabled(button);
        if (isFront && view.IsFocusSeen(view.ControlOf(button)!))
        {
            // A gap between the two, so the ring shows around a button that's the accent already.
            painter.Fill(area.Inset(-3), corners.Outset(3), new Paint(look.Accent.Middle));
            painter.Fill(area.Inset(-1), corners.Outset(1), new Paint(look.Role(ColorRole.Panel)));
        }
        else if (!isDisabled)
        {
            painter.Fill(area.Offset(0, 1), corners, new Paint(look.Lip));
        }

        var face = FaceOf(look, view, button, isFront);
        DrawKey(painter, corners, area, face, button.Joins, view.IsDown(button));

        if (button.Symbol is { } symbol)
        {
            const int Across = Symbols.Size;
            painter.DrawMask(
                Symbols.Get(symbol), area.X + ((area.Width - Across) / 2), area.Y + ((area.Height - Across) / 2), face.Text);
            return;
        }

        DrawLabel(
            painter, area, view.TextOf(button), DesktopLook.Font(button.Style, painter.Typeface), DesktopLook.Size(button.Style?.FontSize), face.Text);
    }

    /// <summary>Draws what a button says in the middle of it, shortened if it has to be.</summary>
    internal static void DrawLabel(IPainter painter, Rect area, string text, ITypeface typeface, int size, Color color)
    {
        var label = TextLines.Break(text, area.Width - 8, size, TextOverflow.Shorten, typeface)[0];
        var width = typeface.Measure(label, size) + 1;

        // Squeezed to less than the mark for what's missing, it would only be drawn over its neighbours.
        if (width > area.Width)
            return;
        var x = area.X + ((area.Width - width) / 2);
        var y = area.Y + ((area.Height - typeface.LineHeight(size)) / 2);
        painter.DrawText(label, x, y, size, isBold: true, color, typeface);
    }

    /// <summary>Draws a button with nothing on it, square where it joins another.</summary>
    internal static void DrawKey(IPainter painter, Corners corners, Rect area, Face face, (bool Left, bool Right) joins, bool isDown)
    {
        painter.Fill(area, corners, new Paint(face.Edge));
        painter.Fill(area.Inset(1), corners.Inset(1), isDown ? Pushed(face.Paint) : face.Paint);
        SquareJoins(painter, joins, area, face, isDown);
    }

    // Where it joins another, its corners are filled in, so the two share a straight edge.
    private static void SquareJoins(IPainter painter, (bool Left, bool Right) joins, Rect area, Face face, bool isDown)
    {
        const int Corner = 5;
        var clip = painter.Clip;
        foreach (var end in (ReadOnlySpan<Rect>)
            [
                joins.Left ? area with { Width = Corner } : default,
                joins.Right ? area with { X = area.Right - Corner, Width = Corner } : default,
            ])
        {
            painter.Clip = clip.Intersect(end);
            if (end.IsEmpty)
                continue;
            painter.Fill(area, Corners.Square, new Paint(face.Edge));
            painter.Fill(area.Inset(1), Corners.Square, isDown ? Pushed(face.Paint) : face.Paint);
        }

        painter.Clip = clip;
    }

    private static Face FaceOf(DesktopLook look, InterfaceView view, ButtonElement button, bool isFront)
    {
        if (view.IsDisabled(button))
            return look.Disabled;
        if (view.IsChecked(button))
            return look.Checked;

        var standard = button.Tone == ButtonTone.Alternate ? look.Alternate : look.Standard;
        var isAccent = button.IsDefault || button.Style?.BackgroundColor?.Role == ColorRole.Accent;
        if (isAccent)
            return isFront ? look.AccentFace : standard;

        var face = standard with { Text = look.Text(button.Style) ?? standard.Text };
        return look.Background(button.Style) is { } background
            ? face with { Paint = new Paint(background), Edge = look.Border(button.Style) ?? face.Edge }
            : face;
    }

    // Darker, with the light gone from its top edge, as if it had sunk into the window.
    private static Paint Pushed(Paint paint)
    {
        var shade = Color.Black with { Alpha = 38 };
        return new Paint(Paint.Over(paint.Top, shade), Paint.Over(paint.Middle, shade), Paint.Over(paint.Bottom, shade))
        {
            FirstRow = shade,
        };
    }
}
