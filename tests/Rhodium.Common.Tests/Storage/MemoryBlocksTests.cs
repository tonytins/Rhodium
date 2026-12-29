using Rhodium.Storage;

namespace Rhodium.Tests.Storage;

public class MemoryBlocksTests
{
    private readonly MemoryBlocks blocks = new(blockSize: 4, blockCount: 3);

    [Fact]
    public void ReadsBackWhatWasWritten()
    {
        blocks.Write(1, 2, [1, 2, 3, 4, 5, 6, 7, 8]);

        var all = new byte[12];
        blocks.Read(0, 3, all);

        Assert.Equal([0, 0, 0, 0, 1, 2, 3, 4, 5, 6, 7, 8], all);
    }

    [Fact]
    public void LeavesTheRestOfALargerBufferAlone()
    {
        blocks.Write(0, 1, [1, 2, 3, 4, 9, 9]);
        byte[] buffer = [7, 7, 7, 7, 7, 7];

        blocks.Read(0, 1, buffer);

        Assert.Equal([1, 2, 3, 4, 7, 7], buffer);
        var next = new byte[4];
        blocks.Read(1, 1, next);
        Assert.Equal([0, 0, 0, 0], next);
    }

    [Theory]
    [InlineData(3, 1)]
    [InlineData(2, 2)]
    [InlineData(4, 0)]
    [InlineData(1, ulong.MaxValue)]
    [InlineData(ulong.MaxValue, 1)]
    [InlineData(1UL << 62, 1)] // Four of these wrap around to 0 bytes.
    public void RefusesARequestPastTheEnd(ulong first, ulong count)
    {
        var buffer = new byte[64];

        Assert.Throws<ArgumentOutOfRangeException>(() => blocks.Read(first, count, buffer));
        Assert.Throws<ArgumentOutOfRangeException>(() => blocks.Write(first, count, buffer));
    }

    [Fact]
    public void RefusesABufferThatsTooSmall()
    {
        var buffer = new byte[7];

        Assert.Throws<ArgumentException>(() => blocks.Read(0, 2, buffer));
        Assert.Throws<ArgumentException>(() => blocks.Write(0, 2, buffer));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(512, 0)]
    [InlineData(512, 1UL << 55)] // Multiplied, this wraps around to 0 bytes.
    public void RefusesASizeThatCantBe(ulong blockSize, ulong blockCount) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new MemoryBlocks(blockSize, blockCount));
}
