using Rhodium.Scripting;

namespace Rhodium.Airo.Simulation;

/// <summary>
/// The disk a simulated system runs from: a folder of its own that stands for <c>/</c>, with a fresh copy of the system's
/// files. It's deleted afterwards, as the real one is at every restart.
/// </summary>
internal sealed class SimulatedDisk : IDisposable
{
    private readonly ScratchFolder folder = new();

    private SimulatedDisk() => Root = new FileRoot(folder.Path);

    /// <summary>What keeps scripts' paths inside it.</summary>
    public FileRoot Root { get; }

    /// <summary>Where the system's files are on this computer.</summary>
    public SystemPaths Paths => new($"{Root.HostFolder.Replace('\\', '/')}/mnt");

    /// <exception cref="IOException">The files couldn't be copied.</exception>
    public static SimulatedDisk Create()
    {
        SimulatedDisk disk = new();
        try
        {
            FolderCopy.Copy(Path.Combine(AppContext.BaseDirectory, "rootfs", "system"), disk.Paths.System);
            Directory.CreateDirectory(disk.Paths.User);
            return disk;
        }
        catch
        {
            disk.Dispose();
            throw;
        }
    }

    public void Dispose() => folder.Dispose();
}
