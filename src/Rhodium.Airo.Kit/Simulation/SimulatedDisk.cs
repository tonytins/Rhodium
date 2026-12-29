using System.Diagnostics;
using Rhodium.Scripting;

namespace Rhodium.Airo.Simulation;

/// <summary>
/// The disk a simulated system runs from: a folder of its own that stands for <c>/</c>, with a fresh copy of the system's
/// files. It's deleted afterwards, as the real one is at every restart.
/// </summary>
internal sealed class SimulatedDisk : IDisposable
{
    // Before the process ID, so a copy that was left behind can be told from one in use.
    private const string Prefix = "rhodium-airo-";

    private readonly string folder;

    private SimulatedDisk(string folder)
    {
        this.folder = folder;
        Root = new FileRoot(folder);
    }

    /// <summary>What keeps scripts' paths inside it.</summary>
    public FileRoot Root { get; }

    /// <summary>Where the system's files are on this computer.</summary>
    public SystemPaths Paths => new($"{Root.HostFolder.Replace('\\', '/')}/mnt");

    /// <exception cref="IOException">The files couldn't be copied.</exception>
    public static SimulatedDisk Create()
    {
        RemoveLeftovers();
        var folder = Path.Combine(Path.GetTempPath(), $"{Prefix}{Environment.ProcessId}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(folder);
        SimulatedDisk disk = new(folder);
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

    public void Dispose()
    {
        if (Directory.Exists(folder))
            Directory.Delete(folder, recursive: true);
    }

    // A run that was killed, such as with Ctrl+C, never gets to delete its own.
    private static void RemoveLeftovers()
    {
        foreach (var left in Directory.GetDirectories(Path.GetTempPath(), Prefix + "*"))
        {
            var owner = Path.GetFileName(left)[Prefix.Length..].Split('-')[0];
            if (!int.TryParse(owner, out var process) || IsRunning(process))
                continue;

            try
            {
                Directory.Delete(left, recursive: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // It's someone else's, or another airo is deleting it too. Either way this run doesn't need it gone.
            }
        }
    }

    private static bool IsRunning(int id)
    {
        try
        {
            using var process = Process.GetProcessById(id);
            return !process.HasExited;
        }
        catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
        {
            return false;
        }
    }
}
