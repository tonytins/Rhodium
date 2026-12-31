using Rhodium.Desktop.Apps;
using Rhodium.Desktop.Lock;
using Rhodium.Desktop.Windows;
using Rhodium.Processes;

namespace Rhodium.Desktop.Shells;

/// <summary>
/// Changes the shell, and keeps its parts running: the app with the desktop, and the app with the panel. <see cref="ShellParts"/> decides
/// which they are and what's done when one stops. This does it, and says so.
/// </summary>
public sealed class DesktopShell
{
    private readonly AppWindows apps;
    private readonly ShellParts parts;
    private readonly RunningApps runningApps;
    private readonly ShellQuestion question;
    private readonly Seat desktop = new(ShellPart.Desktop);
    private readonly Seat panel = new(ShellPart.Panel);
    private bool hasStarted;

    /// <param name="apps">What opens the apps. It has to know what does already.</param>
    /// <param name="desktopApp">The app that has the desktop until another is chosen, by its bundle's path.</param>
    /// <param name="dockApp">The app that has the panel in <see cref="ShellKind.Dock"/>, or <see langword="null"/> for none.</param>
    /// <param name="taskbarApp">The one that has it in <see cref="ShellKind.Taskbar"/>.</param>
    /// <param name="shell">The shell there is until another is chosen.</param>
    /// <param name="screenLock">What Running Apps locks the screen with. Left out, it doesn't offer to.</param>
    public DesktopShell(
        AppWindows apps, string desktopApp, string? dockApp, string? taskbarApp = null, ShellKind shell = ShellKind.Dock, ScreenLock? screenLock = null)
    {
        ArgumentNullException.ThrowIfNull(apps);
        ArgumentException.ThrowIfNullOrEmpty(desktopApp);
        this.apps = apps;
        parts = new ShellParts(desktopApp, dockApp, taskbarApp, shell);
        apps.Windows.Shell = shell;
        runningApps = new RunningApps(
            apps.Windows, apps.Dialogs, apps.LoadPicture, List, Quit, StartOver, () => parts.Shell == ShellKind.Dock ? null : GoBackToDock,
            screenLock is null ? null : screenLock.Lock);
        question = new ShellQuestion(apps.Windows, apps.Dialogs, () => apps.Opener.Supervisor.Now, Arrange);
        apps.Opener.Supervisor.Ended += Hear;
    }

    /// <summary>The app that's chosen for the desktop, by its bundle's path.</summary>
    public string ChosenDesktop => parts.ChosenDesktop;

    /// <summary>The shell there is.</summary>
    public ShellKind Shell => parts.Shell;

    /// <summary>Opens the parts, and keeps them open from now on. Each visit to the desktop starts with it.</summary>
    public void Start()
    {
        apps.LookAgain();
        hasStarted = true;
        Tick();
    }

    /// <summary>Gives the desktop to an app. It happens between frames, when no app's code is running.</summary>
    public void ChooseDesktop(string app) => parts.ChooseDesktop(app);

    /// <summary>
    /// Changes the shell, then asks whether to keep it. Every window stays open. Choosing the one from before, while that's being asked,
    /// answers it.
    /// </summary>
    public void ChooseShell(ShellKind shell)
    {
        var before = parts.Shell;
        if (shell == before)
            return;
        Arrange(shell);
        if (question.About?.Before == shell)
            question.Forget();
        else
            question.Ask(shell, before);
    }

    /// <summary>Shows what's open, over everything, to end some of it. What's over everything already is answered first.</summary>
    public void ShowRunningApps()
    {
        if (apps.Windows.Above is null)
            runningApps.Show(apps.Windows.FrontBelow?.App is { } front ? apps.IdentifierOf(front) : null);
    }

    /// <summary>Whether a process has a part, so the system starts it again.</summary>
    internal bool IsPart(AppProcess process) => desktop.Process == process || panel.Process == process;

    /// <summary>Starts what stopped, and gives up on what keeps stopping. It's for between frames.</summary>
    internal void Tick()
    {
        if (hasStarted)
        {
            KeepUp(panel);
            KeepUp(desktop);
        }

        question.Tick();
        runningApps.Tick();
    }

    private void Arrange(ShellKind shell)
    {
        parts.ChooseShell(shell);
        apps.Windows.Shell = shell;
    }

    private void GoBackToDock() => Arrange(ShellKind.Dock);

