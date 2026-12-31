using Rhodium.Bundles;

namespace Rhodium.Processes;

/// <summary>
/// Starts, keeps, and ends apps' processes: the one place that knows which apps are running, and that says when one
/// ended, and why. Opening, closing, quitting, and killing all go through it, and it ends an app whose code keeps failing.
/// Whether one is started again is up to whoever needs it running.
/// </summary>
/// <remarks>
/// <para>It doesn't read bundles or run Lua itself: whoever starts a process hands it the startup to run, which sets up
/// the app's code and attaches it with <see cref="AppProcess.Attach"/>. <see cref="Started"/> and <see cref="Ended"/>
/// are raised after the table has changed, so a listener sees it as it now is.</para>
/// <para>A crash is never ended in the middle of the app's code, or of whatever called it, such as a command
/// it registered: <see cref="ReportFault"/> marks it, the process takes no more work, and
/// <see cref="Tick"/> ends it, so whoever drives the system calls it regularly: the shell after each command.</para>
/// </remarks>
/// <param name="clock">The time, on a clock that only goes forward.</param>
public sealed class Supervisor(Func<TimeSpan> clock)
{
    /// <summary>How many failures of an app's code, within <see cref="FaultWindow"/>, crash it.</summary>
    public const int FaultsToCrash = 3;

    /// <summary>How far back failures count toward a crash.</summary>
    public static readonly TimeSpan FaultWindow = TimeSpan.FromMinutes(1);

    private readonly List<AppProcess> processes = [];
    private int lastId;

    /// <summary>Raised when a process has started.</summary>
    public event Action<AppProcess>? Started;

    /// <summary>Raised when a process has ended, with <see cref="AppProcess.Ending"/> saying how.</summary>
    public event Action<AppProcess>? Ended;

    /// <summary>The time now, on the supervisor's clock.</summary>
    public TimeSpan Now => clock();

    /// <summary>
    /// The process whose code is running right now, or <see langword="null"/>. What's written meanwhile is its doing. An app's
    /// code is never left halfway, so it's never out of date.
    /// </summary>
    public AppProcess? Current { get; internal set; }

    /// <summary>The processes that are starting or running, oldest first.</summary>
    public IReadOnlyList<AppProcess> Processes => processes;

    /// <summary>A process by its ID, or <see langword="null"/>.</summary>
    public AppProcess? Find(int id)
    {
        foreach (var process in processes)
        {
            if (process.Id == id)
                return process;
        }

        return null;
    }

    /// <summary>The process running an app, by its identifier, or <see langword="null"/>.</summary>
    public AppProcess? FindApp(string identifier)
    {
        ArgumentNullException.ThrowIfNull(identifier);
        foreach (var process in processes)
        {
            if (process.Bundle.Identifier == identifier)
                return process;
        }

        return null;
    }

    /// <summary>Starts a process for an app, running its startup in it.</summary>
    /// <param name="startup">
    /// Sets up the app's code and runs it, attaching what it set up to the process; it gives why the app couldn't
    /// start, or <see langword="null"/> when it did.
    /// </param>
    /// <returns>The process, running, or ended as <see cref="EndingKind.FailedToStart"/> with the reason.</returns>
    /// <exception cref="InvalidOperationException">The app is already running.</exception>
    public AppProcess Start(Bundle app, Func<AppProcess, string?> startup)
    {
        ArgumentNullException.ThrowIfNull(app);
        ArgumentNullException.ThrowIfNull(startup);
        if (FindApp(app.Identifier) is { } running)
            throw new InvalidOperationException($"{app.Name} is already running, as process {running.Id}.");

        AppProcess process = new(this, ++lastId, app, clock());
        processes.Add(process);

        string? problem;
        try
        {
            problem = startup(process);
        }
        catch (Exception exception)
        {
            // The supervisor is a boundary: whatever a startup throws ends that process, never the caller.
            problem = $"{app.Name} failed while starting ({exception.GetType().Name}): {exception.Message}";
        }

        if (problem is not null)
        {
            Finish(process, new ProcessEnding(EndingKind.FailedToStart, problem), ProcessState.Exited);
            return process;
        }

        process.State = ProcessState.Running;
        Started?.Invoke(process);
        return process;
    }

    /// <summary>Ends a process, disposing what it set up, which closes its windows.</summary>
    /// <returns>Whether it ended now: a process that had already ended is left as it was.</returns>
    /// <exception cref="InvalidOperationException">Its code is running; a process can't end from inside itself.</exception>
    public bool End(AppProcess process, EndingKind kind, string reason)
    {
        ArgumentNullException.ThrowIfNull(process);
        ArgumentNullException.ThrowIfNull(reason);
        if (!processes.Contains(process) || process.State is ProcessState.Exited or ProcessState.Crashed)
            return false;
        if (process.IsBusy)
            throw new InvalidOperationException($"{process.Name} can't end while its own code is running.");

        Finish(process, new ProcessEnding(kind, reason), kind == EndingKind.Crashed ? ProcessState.Crashed : ProcessState.Exited);
        return true;
    }

    /// <summary>
    /// Records that a running process's code failed: an error escaped it, or it ran past its time. The
    /// <see cref="FaultsToCrash"/>th within <see cref="FaultWindow"/> crashes it: it takes no more work, and the next
    /// <see cref="Tick"/> ends it.
    /// </summary>
    public void ReportFault(AppProcess process)
    {
        ArgumentNullException.ThrowIfNull(process);
        if (process.State != ProcessState.Running || process.CrashReason is not null)
            return;

        var now = clock();
        var faults = process.Faults;
        faults.RemoveAll(time => now - time >= FaultWindow);
        faults.Add(now);
        if (faults.Count >= FaultsToCrash)
        {
            process.CrashReason =
                $"{process.Name} crashed: its code failed {faults.Count} times within a minute.";
        }
    }

    /// <summary>Ends the processes that crashed since the last tick.</summary>
    /// <returns>Whether any did.</returns>
    public bool Tick()
    {
        var changed = false;
        for (var index = processes.Count - 1; index >= 0; index--)
        {
            var process = processes[index];
            if (process.CrashReason is { } reason && !process.IsBusy)
            {
                Finish(process, new ProcessEnding(EndingKind.Crashed, reason), ProcessState.Crashed);
                changed = true;
            }
        }

        return changed;
    }

    private void Finish(AppProcess process, ProcessEnding ending, ProcessState state)
    {
        // Marked over first, so nothing the release sets off calls back into the app's code.
        process.State = state;
        process.Ending = ending;
        processes.Remove(process);
        process.Release();
        Ended?.Invoke(process);
    }
}
