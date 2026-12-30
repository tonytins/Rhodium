using System.Buffers.Binary;

namespace Rhodium.Desktop.Drawing;

/// <summary>
/// Writes a picture as QOI, the "Quite OK Image Format" of https://qoiformat.org: small for flat colours, and one quick pass over
/// the pixels. It's for screens, so every pixel is opaque.
/// </summary>
internal static class QoiWriter
{
    private const int HeaderSize = 14;
    private const int LongestRun = 62;

    private static ReadOnlySpan<byte> End => [0, 0, 0, 0, 0, 0, 0, 1];

    /// <summary>The longest a file of that size can be, since no pixel takes more than four bytes.</summary>
    public static int MostBytes(int width, int height) => HeaderSize + (width * height * 4) + End.Length;

    /// <param name="pixels">Each 0xAARRGGBB, row by row.</param>
    /// <param name="stride">How many pixels are in a row of them.</param>
    /// <param name="area">What to write of them, all of which has to be there.</param>
    /// <param name="file">Where to write it, with room for <see cref="MostBytes"/>.</param>
    /// <returns>How many bytes it took.</returns>
    public static int Write(ReadOnlySpan<int> pixels, int stride, Rect area, Span<byte> file)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(area.Width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(area.Height, 1);

        "qoif"u8.CopyTo(file);
        BinaryPrimitives.WriteInt32BigEndian(file[4..], area.Width);
        BinaryPrimitives.WriteInt32BigEndian(file[8..], area.Height);
        file[12] = 3; // Red, green, and blue.
        var at = HeaderSize;

        // Colours seen before, each at a place worked out from the colour, so both sides keep the same ones. Clear black is what the
        // format starts with, and no opaque pixel is that.
        Span<int> seen = stackalloc int[64];
        seen.Clear();
        var before = unchecked((int)0xFF000000);
        var run = 0;
        for (var y = area.Y; y < area.Bottom; y++)
        {
            foreach (var raw in pixels.Slice((y * stride) + area.X, area.Width))
            {
                var pixel = raw | unchecked((int)0xFF000000);
                if (pixel == before)
                {
                    if (++run == LongestRun)
                        EndRun(file, ref at, ref run);
                    continue;
                }

                EndRun(file, ref at, ref run);
                var (red, green, blue) = ((byte)(pixel >> 16), (byte)(pixel >> 8), (byte)pixel);
                var place = ((red * 3) + (green * 5) + (blue * 7) + (255 * 11)) % 64;
                if (seen[place] == pixel)
                {
                    file[at++] = (byte)place;
                }
                else
                {
                    seen[place] = pixel;
                    WriteColor(file, ref at, before, red, green, blue);
                }

                before = pixel;
            }
        }

        EndRun(file, ref at, ref run);
        End.CopyTo(file[at..]);
        return at + End.Length;
    }

    private static void EndRun(Span<byte> file, ref int at, ref int run)
    {
        if (run == 0)
            return;
        file[at++] = (byte)(0xC0 | (run - 1));
        run = 0;
    }

    // As a small step from the last colour when it is one, and in full when it isn't.
    private static void WriteColor(Span<byte> file, ref int at, int before, byte red, byte green, byte blue)
    {
        var redStep = (sbyte)(red - (byte)(before >> 16));
        var greenStep = (sbyte)(green - (byte)(before >> 8));
        var blueStep = (sbyte)(blue - (byte)before);
        var (redOver, blueOver) = (redStep - greenStep, blueStep - greenStep);
        if (redStep is >= -2 and <= 1 && greenStep is >= -2 and <= 1 && blueStep is >= -2 and <= 1)
        {
            file[at++] = (byte)(0x40 | ((redStep + 2) << 4) | ((greenStep + 2) << 2) | (blueStep + 2));
        }
        else if (greenStep is >= -32 and <= 31 && redOver is >= -8 and <= 7 && blueOver is >= -8 and <= 7)
        {
            file[at++] = (byte)(0x80 | (greenStep + 32));
            file[at++] = (byte)(((redOver + 8) << 4) | (blueOver + 8));
        }
        else
        {
            file[at++] = 0xFE;
            file[at++] = red;
            file[at++] = green;
            file[at++] = blue;
        }
    }
}
