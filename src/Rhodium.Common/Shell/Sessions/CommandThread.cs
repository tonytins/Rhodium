using System.Diagnostics;

namespace Rhodium.Shell.Sessions;

/// <summary>
/// A thread that a command runs on beside the desktop, a little at a time. It and whoever resumes it take turns, so only one
/// of them ever runs, and nothing they share needs a lock.
/// </summary>
/// <remarks>
/// <para>Cosmos can run two threads at once, but its files can't be used from both: they came back with the wrong
/// contents. The one time both run is <see cref="Apart"/>, for waiting on the network.</para>
/// <para>Cosmos never frees a finished thread's stack, so a thread is kept and used again. There are as many as the most
/// commands that have run at once.</para>
/// </remarks>
internal sealed class CommandThread
{
    // A command that runs a command that runs Lua goes deep, and running out can't be caught.
    private const int StackSize = 1024 * 1024;

    /// <summary>How long a command runs before the desktop gets a turn.</summary>
    private static readonly TimeSpan Slice = TimeSpan.FromMilliseconds(8);

    private static readonly Stack<CommandThread> idle = [];

    [ThreadStatic]
    private static CommandThread? current;

    private readonly object baton = new();
    private Turn turn = Turn.Resumer;
    private Action? work;
    private long started;
    private int holds;

    private CommandThread() => new Thread(Loop, StackSize) { IsBackground = true }.Start();

    private enum Turn
    {
        /// <summary>Whoever resumes it is running, and it's waiting.</summary>
        Resumer,

        /// <summary>It's running, and whoever resumed it is waiting.</summary>
        Command,

        /// <summary>Both are running, and it touches nothing they share.</summary>
        Apart,
    }

    /// <summary>The one this code is running on, or <see langword="null"/> when it isn't on one.</summary>
    public static CommandThread? Current => current;

    /// <summary>Whether it's waiting for something outside the system, so resuming it does nothing yet.</summary>
    public bool IsApart
    {
        get
        {
            lock (baton)
                return turn == Turn.Apart;
        }
    }

    /// <summary>Whether <see cref="Pause"/> does nothing, since the code running can't be left halfway.</summary>
    public bool IsHeld => holds > 0;

    /// <summary>Gives a thread something to do, which begins once it's resumed.</summary>
    /// <param name="work">What to do. Nothing catches what it throws.</param>
    public static CommandThread Start(Action work)
    {
        ArgumentNullException.ThrowIfNull(work);
        CommandThread? thread;
        lock (idle)
            idle.TryPop(out thread);
        thread ??= new CommandThread();
        thread.work = work;
        return thread;
    }

    /// <summary>Lets it run until it pauses, goes apart, or finishes. It isn't to be used again once it has finished.</summary>
    /// <returns>Whether it has finished.</returns>
    public bool Resume()
    {
        lock (baton)
        {
            if (turn == Turn.Apart)
                return false;
            Give(Turn.Command);
            while (turn == Turn.Command)
                Monitor.Wait(baton);
            if (turn == Turn.Apart || work is not null)
                return false;
        }

        lock (idle)
            idle.Push(this);
        return true;
    }

    /// <summary>Lets the desktop have a turn, if the command has had a long enough one. The command calls this itself.</summary>
    public void Pause()
    {
        if (IsHeld || Stopwatch.GetElapsedTime(started) < Slice)
            return;
        lock (baton)
        {
            Give(Turn.Resumer);
            WaitForTurn();
        }
    }

    /// <summary>
    /// Does something slow while the desktop carries on. It mustn't touch files, windows, apps, or anything else that isn't its own.
    /// </summary>
    public T Apart<T>(Func<T> slow)
    {
        ArgumentNullException.ThrowIfNull(slow);
        if (IsHeld)
            return slow();

        lock (baton)
            Give(Turn.Apart);
        try
        {
            return slow();
        }
        finally
        {
            lock (baton)
            {
                turn = Turn.Resumer;
                WaitForTurn();
            }
        }
    }

    /// <summary>
    /// Keeps the desktop waiting until <see cref="Release"/>. It's for code in an interpreter that the desktop can call into too,
    /// such as an app's, which would break if it were left halfway.
    /// </summary>
    public void Hold() => holds++;

    public void Release() => holds--;

    private void Loop()
    {
        current = this;
        lock (baton)
            WaitForTurn();
        while (true)
        {
            work!();
            lock (baton)
            {
                work = null;
                Give(Turn.Resumer);
                WaitForTurn();
            }
        }
    }

    private void Give(Turn to)
    {
        turn = to;
        Monitor.PulseAll(baton);
    }

    private void WaitForTurn()
    {
        while (turn != Turn.Command)
            Monitor.Wait(baton);
        started = Stopwatch.GetTimestamp();
    }
}
