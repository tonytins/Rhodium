namespace Rhodium.Scripting;

/// <summary>
/// What the kernel tells Lua scripts about the system, through the <c>foundation</c> table.
/// </summary>
/// <remarks>
/// The kernel implements this with Cosmos; tests use a fake. Values the kernel can't read reliably are
/// <see langword="null"/>, and scripts show them as unknown.
/// </remarks>
public interface ISystemInfo
{
    /// <summary>The OS name, such as <c>Rhodium</c>.</summary>
    string Name { get; }

    /// <summary>The version, such as <c>0.1.7</c>.</summary>
    string Version { get; }

    /// <summary>The build number derived from the commit.</summary>
    uint BuildNumber { get; }

    /// <summary>The commit the kernel was built from.</summary>
    string Commit { get; }

    /// <summary>The Cosmos version the kernel runs on.</summary>
    string CosmosVersion { get; }

    /// <summary>The time since the CPU started counting, or <see langword="null"/> if unknown.</summary>
    TimeSpan? Uptime { get; }

    /// <summary>The free and total memory, or <see langword="null"/> if unknown.</summary>
    MemoryInfo? Memory { get; }

    /// <summary>The primary network adapter, or <see langword="null"/> when there's none.</summary>
    NetworkInfo? Network { get; }

    /// <summary>
    /// The system's own folder, such as <c>/mnt/system</c>, which <c>foundation.files</c> won't change, or
    /// <see langword="null"/> for none.
    /// </summary>
    /// <remarks>It's rebuilt from the kernel at every boot, so changes there wouldn't last anyway.</remarks>
    string? SystemDirectory { get; }

    /// <summary>
    /// The free and total space where <paramref name="path"/> is stored, or <see langword="null"/> if unknown.
    /// </summary>
    /// <param name="path">A full path.</param>
    SpaceInfo? Space(string path);

    /// <summary>
    /// Resolving names and pinging, which <c>foundation.resolve</c> and <c>foundation.ping</c> use, or
    /// <see langword="null"/> without a network adapter.
    /// </summary>
    INetworkTools? NetworkTools { get; }

    /// <summary>
    /// The clock, which <c>foundation.time</c> reads and <c>foundation.setUtcOffset</c> changes, or
    /// <see langword="null"/> on a system without one.
    /// </summary>
    Time.WallClock? WallClock { get; }

    /// <summary>
    /// The folder that stands for Rhodium's <c>/</c> when it runs inside another system, as in Roundhouse, which
    /// scripts' paths are kept within; <see langword="null"/> in the kernel, whose disk is the whole world.
    /// </summary>
    FileRoot? Root { get; }

    /// <summary>
    /// The apps' processes, which <c>foundation.processes</c> lists and <c>foundation.kill</c> ends, or
    /// <see langword="null"/> on a system without apps. The system's app manager runs its apps through it.
    /// </summary>
    Processes.Supervisor? Processes { get; }
}

/// <summary>Free and total space on a file system, in bytes.</summary>
public sealed record SpaceInfo(ulong FreeBytes, ulong TotalBytes);

/// <summary>Free and total memory, in bytes.</summary>
public sealed record MemoryInfo(ulong FreeBytes, ulong TotalBytes);

/// <summary>
/// The primary network adapter. The address, subnet mask, and gateway are <see langword="null"/> until IPv4 is
/// configured, and the DNS server until DHCP gives one.
/// </summary>
public sealed record NetworkInfo(
    string Device,
    string MacAddress,
    bool LinkUp,
    bool Ready,
    string? Address,
    string? SubnetMask,
    string? Gateway,
    string? DnsServer = null);
