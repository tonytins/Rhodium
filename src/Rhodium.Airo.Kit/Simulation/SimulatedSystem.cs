using System.Diagnostics;
using System.Security.Cryptography;
using Rhodium.Airo.Projects;
using Rhodium.Bundles;
using Rhodium.Desktop;
using Rhodium.Desktop.Apps;
using Rhodium.Desktop.Automation;
using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Editing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Notifications;
using Rhodium.Desktop.Shells;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Windows;
using Rhodium.Interface.Strings;
using Rhodium.Processes;
using Rhodium.Scripting;
using Rhodium.Shell;
using Rhodium.Shell.Commands;
using Rhodium.Vdb;

namespace Rhodium.Airo.Simulation;

/// <summary>
/// The system with an app open on its desktop, put together as the kernel does it, but with nothing drawn. The mouse and
/// keyboard are whatever <see cref="Hands"/> does.
/// </summary>
internal sealed class SimulatedSystem : IDisposable
{
    // The screen QEMU gives the kernel.
    private const int ScreenWidth = 1024;
    private const int ScreenHeight = 768;

    // How long a frame lasts by the desktop's clock. Nothing waits for it to pass.
    private static readonly TimeSpan Frame = TimeSpan.FromMilliseconds(20);

    private readonly SimulatedDisk disk;
    private readonly Lines commandOutput = new();
    private readonly Lines printed = new();
    private readonly WindowManager windows = new();
    private readonly AppWindows appWindows;
    private readonly SystemShell shell;
    private readonly DesktopSession session;
    private readonly DesktopShell desktopShell;
    private readonly AppProcess? process;
    private readonly string appPath;
    private TimeSpan now;
    private (int X, int Y) pointer;

    private SimulatedSystem(SimulatedDisk disk, SystemVersion version, string app, ShellKind shellKind, Action<string> log)
    {
        this.disk = disk;
        var paths = disk.Paths;
        SimulatedSystemInfo info = new(version, disk.Root);
        DesktopText text = new(StringTables.Shared(paths.Strings), log);
        Dialogs dialogs = new(windows, new RoughTypeface(), text, version.Number);
        LookSettings look = new(new Wallpapers(paths.Wallpapers, _ => null, _ => { }));

        // Nothing listens for a computer here, but what turns it on and off works.
        VdbAccess vdb = new(RandomNumberGenerator.Fill);
        appWindows = new AppWindows(windows, dialogs, printed, log, paths.Strings)
        {
            LoadPicture = path => BlankPicture(path, log),
            Root = disk.Root,
            Look = look,
            Notifications = new NotificationCenter(() => info.WallClock?.Now),
            Vdb = (vdb, NoAddress),
        };
        shell = new SystemShell(paths, info, new Console(commandOutput), printed, new Host(printed), appWindows.AddTo);
        appWindows.Opener = shell.Apps;

        // Nothing has the desktop until a test asks, so an app starts with nothing else open.
        desktopShell = new DesktopShell(appWindows, disk.Root.ToScript(paths.DesktopApp), dockApp: null, shell: shellKind);
        appWindows.Shell = desktopShell;
        shell.Sessions.Output = printed;
        shell.Register(new AppearanceCommand(look));
        shell.Register(new VdbCommand(vdb, NoAddress));
        session = new DesktopSession(ScreenWidth, ScreenHeight, windows, new DesktopLook(new Appearance { HasMotion = false }), dialogs, new Clipboard(),
            notifications: appWindows.Notifications, showRunningApps: desktopShell.ShowRunningApps, apps: appWindows);

        Hands = new DesktopHands(session, Update);

        if (shell.Apps.OpenApp(app, disk.Root.ToScript(paths.User), printed))
            process = shell.Apps.Running[0].Process;
        appPath = disk.Root.ToScript(Path.Combine(paths.UserApps, app + Bundle.Extension));
        Wait();

        static string? NoAddress() => null;
    }

    /// <summary>Whether the app opened. When it didn't, <see cref="Printed"/> says why.</summary>
    public bool HasOpened => process is not null;

    /// <summary>Whether any of the app's code has failed since it opened, even if the app carried on.</summary>
    public bool HasFailed => process is { Failures: > 0 };

    /// <summary>What the app and the system have written, a line each.</summary>
    public IReadOnlyList<string> Printed => printed.All;

    /// <summary>The mouse and the keyboard.</summary>
    public DesktopHands Hands { get; }

    /// <summary>The window that has the keyboard, or the drawer or status panel that does.</summary>
    public DesktopWindow? Front => session.Focused;

    /// <summary>The app's status item, or <see langword="null"/>.</summary>
    public DesktopWindow? StatusItem => windows.StatusItems.FirstOrDefault();

    /// <summary>What apps have said, newest first.</summary>
    public IReadOnlyList<string> Notifications => [.. appWindows.Notifications.Kept.Select(notification => notification.Text)];

