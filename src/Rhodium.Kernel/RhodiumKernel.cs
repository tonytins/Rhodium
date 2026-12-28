using Rhodium.Startup;

namespace Rhodium.Kernel;

/// <summary>The kernel's entry point: runs the boot steps, then the system.</summary>
public sealed class RhodiumKernel : Sys.Kernel
{
    /// <summary>Which build this is.</summary>
    internal static readonly SystemVersion Version = new(
        $"{ThisAssembly.Git.SemVer.Major}.{ThisAssembly.Git.SemVer.Minor}.{ThisAssembly.Git.SemVer.Patch}",
        ThisAssembly.Git.Commit,
        ThisAssembly.Git.IsDirty);

    /// <summary>Starts the system. Cosmos catches nothing that leaves here, so every failure ends in a report.</summary>
    protected override void BeforeRun()
    {
        KernelLog.WriteLine($"Starting {Version}...");

        BootStep[] steps =
        [
            new("timer", IsCritical: true, () =>
                Sys.Timers.TimerManager.IsInitialized ? null : "No timer was found."),
        ];
        if (BootSequence.Run(steps, KernelLog.WriteLine) is { } failure)
            KernelPanic.Halt(failure);

        KernelLog.WriteLine($"{Version} started.");
    }

    /// <summary>There's no command shell yet, so the system stops here.</summary>
    protected override void Run()
    {
        KernelLog.WriteLine("Nothing to run. System halted.");
        Stop();
    }
}
