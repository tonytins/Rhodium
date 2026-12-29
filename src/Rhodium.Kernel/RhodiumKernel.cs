using Rhodium.Desktop;
using Rhodium.Desktop.Apps;
using Rhodium.Desktop.Editing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Notifications;
using Rhodium.Desktop.Windows;
using Rhodium.Interface.Strings;
using Rhodium.Kernel.Desktop;
using Rhodium.Kernel.Network;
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
    private readonly SystemConsole console = new();
    private SystemShell? shell;
    private bool isHalted;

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
                shell = OpenShell(system);
                return null;
            }),
            new("clock", IsCritical: false, () =>
                system?.WallClock.UtcNow is null ? "The hardware clock isn't set." : null),
            new("network", IsCritical: false, SystemNetwork.Connect),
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

        if (console.ReadLine(shell.Prompt) is not { } line)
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
        isHalted = true;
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

    // The shell doesn't know there's a desktop. It's handed the commands for one, and what apps can do with it.
    private SystemShell OpenShell(KernelSystemInfo system)
    {
        CosmosTypeface typeface = new(paths.InterfaceFont, paths.MonospaceFont);
        HeldOutput held = new();
        WindowManager windows = new();
        DesktopText text = new(StringTables.Shared(paths.Strings), KernelLog.WriteSerialLine);
        Dialogs dialogs = new(windows, typeface, text, system.Version.Number);
        NotificationCenter notifications = new(() => system.WallClock.Now);
        AppWindows appWindows = new(windows, dialogs, held, KernelLog.WriteSerialLine, paths.Strings) { LoadPicture = PngLoader.Load, Notifications = notifications };
        Clipboard clipboard = new();
        Wallpapers wallpapers = new(paths.Wallpapers, PngLoader.Load);
        AppearanceCommand appearance = new(wallpapers);
        SystemShell opened = new(paths, system, console, new LogOutput(), this, appWindows.AddTo);
        appWindows.Opener = opened.Apps;
        opened.Register(appearance);
        opened.Sessions.Output = held;
        opened.Register(new DesktopCommand(windows, appWindows, opened.Sessions, dialogs, clipboard, typeface, held, paths.DesktopApp,
            wallpapers, () => appearance.Current, () => isHalted));
        return opened;
    }

    private string? InstallSystemFiles()
    {
        SystemDirectory.Install(paths.System, SystemFiles.All);
        return null;
    }
}
