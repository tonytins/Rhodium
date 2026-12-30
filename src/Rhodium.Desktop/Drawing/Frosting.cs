using Rhodium.Storage;

namespace Rhodium.Desktop.Drawing;

/// <summary>
/// Blurs what's behind glass. Most frames change nothing there, so each pane's blur is kept, and worked out again only when what's
/// behind it differs.
/// </summary>
/// <remarks>From VentureOS's Glass.</remarks>
internal sealed class Frosting
{
    // Three averages in a row come close to a bell curve.
    private const int Passes = 3;

    // The menu bar, the panel, a drawer or a status panel, and one more for something passing over.
    private const int MostKept = 4;

    private readonly List<Kept> panes = [];
    private int[] scratch = [];

    /// <summary>The blur of part of a frame, row by row. It's only good until the next is asked for.</summary>
    /// <param name="frame">The frame, <paramref name="stride"/> pixels to a row.</param>
    /// <param name="area">The part, all of it in the frame.</param>
    public int[] Of(int[] frame, int stride, Rect area, int reach)
    {
        var index = panes.FindIndex(kept => kept.Area == area && kept.Reach == reach);
        Kept pane;
        if (index >= 0)
        {
            pane = panes[index];
            if (pane.IsStill(frame, stride))
                return pane.Blurred;
        }
        else
        {
            // One that's sliding asks for a new area in every frame, and the same room does for each.
            var room = area.Width * area.Height;
            if (panes.Count == MostKept)
            {
                var spare = panes[0];
                panes.RemoveAt(0);
                pane = spare.Under.Length == room ? new Kept(area, reach, spare.Under, spare.Blurred) : new Kept(area, reach, LargeArray.Of<int>(room), LargeArray.Of<int>(room));
            }
            else
            {
                pane = new Kept(area, reach, LargeArray.Of<int>(room), LargeArray.Of<int>(room));
            }

            panes.Add(pane);
        }

        pane.Read(frame, stride);
        if (scratch.Length < pane.Under.Length)
            scratch = LargeArray.Of<int>(pane.Under.Length);
        pane.Under.AsSpan().CopyTo(pane.Blurred);
        Blur(pane.Blurred, area.Width, area.Height, reach, scratch);
        return pane.Blurred;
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

    private sealed record Kept(Rect Area, int Reach, int[] Under, int[] Blurred)
    {
        public bool IsStill(int[] frame, int stride)
        {
            for (var row = 0; row < Area.Height; row++)
            {
                if (!Row(frame, stride, row).SequenceEqual(Under.AsSpan(row * Area.Width, Area.Width)))
                    return false;
            }

            return true;
        }

        public void Read(int[] frame, int stride)
        {
            for (var row = 0; row < Area.Height; row++)
                Row(frame, stride, row).CopyTo(Under.AsSpan(row * Area.Width));
        }

        private ReadOnlySpan<int> Row(int[] frame, int stride, int row) => frame.AsSpan(((Area.Y + row) * stride) + Area.X, Area.Width);
    }
}
