namespace Rhodium.Shell.Sessions;

/// <summary>
/// One slow thing done beside the desktop, such as reading a picture. It runs in turns with whoever ticks it, as commands do, except
/// for what it passes to <see cref="Apart"/>.
/// </summary>
/// <typeparam name="T">What it makes.</typeparam>
public sealed class BackgroundWork<T>
{
    private readonly CommandThread thread;
    private T? result;
    private Exception? failure;

    /// <param name="work">What to do. It begins with the first <see cref="Tick"/>.</param>
    public BackgroundWork(Func<T> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        thread = CommandThread.Start(() =>
        {
            // Nothing under this thread catches for it, and an exception that got out would stop the machine.
            try
            {
                result = work();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        });
    }

    public bool IsFinished { get; private set; }

    /// <summary>What it made, once it has finished.</summary>
    /// <exception cref="InvalidOperationException">It hasn't finished, or it failed, which is the inner exception.</exception>
    public T Result => IsFinished && failure is null
        ? result!
        : throw new InvalidOperationException(IsFinished ? "The work failed." : "The work hasn't finished.", failure);

    /// <summary>Gives it a turn. It has to be ticked until it finishes, or its thread is never used again.</summary>
    /// <returns>Whether it has finished.</returns>
    public bool Tick()
    {
        if (!IsFinished)
            IsFinished = thread.Resume();
        return IsFinished;
    }

    /// <summary>
    /// Does the slow part while the desktop carries on. It mustn't touch files, windows, apps, or anything else that isn't its own.
    /// Called from anywhere but work like this, it only does it.
    /// </summary>
    public static T Apart(Func<T> slow)
    {
        ArgumentNullException.ThrowIfNull(slow);
        return CommandThread.Current is { } thread ? thread.Apart(slow) : slow();
    }
}
