using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;

namespace Rhodium.Desktop.Views;

/// <summary>What stands in for an icon: a plain tile with the first letter of what it's for.</summary>
internal static class Tile
{
    public static void Draw(IPainter painter, DesktopLook look, string name, Rect tile)
    {
        // The proportions are a 42 pixel tile's, with an 8 pixel corner and a 22 pixel letter.
        var corner = tile.Width * 8 / 42;
        painter.Fill(tile, Corners.All(corner), new Paint(look.Standard.Edge));
        painter.Fill(tile.Inset(1), Corners.All(Math.Max(0, corner - 1)), look.Standard.Paint);
        if (name.Length == 0)
            return;

        var size = Math.Max(8, tile.Width * 22 / 42);
        var letter = name[..(char.IsHighSurrogate(name[0]) && name.Length > 1 ? 2 : 1)].ToUpperInvariant();
        painter.DrawText(
            letter,
            tile.X + ((tile.Width - painter.Typeface.Measure(letter, size)) / 2),
            tile.Y + ((tile.Height - painter.Typeface.LineHeight(size)) / 2),
            size,
            isBold: false,
            look.Standard.Text);
    }
}