    private void KeepUp(Seat seat)
    {
        if (seat.HasStopped is { } wasFailure)
        {
            (seat.HasStopped, seat.Process) = (null, null);
            if (wasFailure)
                Fail(seat);
        }

        if (seat.App != parts.AppFor(seat.Part))
        {
            Leave(seat);
            (seat.App, seat.HasFailed) = (parts.AppFor(seat.Part), false);
        }

        if (seat.App is not { } app)
            return;
        if (seat.Process is not null)
        {
            if (HasPlace(seat))
                return;

            // Nobody can close either, so its own code did.
            Leave(seat);
            Fail(seat);
            return;
        }

        if (!Fill(seat, app))
        {
            Fail(seat);
            return;
        }

        if (seat.HasFailed)
            Say("partStartedAgain", seat.Process!.Name);
        seat.HasFailed = false;
    }

    private bool Fill(Seat seat, string app)
    {
        var wasOpen = apps.Opener.FindOpen(app, "/") is not null;
        if (apps.OpenPart(app, seat.Part) is not { } process)
            return false;
        seat.Process = process;
        if (HasPlace(seat))
        {
            process.IsKept = true;
            return true;
        }

        // It was only opened for this, so with nothing to show, there would be no way to tell that it's there.
        seat.Process = null;
        if (!wasOpen && !apps.HasWindows(process))
            apps.Opener.Supervisor.End(process, EndingKind.Closed, $"{process.Name} had nothing to show.");
        return false;
    }

    private bool HasPlace(Seat seat)
    {
        var window = seat.Part == ShellPart.Desktop ? apps.Windows.Desktop : apps.Windows.Panel;
        return window is not null && apps.Owns(seat.Process!, window);
    }

    // An app that has only this ends without it, as it does when its last window closes.
    private void Leave(Seat seat)
    {
        if (seat.Process is not { } process)
            return;
        var hadPlace = HasPlace(seat);
        seat.Process = null;
        process.IsKept = IsPart(process);
        if (hadPlace)
            apps.Windows.Close(seat.Part == ShellPart.Desktop ? apps.Windows.Desktop! : apps.Windows.Panel!);
    }

    private void Fail(Seat seat)
    {
        var name = AppWindows.NameOf(seat.App!);
        switch (parts.Stopped(seat.Part, apps.Opener.Supervisor.Now))
        {
            case PartRemedy.StartAgain:
                seat.HasFailed = true;
                break;
            case PartRemedy.Replace:
                Say("partReplaced", name, AppWindows.NameOf(parts.AppFor(seat.Part)!));
                break;
            case PartRemedy.GoBack:
                question.Forget();
                apps.Windows.Shell = parts.Shell;
                Say("partSentBack", name, apps.Dialogs.Text["dockShell"]);
                break;
            default:
                Say("partLeftOut", name);
                break;
        }
    }

    private void Say(string key, params string[] names) =>
        apps.Notifications.Send(SystemVersion.Name, null, apps.Dialogs.Text.With(key, names));

    // Someone who ended it meant to, so that isn't held against it.
    private void Hear(AppProcess process)
    {
        foreach (var seat in (Seat[])[desktop, panel])
        {
            if (seat.Process == process)
                seat.HasStopped = process.Ending?.Kind is EndingKind.Crashed or EndingKind.FailedToStart or EndingKind.Finished;
        }
    }

    private RunningApp[] List()
    {
        var text = apps.Dialogs.Text;
        return [.. apps.Opener.Running.Select(app => new RunningApp(
            app.Bundle.Identifier,
            app.Bundle.Name,
            app.Bundle.Icon,
            app.Process == desktop.Process ? text["desktopPart"] : app.Process == panel.Process ? text["panelPart"] : "",
            !IsPart(app.Process) ? text["changesLost"]
                : apps.HasWindows(app.Process) ? text["startsAgainWithoutWindows"]
                : text["startsAgain"]))];
    }

    private void Quit(string identifier) => End(apps.Opener.Running.FirstOrDefault(app => app.Bundle.Identifier == identifier)?.Process);

    private void StartOver()
    {
        parts.StartOver();
        End(desktop.Process);
        End(panel.Process);
    }

    private void End(AppProcess? process)
    {
        if (process is { IsBusy: false })
            apps.Opener.Supervisor.End(process, EndingKind.Quit, $"{process.Name} quit.");
    }

    /// <summary>A part, with the app that has it.</summary>
    private sealed class Seat(ShellPart part)
    {
        public ShellPart Part { get; } = part;

        public string? App { get; set; }

        public AppProcess? Process { get; set; }

        /// <summary>Whether the process ended since the last look, and if it did, whether that was a failure.</summary>
        public bool? HasStopped { get; set; }

        /// <summary>Whether it's being started again after a failure, which is worth saying once it has.</summary>
        public bool HasFailed { get; set; }
    }
}
