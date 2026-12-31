using Rhodium.Bundles;

namespace Rhodium.Processes;

/// <summary>Where a process is in its life.</summary>
public enum ProcessState
{
    /// <summary>Its startup is running.</summary>
    Starting,

    /// <summary>It started, and hasn't ended.</summary>
    Running,

    /// <summary>It ended without crashing: it quit, was closed, killed, or couldn't start.</summary>
    Exited,

    /// <summary>It ended because its code kept failing.</summary>
    Crashed,
}

/// <summary>How a process ended.</summary>
public enum EndingKind
{
    /// <summary>Someone quit it, such as from its menu.</summary>
    Quit,

    /// <summary>It had nothing left to show, such as when its last window closed.</summary>
    Finished,

    /// <summary>Something closed it on purpose, such as <c>close</c>.</summary>
    Closed,

    /// <summary><c>kill</c> ended it.</summary>
    Killed,

    /// <summary>Its startup failed, so it never ran.</summary>
    FailedToStart,

    /// <summary>Its code kept failing, so the supervisor ended it.</summary>
    Crashed,
}

/// <summary>How a process ended, and why, in words a person can read.</summary>
public sealed record ProcessEnding(EndingKind Kind, string Reason);

/// <summary>
/// A running app, as the <see cref="Supervisor"/> keeps it: an ID that's never reused while Rhodium runs, the app,
/// where it is in its life, and, once it's over, how it ended.
/// </summary>
/// <remarks>
/// Every call into the app's code goes through <see cref="Run"/>, never straight to its interpreter. Today that runs
/// the work at once, on the caller's thread; it's the one place that would change for apps to run on threads of their
/// own.
/// </remarks>
public sealed class AppProcess
{
    private readonly Supervisor supervisor;
    private IDisposable? resources;
    private int depth;

    internal AppProcess(Supervisor supervisor, int id, Bundle bundle, TimeSpan started)
    {
        this.supervisor = supervisor;
        Id = id;
        Bundle = bundle;
        Started = started;
    }

    /// <summary>Its ID: a whole number from 1, counting up, never reused while Rhodium runs.</summary>
    public int Id { get; }

    /// <summary>The app it runs.</summary>
    public Bundle Bundle { get; }

    /// <summary>The app's name, from its <c>Info.xml</c>.</summary>
    public string Name => Bundle.Name;

    /// <summary>
    /// Whether it's started again when it ends, for whoever asks about it. Whoever does that says so here.
    /// </summary>
    public bool IsKept { get; set; }

    /// <summary>When it started, on the supervisor's clock.</summary>
    public TimeSpan Started { get; }

    /// <summary>Where it is in its life.</summary>
    public ProcessState State { get; internal set; } = ProcessState.Starting;

    /// <summary>How it ended, or <see langword="null"/> while it hasn't.</summary>
    public ProcessEnding? Ending { get; internal set; }

    /// <summary>Whether it's starting or running, and hasn't crashed, so its code may be called.</summary>
    public bool IsAlive => State is (ProcessState.Starting or ProcessState.Running) && CrashReason is null;

    /// <summary>Whether its code is running right now; it can't end then.</summary>
    public bool IsBusy => depth > 0;

    /// <summary>What it owns, such as its interpreter, given by <see cref="Attach"/>, or <see langword="null"/>.</summary>
    public IDisposable? Owned => resources;

    /// <summary>
    /// Why it crashed, once its code has failed too often, before the supervisor ends it; it takes no work meanwhile.
    /// </summary>
    public string? CrashReason { get; internal set; }

    /// <summary>How many times its code has failed lately, whether or not that was enough to crash it.</summary>
    public int Failures => Faults.Count;

    /// <summary>When its code last failed, within the supervisor's window.</summary>
    internal List<TimeSpan> Faults { get; } = [];

    /// <summary>
    /// Gives the process what its code set up, such as its interpreter, to be disposed when it ends. One thing at a
    /// time; attaching another replaces it, without disposing the first.
    /// </summary>
    public void Attach(IDisposable owned)
    {
        ArgumentNullException.ThrowIfNull(owned);
        resources = owned;
    }

    /// <summary>Runs work in the app's code, if it's alive.</summary>
    /// <returns>Whether it ran: work for a process that has ended is dropped.</returns>
    public bool Run(Action work)
    {
        ArgumentNullException.ThrowIfNull(work);
        if (!IsAlive)
            return false;

        // One app's code can lead to another's, such as by opening it.
        var outer = supervisor.Current;
        supervisor.Current = this;
        depth++;
        try
        {
            work();
        }
        finally
        {
            depth--;
            supervisor.Current = outer;
        }

        return true;
    }

    /// <summary>Disposes what it owned, once.</summary>
    internal void Release()
    {
        var owned = resources;
        resources = null;
        owned?.Dispose();
    }

    public override string ToString() => $"{Id} {Name} ({State})";
}
