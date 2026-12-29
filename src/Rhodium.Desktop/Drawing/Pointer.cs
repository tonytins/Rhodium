namespace Rhodium.Desktop.Drawing;

/// <summary>
/// The mouse pointer. It's drawn into a finished frame over a saved copy of what was there, so moving it doesn't mean
/// drawing the desktop again.
/// </summary>
/// <remarks>Its shape comes from VentureOS's Pointer.</remarks>
public sealed class Pointer(int[] pixels, int width, int height)
{
    // '#' is the black edge and '.' the white inside, row by row from the tip.
    private static readonly string[] Shape =
    [
        "#",
        "##",
        "#.#",
        "#..#",
        "#...#",
        "#....#",
        "#.....#",
        "#......#",
        "#.......#",
        "#........#",
        "#.....#####",
        "#..#..#",
        "#.# #..#",
        "##  #..#",
        "#    #..#",
        "     #..#",
        "      ##",
    ];

    private const int ShapeWidth = 11;
    private readonly int[] saved = new int[ShapeWidth * Shape.Length];
    private Rect? shown;

    /// <summary>Takes it off the frame, putting back what was under it.</summary>
    public void Hide()
    {
        if (shown is not { } area)
            return;

        for (var row = 0; row < area.Height; row++)
            saved.AsSpan(row * ShapeWidth, area.Width).CopyTo(pixels.AsSpan(((area.Y + row) * width) + area.X));
        shown = null;
    }

    /// <summary>Forgets where it was, once a new frame has been drawn over it.</summary>
    public void Forget() => shown = null;

    /// <summary>Puts it on the frame with its tip at a point, which is kept on the screen.</summary>
    public void Show(int x, int y)
    {
        Hide();
        x = Math.Clamp(x, 0, width - 1);
        y = Math.Clamp(y, 0, height - 1);
        var area = new Rect(x, y, ShapeWidth, Shape.Length).Intersect(new Rect(0, 0, width, height));
        for (var row = 0; row < area.Height; row++)
        {
            var line = pixels.AsSpan(((area.Y + row) * width) + area.X, area.Width);
            line.CopyTo(saved.AsSpan(row * ShapeWidth));
            var marks = Shape[row];
            for (var column = 0; column < Math.Min(marks.Length, area.Width); column++)
            {
                if (marks[column] != ' ')
                    line[column] = marks[column] == '#' ? unchecked((int)0xFF000000) : -1;
            }
        }

        shown = area;
    }
}
