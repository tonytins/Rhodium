using System.Diagnostics;
using Rhodium.Airo.Projects;
using Rhodium.Bundles;
using Rhodium.Desktop;
using Rhodium.Desktop.Apps;
using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Editing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Windows;
using Rhodium.Interface.Strings;
using Rhodium.Processes;
using Rhodium.Scripting;
using Rhodium.Shell;

namespace Rhodium.Airo.Simulation;

/// <summary>
/// The system with an app open on its desktop, put together as the kernel does it, but with nothing drawn. The mouse and
/// keyboard are whoever calls <see cref="Click"/> and <see cref="Press"/>.
/// </summary>
internal sealed class SimulatedSystem : IDisposable
{
    // The screen QEMU gives the kernel.
    private const int ScreenWidth = 1024;
    private const int ScreenHeight = 768;

    // How long a frame lasts by the desktop's clock. Nothing waits for it to pass.
    private static readonly TimeSpan Frame = TimeSpan.FromMilliseconds(20);

    // Longer than a double click can take, so two things a test does in a row are never taken for one.
    private static readonly TimeSpan BetweenClicks = InterfaceView.DoubleClick * 2;

    private readonly SimulatedDisk disk;
    private readonly Lines commandOutput = new();
    private readonly Lines printed = new();
    private readonly WindowManager windows = new();
    private readonly AppWindows appWindows;
    private readonly SystemShell shell;
    private readonly DesktopSession session;
    private readonly AppProcess? process;
    private TimeSpan now;
    private (int X, int Y) pointer;

    private SimulatedSystem(SimulatedDisk disk, SystemVersion version, string app, Action<string> log)
    {
        this.disk = disk;
        var paths = disk.Paths;
        SimulatedSystemInfo info = new(version, disk.Root);
        DesktopText text = new(StringTables.Shared(paths.Strings), log);
        Dialogs dialogs = new(windows, new RoughTypeface(), text, version.Number);
        appWindows = new AppWindows(windows, dialogs, printed, log, paths.Strings) { LoadPicture = path => BlankPicture(path, log), Root = disk.Root };
        shell = new SystemShell(paths, info, new Console(commandOutput), printed, new Host(printed), appWindows.AddTo);
        appWindows.Opener = shell.Apps;
        shell.Sessions.Output = printed;
        session = new DesktopSession(ScreenWidth, ScreenHeight, windows, new DesktopLook(new Appearance { HasMotion = false }), dialogs, new Clipboard(),
            notifications: appWindows.Notifications);

        if (shell.Apps.OpenApp(app, disk.Root.ToScript(paths.User), printed))
            process = shell.Apps.Running[0].Process;
        Update();
    }

    /// <summary>Whether the app opened. When it didn't, <see cref="Printed"/> says why.</summary>
    public bool HasOpened => process is not null;

    /// <summary>Whether any of the app's code has failed since it opened, even if the app carried on.</summary>
    public bool HasFailed => process is { Failures: > 0 };

    /// <summary>What the app and the system have written, a line each.</summary>
    public IReadOnlyList<string> Printed => printed.All;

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
    /// <param name="log">Told what the system noticed about the app's documents, such as an attribute it skipped.</param>
    /// <exception cref="ProjectException">The app can't be built.</exception>
    /// <exception cref="IOException">The system's files couldn't be copied.</exception>
    public static SimulatedSystem Start(AppProject project, SystemVersion version, Action<string> log)
    {
        var disk = SimulatedDisk.Create();
        try
        {
            project.Build(disk.Paths.UserApps);
            return new SimulatedSystem(disk, version, project.Name, log);
        }
        catch
        {
            disk.Dispose();
            throw;
        }
    }

    /// <summary>Whether the mouse can get to a point.</summary>
    public static bool CanReach(int x, int y) => x is >= 0 and < ScreenWidth && y is >= 0 and < ScreenHeight;

    /// <summary>Clicks a point on the screen, as many times as it's told, quickly enough to be a double click.</summary>
    public void Click(int x, int y, int times = 1)
    {
        now += BetweenClicks;
        pointer = (x, y);
        for (var time = 0; time < times; time++)
        {
            Update(isButtonDown: true);
            Update();
        }
    }

    /// <summary>Holds the mouse button down at one point, and lets go of it at another.</summary>
    public void Drag((int X, int Y) from, (int X, int Y) to)
    {
        now += BetweenClicks;
        pointer = from;
        Update(isButtonDown: true);
        pointer = to;
        Update(isButtonDown: true);
        Update();
    }

    /// <summary>Presses a key, with whatever is held down with it.</summary>
    public void Press(KeyPress key) => Update(isButtonDown: false, key);

    /// <summary>Chooses one of a window's own menu items, or a status item's.</summary>
    public void ChooseMenuItem(DesktopWindow window, string name)
    {
        window.ReportMenu(name);
        Update();
    }

    /// <summary>Clicks a status item in the menu bar.</summary>
    public void ClickStatusItem(DesktopWindow item)
    {
        var place = session.PlaceOf(item);
        Click(place.X + (place.Width / 2), place.Y + (place.Height / 2));
    }

    /// <summary>Runs a line at the prompt.</summary>
    /// <returns>What it wrote.</returns>
    public IReadOnlyList<string> Run(string line)
    {
        commandOutput.Clear();
        shell.Execute(line);
        Update();
        return [.. commandOutput.All];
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
            Update();
        }

        // What the last of them did can still be on its way to the window.
        Update();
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

    // A frame, as the kernel's loop has it: the desktop hears what happened, then apps that have finished are ended. A
    // second one shows what that changed.
    private void Update(bool isButtonDown = false, params KeyPress[] keys)
    {
        for (var frame = 0; frame < 2; frame++)
        {
            now += Frame;
            session.Update(new DesktopInput(pointer.X, pointer.Y, isButtonDown, frame == 0 ? keys : [], now));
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
