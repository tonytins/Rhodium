using System.Buffers.Binary;
using Rhodium.Desktop.Drawing;

namespace Rhodium.Tests.Drawing;

/// <summary>Reads back what's written, by the format's own rules at https://qoiformat.org.</summary>
public sealed class QoiWriterTests
{
    private const int Black = unchecked((int)0xFF000000);

    private static (int Width, int Height, int[] Pixels) Read(byte[] file)
    {
        Assert.Equal("qoif"u8, file.AsSpan(0, 4));
        var (width, height) = (BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(4)), BinaryPrimitives.ReadInt32BigEndian(file.AsSpan(8)));
        Assert.Equal(3, file[12]);
        var pixels = new int[width * height];
        var seen = new int[64];
        var (red, green, blue) = ((byte)0, (byte)0, (byte)0);
        var at = 14;
        for (var index = 0; index < pixels.Length;)
        {
            var code = file[at++];
            var run = 1;
            if (code == 0xFE)
            {
                (red, green, blue) = (file[at++], file[at++], file[at++]);
            }
            else if (code >> 6 == 0)
            {
                Assert.NotEqual(0, seen[code]);
                (red, green, blue) = ((byte)(seen[code] >> 16), (byte)(seen[code] >> 8), (byte)seen[code]);
            }
            else if (code >> 6 == 1)
            {
                (red, green, blue) = ((byte)(red + ((code >> 4) & 3) - 2), (byte)(green + ((code >> 2) & 3) - 2), (byte)(blue + (code & 3) - 2));
            }
            else if (code >> 6 == 2)
            {
                var step = (code & 63) - 32;
                var others = file[at++];
                (red, green, blue) = ((byte)(red + step + (others >> 4) - 8), (byte)(green + step), (byte)(blue + step + (others & 15) - 8));
            }
            else
            {
                run = (code & 63) + 1;
                Assert.InRange(run, 1, 62);
            }

            var pixel = Black | (red << 16) | (green << 8) | blue;
            seen[((red * 3) + (green * 5) + (blue * 7) + (255 * 11)) % 64] = pixel;
            pixels.AsSpan(index, run).Fill(pixel);
            index += run;
        }

        Assert.Equal([0, 0, 0, 0, 0, 0, 0, 1], file[at..]);
        return (width, height, pixels);
    }

    // Noise, small steps, runs past the longest there can be, and colours that come back.
    [Theory]
    [InlineData(0xFFFFFF)]
    [InlineData(0x030303)]
    [InlineData(0x1F1F1F)]
    [InlineData(0x000001)]
    [InlineData(0)]
    public void EveryKindOfPixelComesBack(int mask)
    {
        Random random = new(4);
        var pixels = new int[90 * 40];
        for (var index = 0; index < pixels.Length; index++)
            pixels[index] = index % 7 == 0 || index % 400 > 200 ? pixels[Math.Max(0, index - 1)] : Black | (0x808080 ^ (random.Next() & mask));
        var (width, height, read) = Read(Write(pixels, 90, new Rect(0, 0, 90, 40)));
        Assert.Equal((90, 40), (width, height));
        Assert.Equal(pixels.Select(pixel => pixel | Black), read);
    }

    [Fact]
    public void OnlyTheAreaIsWritten()
    {
        var pixels = Enumerable.Range(0, 50).Select(index => Black | index).ToArray();
        var (width, height, read) = Read(Write(pixels, 10, new Rect(3, 2, 4, 2)));
        Assert.Equal((4, 2), (width, height));
        Assert.Equal([23, 24, 25, 26, 33, 34, 35, 36], read.Select(pixel => pixel & 0xFFFFFF));
    }

    private static byte[] Write(int[] pixels, int stride, Rect area)
    {
        // Used again for every picture, so what was there before mustn't show.
        var file = Enumerable.Repeat((byte)0xAA, QoiWriter.MostBytes(area.Width, area.Height)).ToArray();
        return file[..QoiWriter.Write(pixels, stride, area, file)];
    }
}
