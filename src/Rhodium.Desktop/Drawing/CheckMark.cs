using Rhodium.Interface;

namespace Rhodium.Desktop.Drawing;

/// <summary>The mark beside what's on or chosen. It's drawn, since the font has no letter for it.</summary>
internal static class CheckMark
{
    public const int Width = 9;
    public const int Height = 9;

    /// <summary>Draws it from the top left corner of a square it fits in.</summary>
    public static void Draw(IPainter painter, int x, int y, Color color)
    {
        // Each column is 2 tall: down to the right, then up.
        for (var column = 0; column < Width; column++)
        {
            var row = column < 3 ? 4 + column : 9 - column;
            painter.Fill(new Rect(x + column, y + row, 1, 2), Corners.Square, new Paint(color));
        }
    }
}
