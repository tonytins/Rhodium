using System.Globalization;
using Rhodium.Desktop.Windows;

namespace Rhodium.Desktop.Shells;

/// <summary>
/// Asks whether to keep a shell that was just chosen, and goes back when nobody answers. Someone who can't find their way around the new
/// one only has to wait.
/// </summary>
/// <param name="clock">The time, on a clock that only goes forward.</param>
/// <param name="goBack">Puts the shell from before back.</param>
internal sealed class ShellQuestion(WindowManager windows, Dialogs dialogs, Func<TimeSpan> clock, Action<ShellKind> goBack)
{
    /// <summary>How long there is to answer.</summary>
    public static readonly TimeSpan Limit = TimeSpan.FromSeconds(15);

    private const int GoBack = 1;

    private DesktopWindow? window;
    private TimeSpan ends;
    private int saysSeconds;

    /// <summary>What's being asked about, or <see langword="null"/>.</summary>
    public (ShellKind Chosen, ShellKind Before)? About { get; private set; }

    /// <summary>Asks about a shell. It opens at the next <see cref="Tick"/> with nothing else over everything.</summary>
    public void Ask(ShellKind chosen, ShellKind before)
    {
        Forget();
        About = (chosen, before);
    }

    /// <summary>Stops asking, without going back.</summary>
    public void Forget()
    {
        About = null;
        if (window is not null)
            windows.Close(window);
    }

    /// <summary>Opens the question, counts down, and goes back when there's no time left.</summary>
    public void Tick()
    {
        if (About is not var (chosen, before))
            return;
        if (window is null)
        {
            if (windows.Above is not null)
                return;
            var name = NameOf(chosen);
            saysSeconds = (int)Limit.TotalSeconds;
            ends = clock() + Limit;
            window = dialogs.ShowAlert(
                null, dialogs.Text.With("keepShell", name), Says(before, saysSeconds), [dialogs.Text.With("keepShellYes", name), dialogs.Text["goBack"]],
                cancel: GoBack, Answer, isAboveAll: true);
            return;
        }

        var left = (int)Math.Ceiling((ends - clock()).TotalSeconds);
        if (left <= 0)
        {
            windows.Close(window);
        }
        else if (left != saysSeconds)
        {
            saysSeconds = left;
            dialogs.ChangeMessage(window, Says(before, left));
        }
    }

    private string Says(ShellKind before, int seconds) => seconds == 1
        ? dialogs.Text.With("keepShellLast", NameOf(before))
        : dialogs.Text.With("keepShellWhat", NameOf(before), seconds.ToString(CultureInfo.InvariantCulture));

    private string NameOf(ShellKind shell) => dialogs.Text[shell == ShellKind.Dock ? "dockShell" : "taskbarShell"];

    private void Answer(int button, string? field)
    {
        var about = About;
        (window, About) = (null, null);
        if (button == GoBack && about is var (_, before))
            goBack(before);
    }
}
