using Rhodium.Storage;

namespace Rhodium.Desktop.Drawing;

/// <summary>Blurs what's behind glass.</summary>
/// <remarks>From VentureOS's Glass.</remarks>
internal sealed class Frosting
{
    // Three averages in a row come close to a bell curve.
    private const int Passes = 3;

    private int[] scratch = [];

    /// <summary>Blurs part of a frame into an array, row by row, and leaves the frame alone.</summary>
    /// <param name="frame">The frame, <paramref name="stride"/> pixels to a row.</param>
    /// <param name="area">The part, all of it in the frame.</param>
    /// <param name="into">Where it goes, which has room for it.</param>
    public void Blur(int[] frame, int stride, Rect area, int reach, int[] into)
    {
        var room = area.Width * area.Height;
        if (scratch.Length < room)
            scratch = LargeArray.Of<int>(room);
        for (var row = 0; row < area.Height; row++)
            frame.AsSpan(((area.Y + row) * stride) + area.X, area.Width).CopyTo(into.AsSpan(row * area.Width));
        Blur(into, area.Width, area.Height, reach, scratch);
    }

    /// <summary>Blurs pixels in place. Past an edge, the edge's own colour carries on.</summary>
    internal static void Blur(int[] pixels, int width, int height, int reach, int[] scratch)
    {
        for (var pass = 0; pass < Passes; pass++)
        {
            for (var y = 0; y < height; y++)
                Average(pixels, scratch, y * width, 1, width, reach);
            for (var x = 0; x < width; x++)
                Average(scratch, pixels, x, width, height, reach);
        }
    }

    // One line, across or down: each pixel becomes the average of those within reach. The sum slides along, so a longer reach costs
    // no more, and multiplying by a fraction stands in for dividing.
    private static void Average(ReadOnlySpan<int> from, Span<int> into, int start, int step, int count, int reach)
    {
        var size = (2 * reach) + 1;
        var part = ((1 << 16) + size - 1) / size;
        var half = size / 2;
        var (red, green, blue) = (half, half, half);
        for (var offset = -reach; offset <= reach; offset++)
        {
            var pixel = from[start + (Math.Clamp(offset, 0, count - 1) * step)];
            red += (pixel >> 16) & 0xFF;
            green += (pixel >> 8) & 0xFF;
            blue += pixel & 0xFF;
        }

        for (var index = 0; index < count; index++)
        {
            into[start + (index * step)] = (0xFF << 24) | ((red * part >> 16) << 16) | ((green * part >> 16) << 8) | (blue * part >> 16);
            var leaving = from[start + (Math.Max(index - reach, 0) * step)];
            var arriving = from[start + (Math.Min(index + reach + 1, count - 1) * step)];
            red += ((arriving >> 16) & 0xFF) - ((leaving >> 16) & 0xFF);
            green += ((arriving >> 8) & 0xFF) - ((leaving >> 8) & 0xFF);
            blue += (arriving & 0xFF) - (leaving & 0xFF);
        }
    }
}
