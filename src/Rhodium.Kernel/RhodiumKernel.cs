using System.Security.Cryptography;
using Rhodium.Desktop;
using Rhodium.Desktop.Apps;
using Rhodium.Desktop.Editing;
using Rhodium.Desktop.Lock;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Notifications;
using Rhodium.Desktop.Shells;
using Rhodium.Desktop.Vdb;
using Rhodium.Desktop.Windows;
using Rhodium.Interface.Strings;
using Rhodium.Kernel.Desktop;
using Rhodium.Kernel.Network;
using Rhodium.Kernel.Storage;
using Rhodium.Kernel.Vdb;
using Rhodium.Scripting;
using Rhodium.Shell;
using Rhodium.Shell.Commands;
using Rhodium.Startup;
using Rhodium.Vdb;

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
    private readonly VdbAccess vdb = new(RandomNumberGenerator.Fill);
    private SystemShell? shell;
    private bool isHalted;
    private bool opensDesktop;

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
            new("developer.local", IsCritical: false, TrustDevelopers),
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

        if (opensDesktop)
        {
            opensDesktop = false;
            shell.Execute("desktop");
            return;
        }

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
        CosmosTypeface typeface = new(paths.InterfaceFont, paths.MonospaceFont, KernelLog.WriteSerialLine);
        PngLoader pictures = new(KernelLog.WriteSerialLine);
        HeldOutput held = new();
        WindowManager windows = new();
        DesktopText text = new(StringTables.Shared(paths.Strings), KernelLog.WriteSerialLine);
        Dialogs dialogs = new(windows, typeface, text, system.Version.Number);
        NotificationCenter notifications = new(() => system.WallClock.Now);
        LookSettings look = new(new Wallpapers(paths.Wallpapers, pictures.LoadApart, KernelLog.WriteSerialLine));
        ScreenLock screenLock = new(paths.LockScreen, KernelLog.WriteSerialLine);
        AppWindows appWindows = new(windows, dialogs, held, KernelLog.WriteSerialLine, paths.Strings)
        {
            LoadPicture = pictures.Load,
            Notifications = notifications,
            Look = look,
            Vdb = (vdb, Address),
        };
        Clipboard clipboard = new();
        SystemShell opened = new(paths, system, console, new LogOutput(), this, appWindows.AddTo);
        appWindows.Opener = opened.Apps;
        appWindows.Shell = new DesktopShell(appWindows, paths.DesktopApp, paths.DockApp, paths.TaskbarApp, screenLock: screenLock);
        opened.Register(new AppearanceCommand(look));
        opened.Register(new VdbCommand(vdb, Address));
        opened.Register(new LockCommand(screenLock));
        opened.Sessions.Output = held;
        held.RunningApp = () => opened.Apps.Supervisor.Current?.Bundle.Identifier;
        VdbApps reached = new(paths, appWindows, held, screenLock);
        opened.Register(new DesktopCommand(windows, appWindows, appWindows.Shell, opened.Sessions, dialogs, clipboard, typeface, held, paths, look, vdb, reached, screenLock,
            new VdbListener(vdb, reached, held), () => isHalted));
        return opened;

        static string? Address() => SystemNetwork.Describe()?.Address;
    }

    // A build with this file is a developer's own. It's ready for their computer without anything being typed.
    private string? TrustDevelopers()
    {
        if (!File.Exists(paths.DeveloperFile))
            return null;
        if (vdb.TrustInAdvance(File.ReadAllText(paths.DeveloperFile)) is { } problem)
            return problem;
        KernelLog.WriteLine("This is a developer's build. It trusts the computers in developer.local.");
        vdb.TurnOn();
        opensDesktop = true;
        return null;
    }

    private string? InstallSystemFiles()
    {
        SystemDirectory.Install(paths.System, SystemFiles.All);
        return null;
    }
}
