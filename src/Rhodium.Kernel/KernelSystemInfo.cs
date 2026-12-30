using Cosmos.Kernel.System.FileSystem;
using Rhodium.Kernel.Network;
using Rhodium.Processes;
using Rhodium.Scripting;
using Rhodium.Shell;
using Rhodium.Time;

namespace Rhodium.Kernel;

/// <summary>What Cosmos reports about the machine, for Lua. Each property reads the value as it is now.</summary>
internal sealed class KernelSystemInfo(SystemPaths paths) : ISystemInfo
{
    private readonly NetworkTools tools = new();

    public SystemVersion Version => RhodiumKernel.Version;

    public string CosmosVersion => Sys.Kernel.VersionString;

    // Each kernel is built for one kind, so the build knows.
    public string? Processor =>
#if ARCH_ARM64
        "ARM64";
#else
        "x64";
#endif

    public string? SystemDirectory => paths.System;

    /// <summary>The apps' processes, on a clock that only goes forward.</summary>
    public Supervisor Processes { get; } = new(() => Stopwatch.GetElapsedTime(0));

    /// <summary>The hardware clock. Its offset isn't kept, since the disk doesn't outlast a restart.</summary>
    public WallClock WallClock { get; } = new(() => DateTime.UtcNow);

    /// <summary>None: the disk is all there is.</summary>
    public FileRoot? Root => null;

    public NetworkInfo? Network => SystemNetwork.Describe();

    public INetworkTools? NetworkTools => Network is null ? null : tools;

    public TimeSpan? Uptime => Stopwatch.Frequency > 0 ? Stopwatch.GetElapsedTime(0) : null;

    public MemoryInfo? Memory
    {
        get
        {
            var pageSize = MemoryDiagnostics.PageSizeBytes;
            var total = MemoryDiagnostics.TotalPages;
            var free = MemoryDiagnostics.FreePages;
            if (pageSize == 0 || total > ulong.MaxValue / pageSize || free > total)
                return null;

            return new MemoryInfo(free * pageSize, total * pageSize);
        }
    }

    Supervisor? ISystemInfo.Processes => Processes;

    WallClock? ISystemInfo.WallClock => WallClock;

    public SpaceInfo? Space(string path)
    {
        // The mount nearest above the path is the one it's on.
        string? mountPoint = null;
        foreach (var mount in VfsManager.Mounts)
        {
            if (ShellPaths.IsWithin(path, mount.MountPoint)
                && (mountPoint is null || mount.MountPoint.Length > mountPoint.Length))
                mountPoint = mount.MountPoint;
        }

        if (mountPoint is null || !VfsManager.TryStatFs(mountPoint, out var stats))
            return null;

        var blockSize = stats.BlockSize;
        if (blockSize == 0 || stats.Blocks > ulong.MaxValue / blockSize || stats.AvailableBlocks > stats.Blocks)
            return null;

        return new SpaceInfo(stats.AvailableBlocks * blockSize, stats.Blocks * blockSize);
    }
}
