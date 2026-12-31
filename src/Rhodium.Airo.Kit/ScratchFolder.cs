using System.Diagnostics;

namespace Rhodium.Airo;

/// <summary>A temporary folder that's deleted when it's done with. One that a program left behind when it was stopped goes with the next.</summary>
public sealed class ScratchFolder : IDisposable
{
    // Before the process ID, so a folder that was left behind can be told from one in use.
    private const string Prefix = "rhodium-airo-";

    /// <exception cref="IOException">It couldn't be made.</exception>
    /// <exception cref="UnauthorizedAccessException">It couldn't be made.</exception>
    public ScratchFolder()
    {
        RemoveLeftovers();
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"{Prefix}{Environment.ProcessId}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public void Dispose()
    {
        if (Directory.Exists(Path))
            Directory.Delete(Path, recursive: true);
    }

    // A run that was killed, such as with Ctrl+C, never gets to delete its own.
    private static void RemoveLeftovers()
    {
        foreach (var left in Directory.GetDirectories(System.IO.Path.GetTempPath(), Prefix + "*"))
        {
            var owner = System.IO.Path.GetFileName(left)[Prefix.Length..].Split('-')[0];
            if (!int.TryParse(owner, out var process) || IsRunning(process))
                continue;

            try
            {
                Directory.Delete(left, recursive: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // It's someone else's, or another program is deleting it too. Either way this one doesn't need it gone.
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
