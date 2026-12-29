using Rhodium.Interface.Documents;

namespace Rhodium.Shell.Sessions;

/// <summary>
/// A shell an app opened. It has its own folder and history, runs a line at a time beside the desktop, and says what's printed
/// as it's printed. It knows nothing of how that's shown.
/// </summary>
public sealed class ShellSession
{
    private readonly ShellSessions sessions;
    private readonly LineHistory history = new();
    private ShellRun? run;
    private bool isClosed;

    internal ShellSession(ShellSessions sessions, string directory)
    {
        this.sessions = sessions;
        Directory = directory;
    }

    /// <summary>Told what a command printed. Each line ends with a line break.</summary>
    public Action<IReadOnlyList<OutputPart>>? Printed { get; init; }

    /// <summary>Told that a command cleared the screen, before anything it printed since.</summary>
    public Action? Cleared { get; init; }

    /// <summary>Told that the line has finished, and whether it was stopped.</summary>
    public Action<bool>? Finished { get; init; }

    /// <summary>Its current folder.</summary>
    public string Directory { get; private set; }

    /// <summary>The line that's running, or <see langword="null"/>.</summary>
    public string? Running => run?.Line;

    /// <summary>Runs a line, starting the next time the sessions have a turn.</summary>
    /// <returns>Why it can't, or <see langword="null"/>.</returns>
    public string? Run(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        if (isClosed)
            return "the shell is closed";
        if (run is not null)
            return "a command is already running";
        if (sessions.IsFull)
            return $"{ShellSessions.MostRunning} commands are already running";

        history.Add(line);
        run = sessions.Start(this, line, Directory);
        return null;
    }

    /// <summary>
    /// Stops the line that's running. One that's waiting on the network can't be reached, so it's left to finish out of sight,
    /// and the session is free at once.
    /// </summary>
    public void Stop()
    {
        if (run is not { } stopping)
            return;
        stopping.Stop();
        if (!stopping.IsWaiting)
            return;

        run = null;
        Printed?.Invoke([new OutputPart(ShellRun.Interrupted + "\n", ColorRole.Warning)]);
        Finished?.Invoke(true);
    }

    /// <summary>The line before the one that's shown, or <see langword="null"/> at the oldest.</summary>
    /// <param name="shown">What's shown now, which comes back after the newest.</param>
    public string? Older(string shown) => history.Older(shown);

    /// <summary>The line after the one that's shown, or <see langword="null"/> when there's none.</summary>
    public string? Newer() => history.Newer();

    /// <summary>Finishes the last word of a line, as far as there's only one way to.</summary>
    /// <returns>The line, and the names it could be when nothing could be added.</returns>
    public (string Line, IReadOnlyList<OutputPart> Choices) Complete(string line) =>
        Completion.Complete(line, Directory, sessions.Commands, sessions.Root);

    /// <summary>Stops what's running, and says nothing more.</summary>
    public void Close()
    {
        isClosed = true;
        run?.Stop();
        run = null;
    }

    /// <summary>Passes on what a run did in its turn.</summary>
    /// <param name="directory">The folder it's in now.</param>
    internal void Report(ShellRun from, string directory)
    {
        // It was left behind, so nobody is waiting for it.
        if (from != run)
            return;

        // Each of these is an app's code, which can stop the run, or close the session.
        if (from.HasCleared)
            Cleared?.Invoke();
        var printed = from.TakeLines();
        if (printed.Count > 0 && from == run)
            Printed?.Invoke(printed);
        if (!from.IsFinished || from != run)
            return;

        run = null;
        Directory = directory;
        Finished?.Invoke(from.WasStopped);
    }
}
