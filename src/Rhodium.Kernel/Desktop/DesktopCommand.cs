using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Input;
using Rhodium.Desktop;
using Rhodium.Desktop.Apps;
using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Editing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Vdb;
using Rhodium.Desktop.Windows;
using Rhodium.Kernel.Vdb;
using Rhodium.Shell;
using Rhodium.Shell.Sessions;
using Rhodium.Vdb;

namespace Rhodium.Kernel.Desktop;

/// <summary>Opens the desktop on the whole screen, until someone goes back to the prompt.</summary>
/// <remarks>
/// The console draws on the same screen, so nothing may write to it while the desktop shows, and it's cleared before this
/// returns, whatever happened. That redraws the prompt. Apps stay open, with their windows, for the next visit.
/// </remarks>
internal sealed class DesktopCommand(
    WindowManager windows,
    AppWindows appWindows,
    ShellSessions sessions,
    Dialogs dialogs,
    Clipboard clipboard,
    CosmosTypeface typeface,
    HeldOutput held,
    SystemPaths paths,
    LookSettings chosen,
    VdbAccess vdb,
    VdbApps reached,
    VdbListener listener,
    Func<bool> isStopping) : IShellCommand
{
    public string Name => "desktop";
    public string Summary => "Show the desktop. Ctrl+Shift+Q leaves it.";
    public string Usage => "desktop [app...]";
    public int MinArguments => 0;
    public int MaxArguments => int.MaxValue;

    public void Execute(ShellContext context, IReadOnlyList<string> arguments)
    {
        var output = context.Output;
        if (!context.HasConsole)
        {
            output.WriteWarning("desktop: it's already showing.");
            return;
        }

        if (typeface.Load() is { } problem)
        {
            output.WriteWarning($"desktop: {problem}");
            return;
        }

        // Apps open first, so one that can't says why where it can be read.
        foreach (var argument in arguments)
        {
            if (!OpenOrRaise(argument, context))
                return;
        }

        // One that can't open says why once the desktop closes. There's still the menu bar.
        appWindows.OpenKept();

        // In the desktop rather than here, so that if it can't open, the desktop still does.
        if (windows.Windows.Count == 0)
            AskForDesktopApp();

        string? failure = null;
        KernelLog.InPlaceOfConsole = held;
        try
        {
            Show(Canvas.GetFullScreen());
        }
        catch (Exception exception)
        {
            // Nothing is underneath to catch it, and the report can't be read until the console is back.
            failure = $"The desktop stopped ({exception.GetType().Name}): {exception.Message}";
        }

        listener.Stop();
        reached.Windows = null;
        KernelLog.InPlaceOfConsole = null;
        Console.Clear();
        if (failure is not null)
            KernelLog.WriteLine(failure);
        held.PassTo(output);
    }

    private bool OpenOrRaise(string app, ShellContext context)
    {
        if (app.Length == 0)
        {
            context.Output.WriteLine($"Usage: {Usage}");
            return false;
        }

        return appWindows.OpenOrRaise(app, context.CurrentDirectory, context.Output);
    }

    private void AskForDesktopApp() => appWindows.Ask(paths.DesktopApp, "/");

    private void Show(Canvas canvas)
    {
        var pixels = canvas.GetBuffer() ?? throw new InvalidOperationException("The screen has no pixels to draw on.");
        FramePainter painter = new(pixels, canvas.Width, canvas.Height, typeface);
        Pointer pointer = new(pixels, canvas.Width, canvas.Height);
        DesktopSession session = new(canvas.Width, canvas.Height, windows, new DesktopLook(chosen.Current), dialogs, clipboard,
            (Path.GetFileNameWithoutExtension(paths.DesktopApp), AskForDesktopApp), appWindows.Notifications, vdb,
            page => appWindows.Ask(paths.SettingsApp, "/", page));
        VdbQuestion question = new(vdb, windows, dialogs);
        session.Show(session.Look, chosen.Wallpapers.For(session.Look, canvas.Width, canvas.Height));
        FrameTimes drawn = new("Frames drawn");
        FrameTimes moved = new("Pointer moves");

        MouseManager.SetScreenSize(canvas.Width, canvas.Height);
        MouseManager.SetPosition(canvas.Width / 2, canvas.Height / 2);
        MouseManager.ResetScrollDelta();
        var opened = Stopwatch.GetTimestamp();
        var (x, y) = (-1, -1);
        reached.Windows = new VdbWindows(session, windows, typeface, () => Stopwatch.GetElapsedTime(opened));
        KernelLog.WriteSerialLine($"The desktop opened at {canvas.Width} by {canvas.Height}.");

        // A command in a window can stop the system, which happens once this returns.
        while (!session.IsFinished && !isStopping())
        {
            var started = Stopwatch.GetTimestamp();
            var wheel = MouseManager.ScrollDelta;
            if (wheel != 0)
                MouseManager.ResetScrollDelta();
            DesktopInput input = new(
                MouseManager.X, MouseManager.Y, MouseManager.LeftButton, DesktopKeys.Read(), Stopwatch.GetElapsedTime(opened), wheel);
            var needsDrawing = session.Update(input);

            appWindows.Tick();

            // Someone can change it from a window. Reading a wallpaper takes a moment, so it's only read again for that.
            if (chosen.Current is var wanted && wanted != session.Look.Appearance)
            {
                var isSamePicture = wanted.Wallpaper == session.Look.Appearance.Wallpaper && wanted.IsDark == session.Look.Appearance.IsDark;
                DesktopLook look = new(wanted);
                session.Show(look, isSamePicture ? session.Wallpaper : chosen.Wallpapers.For(look, canvas.Width, canvas.Height));
            }

            // Commands running in windows take their turns here, so what they print is drawn with the next frame.
            var isBusy = sessions.Tick();

            isBusy |= listener.Tick();
            question.Tick();

            var hasMoved = (input.X, input.Y) != (x, y);
            if (!needsDrawing && !hasMoved)
            {
                // Sleeps until the next interrupt, such as the mouse, a key, or the timer, unless a command has more to do.
                if (!isBusy)
                    Sys.Power.Halt();
                continue;
            }

            if (needsDrawing)
            {
                pointer.Forget();
                session.Draw(painter);
            }

            (x, y) = (input.X, input.Y);
            pointer.Show(x, y);
            canvas.Display();
            (needsDrawing ? drawn : moved).Add(started);
        }

        KernelLog.WriteSerialLine($"The desktop closed. {drawn}. {moved}.");
    }
}
