namespace Rhodium.Desktop.Shells;

/// <summary>A place in the shell that an app has.</summary>
public enum ShellPart
{
    /// <summary>What's behind the windows.</summary>
    Desktop,

    /// <summary>What's along the bottom of the screen.</summary>
    Panel,
}

/// <summary>What's done about a part that stopped.</summary>
public enum PartRemedy
{
    /// <summary>The same app is started again.</summary>
    StartAgain,

    /// <summary>The system's own app has the place from now on.</summary>
    Replace,

    /// <summary>Nothing has the place, since the system's own app is the one that keeps stopping.</summary>
    LeaveOut,
}

/// <summary>
/// Decides which app has each part of the shell, and what becomes of one that keeps stopping. It's told what stopped and when, and
/// carries nothing out.
/// </summary>
/// <param name="desktop">The app that has the desktop until another is chosen, by its bundle's path.</param>
/// <param name="panel">The app that has the panel, or <see langword="null"/> for none.</param>
public sealed class ShellParts(string desktop, string? panel)
{
    /// <summary>How many times a part can stop, within <see cref="Within"/>, before something else is tried.</summary>
    public const int MostStops = 3;

    /// <summary>How far back a stop counts.</summary>
    public static readonly TimeSpan Within = TimeSpan.FromMinutes(1);

    private readonly Dictionary<ShellPart, List<TimeSpan>> stops = new() { [ShellPart.Desktop] = [], [ShellPart.Panel] = [] };
    private readonly HashSet<ShellPart> leftOut = [];
    private readonly string ownDesktop = desktop;

    /// <summary>The app that's chosen for the desktop, even while it's left out.</summary>
    public string ChosenDesktop { get; private set; } = desktop;

    /// <summary>The app that should have a part now, or <see langword="null"/> for none.</summary>
    public string? AppFor(ShellPart part) => leftOut.Contains(part) ? null : part == ShellPart.Desktop ? ChosenDesktop : panel;

    /// <summary>Gives the desktop to an app, which starts with nothing held against it.</summary>
    public void ChooseDesktop(string app)
    {
        ArgumentException.ThrowIfNullOrEmpty(app);
        ChosenDesktop = app;
        Forgive(ShellPart.Desktop);
    }

    /// <summary>Counts a part that stopped by itself, or couldn't start, and says what's done about it.</summary>
    /// <param name="now">The time, on a clock that only goes forward.</param>
    public PartRemedy Stopped(ShellPart part, TimeSpan now)
    {
        var times = stops[part];
        times.RemoveAll(time => now - time >= Within);
        times.Add(now);
        if (times.Count < MostStops)
            return PartRemedy.StartAgain;

        times.Clear();
        if (part == ShellPart.Desktop && ChosenDesktop != ownDesktop)
        {
            ChosenDesktop = ownDesktop;
            return PartRemedy.Replace;
        }

        leftOut.Add(part);
        return PartRemedy.LeaveOut;
    }

    /// <summary>Forgets every stop, so what was left out is tried again. What was chosen stays chosen.</summary>
    public void StartOver()
    {
        Forgive(ShellPart.Desktop);
        Forgive(ShellPart.Panel);
    }

    private void Forgive(ShellPart part)
    {
        stops[part].Clear();
        leftOut.Remove(part);
    }
}
