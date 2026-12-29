using Cosmos.Kernel.System.FileSystem;
using Cosmos.Kernel.System.FileSystem.Fat;
using Rhodium.Storage;

namespace Rhodium.Kernel.Storage;

/// <summary>The disk the system runs from: 32 MiB of memory, formatted at every boot, so nothing on it survives one.</summary>
internal static class SystemDisk
{
    private const string FileSystemName = "ramfat";
    private const ulong BlockSize = 512;
    private const ulong BlockCount = 65536;

    /// <summary>Formats the disk, mounts it, and makes the user's folder.</summary>
    /// <returns>Why it couldn't, or <see langword="null"/> when it's ready.</returns>
    public static string? Mount(SystemPaths paths)
    {
        FatFileSystemType fat = new(new RamDisk(new MemoryBlocks(BlockSize, BlockCount)));
        if (!VfsManager.RegisterFileSystem(FileSystemName, fat))
            return "The file system couldn't be registered.";
        if (!VfsManager.TryFormat(FileSystemName, "", new FatFormatOptions { Type = FatType.Fat16 }))
            return "The disk couldn't be formatted.";
        if (!VfsManager.TryMount(FileSystemName, "", MountFlags.None, paths.Root, out _))
            return $"The disk couldn't be mounted at {paths.Root}.";

        Directory.CreateDirectory(paths.User);
        return null;
    }
}
