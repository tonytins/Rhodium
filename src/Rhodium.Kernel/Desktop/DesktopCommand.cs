using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Input;
using Rhodium.Bundles;
using Rhodium.Desktop;
using Rhodium.Desktop.Apps;
using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Editing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Windows;
using Rhodium.Shell;

namespace Rhodium.Kernel.Desktop;

/// <summary>Opens the desktop on the whole screen, until someone goes back to the prompt.</summary>
/// <remarks>
/// The console draws on the same screen, so nothing may write to it while the desktop shows, and it's cleared before this
/// returns, whatever happened. That redraws the prompt. Apps stay open, with their windows, for the next visit.
/// </remarks>
internal sealed class DesktopCommand(
    AppManager apps,
    WindowManager windows,
    AppWindows appWindows,
    Dialogs dialogs,
    Clipboard clipboard,
    CosmosTypeface typeface,
    HeldOutput held,
    string desktopApp,
    Func<Appearance> appearance) : IShellCommand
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
            output.WriteLine("desktop: it's already showing.");
            return;
        }

        if (typeface.Load() is { } problem)
        {
            output.WriteLine($"desktop: {problem}");
            return;
        }

        // Apps open first, so one that can't says why where it can be read.
        foreach (var argument in arguments)
        {
            if (!OpenOrRaise(argument, context))
                return;
        }

        // In the desktop rather than here, so that if it can't open, the desktop still does.
        if (windows.Windows.Count == 0)
            AskForDesktopApp();

        string? failure = null;
        try
        {
            Show(Canvas.GetFullScreen());
        }
        catch (Exception exception)
        {
            // Nothing is underneath to catch it, and the report can't be read until the console is back.
            failure = $"The desktop stopped ({exception.GetType().Name}): {exception.Message}";
        }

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

        return appWindows.OpenOrRaise(apps, app, context.CurrentDirectory, context.Output);
    }

    private void AskForDesktopApp() => appWindows.Ask(desktopApp, "/");

    private void Show(Canvas canvas)
    {
        var pixels = canvas.GetBuffer() ?? throw new InvalidOperationException("The screen has no pixels to draw on.");
        FramePainter painter = new(pixels, canvas.Width, canvas.Height, typeface);
        Pointer pointer = new(pixels, canvas.Width, canvas.Height);
        DesktopSession session = new(canvas.Width, canvas.Height, windows, new DesktopLook(appearance()), dialogs, clipboard,
            (Path.GetFileNameWithoutExtension(desktopApp), AskForDesktopApp));
        FrameTimes drawn = new("Frames drawn");
        FrameTimes moved = new("Pointer moves");

        MouseManager.SetScreenSize(canvas.Width, canvas.Height);
        MouseManager.SetPosition(canvas.Width / 2, canvas.Height / 2);
        MouseManager.ResetScrollDelta();
        var opened = Stopwatch.GetTimestamp();
        var (x, y) = (-1, -1);
        KernelLog.WriteSerialLine($"The desktop opened at {canvas.Width} by {canvas.Height}.");

        while (!session.IsFinished)
        {
            var started = Stopwatch.GetTimestamp();
            var wheel = MouseManager.ScrollDelta;
            if (wheel != 0)
                MouseManager.ResetScrollDelta();
            DesktopInput input = new(
                MouseManager.X, MouseManager.Y, MouseManager.LeftButton, DesktopKeys.Read(), Stopwatch.GetElapsedTime(opened), wheel);
            var needsDrawing = session.Update(input);

            appWindows.Tick(apps);

            var hasMoved = (input.X, input.Y) != (x, y);
            if (!needsDrawing && !hasMoved)
            {
                // Sleeps until the next interrupt, such as the mouse, a key, or the timer.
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
