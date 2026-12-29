using Rhodium.Kernel.Storage;
using Rhodium.Scripting;
using Rhodium.Shell;
using Rhodium.Startup;

namespace Rhodium.Kernel;

/// <summary>The kernel's entry point: runs the boot steps, then the command shell.</summary>
public sealed class RhodiumKernel : Sys.Kernel, IShellHost
{
    /// <summary>Which build this is.</summary>
    internal static readonly SystemVersion Version = new(
        $"{ThisAssembly.Git.SemVer.Major}.{ThisAssembly.Git.SemVer.Minor}.{ThisAssembly.Git.SemVer.Patch}",
        ThisAssembly.Git.Commit,
        ThisAssembly.Git.IsDirty);

    private readonly SystemPaths paths = new("/mnt");
    private SystemShell? shell;

    /// <summary>Starts the system. Cosmos catches nothing that leaves here, so every failure ends in a report.</summary>
    protected override void BeforeRun()
    {
        KernelLog.WriteLine($"Starting {Version}...");

        KernelSystemInfo? system = null;
        BootStep[] steps =
        [
            new("timer", IsCritical: true, () =>
                Sys.Timers.TimerManager.IsInitialized ? null : "No timer was found."),
            new("disk", IsCritical: true, () => SystemDisk.Mount(paths)),
            new("system files", IsCritical: false, InstallSystemFiles),
            new("shell", IsCritical: true, () =>
            {
                system = new KernelSystemInfo(paths);
                shell = new SystemShell(
                    paths, system, new ConsoleOutput(), new LogOutput(), this, ReadLine, KeyboardStop.Check);
                return null;
            }),
            new("clock", IsCritical: false, () =>
                system?.WallClock.UtcNow is null ? "The hardware clock isn't set." : null),
        ];
        if (BootSequence.Run(steps, KernelLog.WriteLine) is { } failure)
            KernelPanic.Halt(failure);

        KernelLog.WriteLine($"{Version} started.");

        // Last, so what it prints is beside the prompt.
        BootSequence.Run([new("init.lua", IsCritical: false, () => shell?.RunInitScript())], KernelLog.WriteLine);
    }

    /// <summary>Reads and runs one command. Cosmos calls it again until the system is stopped.</summary>
    protected override void Run()
    {
        // The shell step is critical, so there's always one by now.
        if (shell is null)
            return;

        if (ReadLine(shell.Prompt) is not { } line)
        {
            // Cosmos ends the input only when there's no console at all, and asking again would never stop.
            KernelLog.WriteLine("There's no console to read from. System halted.");
            Stop();
            return;
        }

        shell.Execute(line);
    }

    void IShellHost.Halt()
    {
        KernelLog.WriteLine("System halted.");
        Stop();
    }

    void IShellHost.Reboot()
    {
        KernelLog.WriteLine("Restarting...");
        Sys.Power.Reboot();
    }

    void IShellHost.Shutdown()
    {
        KernelLog.WriteLine("Shutting down...");
        Sys.Power.Shutdown();
    }

    private string? InstallSystemFiles()
    {
        SystemDirectory.Install(paths.System, SystemFiles.All);
        return null;
    }

    private static string? ReadLine(string prompt)
    {
        Console.Write(prompt);
        return Console.ReadLine();
    }
}
