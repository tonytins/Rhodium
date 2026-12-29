namespace Rhodium.Storage;

/// <summary>
/// A disk's worth of blocks kept in memory, for the kernel's RAM disk. What it holds is lost when the machine stops.
/// </summary>
/// <remarks>Every request is checked, since a file system's mistake here would otherwise overwrite something else.</remarks>
public sealed class MemoryBlocks
{
    private readonly byte[] storage;

    /// <param name="blockSize">The bytes in a block.</param>
    /// <param name="blockCount">How many blocks there are.</param>
    /// <exception cref="ArgumentOutOfRangeException">Either is zero, or the disk is larger than one array can hold.</exception>
    public MemoryBlocks(ulong blockSize, ulong blockCount)
    {
        ArgumentOutOfRangeException.ThrowIfZero(blockSize);
        ArgumentOutOfRangeException.ThrowIfZero(blockCount);

        // Divided rather than multiplied, so the check itself can't overflow.
        if (blockCount > (ulong)Array.MaxLength / blockSize)
            throw new ArgumentOutOfRangeException(nameof(blockCount), "The disk is larger than one array can hold.");

        BlockSize = blockSize;
        BlockCount = blockCount;
        storage = new byte[blockSize * blockCount];
    }

    /// <summary>The bytes in a block.</summary>
    public ulong BlockSize { get; }

    /// <summary>How many blocks there are.</summary>
    public ulong BlockCount { get; }

    /// <summary>Copies <paramref name="count"/> blocks, starting at <paramref name="first"/>, into <paramref name="data"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The request runs past the end of the disk.</exception>
    /// <exception cref="ArgumentException"><paramref name="data"/> is smaller than the blocks.</exception>
    public void Read(ulong first, ulong count, Span<byte> data) => Blocks(first, count, data.Length).CopyTo(data);

    /// <summary>Replaces <paramref name="count"/> blocks, starting at <paramref name="first"/>, with <paramref name="data"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The request runs past the end of the disk.</exception>
    /// <exception cref="ArgumentException"><paramref name="data"/> is smaller than the blocks.</exception>
    public void Write(ulong first, ulong count, ReadOnlySpan<byte> data)
    {
        var blocks = Blocks(first, count, data.Length);
        data[..blocks.Length].CopyTo(blocks);
    }

    private Span<byte> Blocks(ulong first, ulong count, int available)
    {
        // Compared in blocks, before any multiplying, so a huge number can't wrap around to a valid place.
        if (first > BlockCount || count > BlockCount - first)
            throw new ArgumentOutOfRangeException(nameof(first), "The request runs past the end of the disk.");

        // Both fit in an int, since the whole disk does.
        var length = (int)(count * BlockSize);
        if (available < length)
            throw new ArgumentException("The buffer is smaller than the blocks asked for.", "data");

        return storage.AsSpan((int)(first * BlockSize), length);
    }
}