    /// <summary>What's at the bottom of the screen, or <see langword="null"/>.</summary>
    public DesktopWindow? Panel => windows.Panel;

    /// <summary>How many windows are open, minimized ones included, without the panel.</summary>
    public int WindowCount => windows.Windows.Count + windows.Minimized.Count;

    /// <summary>Starts a system with a project's app added to it, and opens the app.</summary>
    /// <param name="shell">How the desktop is arranged.</param>
    /// <param name="log">Told what the system noticed about the app's documents, such as an attribute it skipped.</param>
    /// <exception cref="ProjectException">The app can't be built.</exception>
    /// <exception cref="IOException">The system's files couldn't be copied.</exception>
    public static SimulatedSystem Start(AppProject project, SystemVersion version, ShellKind shell, Action<string> log)
    {
        var disk = SimulatedDisk.Create();
        try
        {
            project.Build(disk.Paths.UserApps);
            return new SimulatedSystem(disk, version, project.Name, shell, log);
        }
        catch
        {
            disk.Dispose();
            throw;
        }
    }

    /// <summary>Runs a line at the prompt.</summary>
    /// <returns>What it wrote.</returns>
    public IReadOnlyList<string> Run(string line)
    {
        commandOutput.Clear();
        shell.Execute(line);
        Wait();
        return [.. commandOutput.All];
    }

    /// <summary>Gives the app the desktop, as choosing it in Settings does, and goes to it.</summary>
    /// <returns>Why it couldn't, or <see langword="null"/>.</returns>
    public string? GoToDesktop()
    {
        desktopShell.ChooseDesktop(appPath);
        desktopShell.Start();
        Wait();
        if (windows.Desktop is not { } desktop || desktopShell.ChosenDesktop != appPath)
            return "the app opened no desktop. It opens a <Shell> when foundation.ui.onShow hears \"desktop\"";
        windows.Raise(desktop);
        Wait();
        return windows.Front == desktop ? null : $"the desktop can't be reached, since {windows.Front!.Title} is over it";
    }

    /// <summary>Lets commands that windows are running carry on until they've finished.</summary>
    /// <returns>Whether they did in time.</returns>
    public bool WaitForCommands(TimeSpan limit)
    {
        var started = Stopwatch.GetTimestamp();
        while (shell.Sessions.IsBusy)
        {
            if (Stopwatch.GetElapsedTime(started) >= limit)
                return false;
            Wait();
        }

        // What the last of them did can still be on its way to the window.
        Wait();
        return true;
    }

    /// <summary>Where a file is on this computer, from its path in the system.</summary>
    /// <exception cref="ArgumentException">It isn't a full path.</exception>
    public string HostPath(string path) => disk.Root.ToHost(path);

    public void Dispose()
    {
        foreach (var running in shell.Apps.Running.ToArray())
            shell.Apps.Supervisor.End(running.Process, EndingKind.Closed, "The test ended.");
        disk.Dispose();
    }

    // Nothing is drawn, so a picture only has to be one the kernel could read.
    private static Picture? BlankPicture(string path, Action<string> log)
    {
        var problem = "it isn't there";
        if (File.Exists(path) && Picture.PngSize(File.ReadAllBytes(path), out problem) is not null)
            return new Picture(1, 1, [0]);
        log($"{Path.GetFileName(path)} couldn't be shown: {problem}.");
        return null;
    }

    // A frame with nobody at the mouse or the keyboard.
    private void Wait() => Update(pointer.X, pointer.Y, isButtonDown: false, []);

    // A frame, as the kernel's loop has it: the desktop hears what happened, then apps that have finished are ended. A
    // second one shows what that changed.
    private void Update(int x, int y, bool isButtonDown, IReadOnlyList<KeyPress> keys)
    {
        pointer = (x, y);
        for (var frame = 0; frame < 2; frame++)
        {
            now += Frame;
            session.Update(new DesktopInput(x, y, isButtonDown, frame == 0 ? keys : [], now));
            appWindows.Tick();
            shell.Sessions.Tick();
        }
    }

    private sealed class Lines : IShellOutput
    {
        private readonly List<string> lines = [];

        public IReadOnlyList<string> All => lines;

        public void WriteLine(string text) => lines.Add(text);

        public void Clear() => lines.Clear();
    }

    /// <summary>A console with nobody at the keyboard.</summary>
    private sealed class Console(IShellOutput output) : IShellConsole
    {
        public ScreenSize Size => new(128, 48);

        public string? ReadLine(string prompt) => null;

        public string? Interruption() => null;

        public void WriteLine(string text) => output.WriteLine(text);

        public void Clear() => output.Clear();
    }

    /// <summary>There's no machine to stop, and stopping airo would lose the other tests.</summary>
    private sealed class Host(IShellOutput output) : IShellHost
    {
        public void Halt() => Refuse();

        public void Reboot() => Refuse();

        public void Shutdown() => Refuse();

        private void Refuse() => output.WriteLine("airo has no machine to stop.");
    }
}
