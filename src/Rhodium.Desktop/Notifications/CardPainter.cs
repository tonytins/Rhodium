using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Views;
using Rhodium.Interface;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Notifications;

/// <summary>Draws a notification as a card, the same on its own and in the history.</summary>
internal static class CardPainter
{
    public const int Width = 280;

    private const int TextSize = 13;
    private const int SmallSize = 11;
    private const int MostLines = 3;
    private const int IconSize = 28;
    private const int Side = 10;
    private const int Ends = 9;
    private const int IconGap = 9;
    private const int TextRoom = Width - (Side * 2) - IconSize - IconGap;

    /// <summary>How tall one is, which depends on how much it says.</summary>
    /// <param name="hasMore">Whether there's a line under it about the others from its app.</param>
    public static int HeightOf(Notification notification, bool hasMore, ITypeface typeface)
    {
        var words = typeface.LineHeight(TextSize) * (1 + Lines(notification.Text, typeface).Count);
        return (Ends * 2) + Math.Max(IconSize, words + (hasMore ? typeface.LineHeight(SmallSize) + 2 : 0));
    }

    /// <param name="when">The time, in words.</param>
    /// <param name="more">What it says about the others from its app, or <see langword="null"/> for nothing.</param>
    public static void Draw(IPainter painter, DesktopLook look, Rect area, Notification notification, string when, string? more, bool isDown)
    {
        DrawFace(painter, look, area);
        if (isDown)
            painter.Fill(area.Inset(1), look.CardCorners.Inset(1), new Paint(look.InsetShade));

        Rect icon = new(area.X + Side, area.Y + Ends, IconSize, IconSize);
        if (notification.Icon is { } picture)
            painter.DrawPicture(picture, icon);
        else
            Tile.Draw(painter, look, notification.App, icon);

        var typeface = painter.Typeface;
        var (x, y) = (icon.Right + IconGap, area.Y + Ends);
        var whenWidth = when.Length == 0 ? 0 : typeface.Measure(when, SmallSize);
        painter.DrawText(
            when, x + TextRoom - whenWidth, y + typeface.LineHeight(TextSize) - typeface.LineHeight(SmallSize) - 1, SmallSize, isBold: false,
            look.Role(ColorRole.SecondaryText));
        var name = TextLines.Break(notification.App, TextRoom - whenWidth - 9, TextSize, TextOverflow.Shorten, typeface)[0];
        painter.DrawText(name, x, y, TextSize, isBold: true, look.Role(ColorRole.Text));
        foreach (var line in Lines(notification.Text, typeface))
        {
            y += typeface.LineHeight(TextSize);
            painter.DrawText(line, x, y, TextSize, isBold: false, look.Role(ColorRole.Text));
        }

        if (more is not null)
            painter.DrawText(more, x, y + typeface.LineHeight(TextSize) + 2, SmallSize, isBold: false, look.Role(ColorRole.SecondaryText));
    }

    /// <summary>A card with nothing on it, such as the edge of one that's under another.</summary>
    public static void DrawFace(IPainter painter, DesktopLook look, Rect area)
    {
        painter.Fill(area, look.CardCorners, new Paint(look.CardEdge));
        painter.Fill(area.Inset(1), look.CardCorners.Inset(1), new Paint(look.Card));
    }

    // The last line says that there was more.
    private static IReadOnlyList<string> Lines(string text, ITypeface typeface)
    {
        var lines = TextLines.Break(text, TextRoom, TextSize, TextOverflow.Wrap, typeface);
        return lines.Count <= MostLines
            ? lines
            : [.. lines.Take(MostLines - 1), TextLines.Break(lines[MostLines - 1] + "…", TextRoom, TextSize, TextOverflow.Shorten, typeface)[0]];
    }
}
