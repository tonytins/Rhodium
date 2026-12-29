using Cosmos.Kernel.HAL.Devices.Storage;
using Rhodium.Storage;

namespace Rhodium.Kernel.Storage;

/// <summary>Memory as a disk Cosmos can put a file system on. <see cref="MemoryBlocks"/> checks every request.</summary>
internal sealed class RamDisk(MemoryBlocks blocks) : IBlockDevice
{
    public string Name => "RAM disk";

    public ulong BlockSize => blocks.BlockSize;

    public ulong BlockCount => blocks.BlockCount;

    public void ReadBlock(ulong blockNo, ulong blockCount, Span<byte> data) => blocks.Read(blockNo, blockCount, data);

    public void WriteBlock(ulong blockNo, ulong blockCount, ReadOnlySpan<byte> data) =>
        blocks.Write(blockNo, blockCount, data);

    /// <summary>Does nothing, since a write is already where it's going.</summary>
    public void Flush()
    {
    }
}
