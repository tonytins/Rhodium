using System.Buffers.Binary;
using Rhodium.Desktop.Drawing;

namespace Rhodium.Tests.Drawing;

public sealed class PictureTests
{
    private static byte[] Header(uint width, uint height)
    {
        var file = new byte[24];
        ((byte[])[0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A, 0, 0, 0, 13]).CopyTo(file, 0);
        "IHDR"u8.CopyTo(file.AsSpan(12));
        BinaryPrimitives.WriteUInt32BigEndian(file.AsSpan(16), width);
        BinaryPrimitives.WriteUInt32BigEndian(file.AsSpan(20), height);
        return file;
    }

    [Fact]
    public void ReadsTheSizeOfAPng() => Assert.Equal((48, 32), Picture.PngSize(Header(48, 32), out _));

    [Theory]
    [InlineData(0, 1)]
    [InlineData(4097, 1)]
    [InlineData(4096, 4096)]
    [InlineData(uint.MaxValue, uint.MaxValue)]
    public void TurnsAwayASizeThatWouldTakeTooMuch(uint width, uint height)
    {
        Assert.Null(Picture.PngSize(Header(width, height), out var problem));
        Assert.Contains($"{width} by {height}", problem, StringComparison.Ordinal);
    }

    [Fact]
    public void TurnsAwayWhatIsntAPng()
    {
        Assert.Null(Picture.PngSize("GIF89a, and then some more of it"u8, out var problem));
        Assert.Equal("it isn't a PNG", problem);
        Assert.Null(Picture.PngSize(Header(1, 1).AsSpan(0, 23), out _));
    }

    [Fact]
    public void MakingItSmallerAveragesAndIgnoresTheColourOfClearPixels()
    {
        Picture picture = new(2, 1, [unchecked((int)0xFF204060), 0x00FFFFFF]);

        var pixel = picture.At(1, 1).Pixels[0];

        Assert.Equal(0x204060, pixel & 0xFFFFFF);
        Assert.Equal(128, (pixel >> 24) & 0xFF);
    }

    [Theory]
    [InlineData(100, 50, 48, 24)]
    [InlineData(1, 400, 1, 48)]
    [InlineData(10, 10, 48, 48)]
    public void KeepsItsShape(int width, int height, int fittingWidth, int fittingHeight) =>
        Assert.Equal((fittingWidth, fittingHeight), new Picture(width, height, new int[width * height]).Fitting(48, 48));
}
