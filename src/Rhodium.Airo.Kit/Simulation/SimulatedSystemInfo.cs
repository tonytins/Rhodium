using System.Diagnostics;
using Rhodium.Processes;
using Rhodium.Scripting;
using Rhodium.Time;

namespace Rhodium.Airo.Simulation;

/// <summary>
/// What a simulated system tells Lua about itself. What would describe this computer rather than a machine running Rhodium
/// is left out, as the kernel leaves out what it can't read.
/// </summary>
internal sealed class SimulatedSystemInfo(SystemVersion version, FileRoot root) : ISystemInfo
{
    private readonly long started = Stopwatch.GetTimestamp();

    public SystemVersion Version => version;

    public string CosmosVersion => "none (airo)";

    public string? Processor => null;

    public TimeSpan? Uptime => Stopwatch.GetElapsedTime(started);

    public MemoryInfo? Memory => null;

    public NetworkInfo? Network => null;

    public INetworkTools? NetworkTools => null;

    public string? SystemDirectory => new SystemPaths("/mnt").System;

    public WallClock? WallClock { get; } = new(() => DateTime.UtcNow);

    public FileRoot? Root => root;

    public Supervisor Processes { get; } = new(() => Stopwatch.GetElapsedTime(0));

    Supervisor? ISystemInfo.Processes => Processes;

    public SpaceInfo? Space(string path) => null;
}
