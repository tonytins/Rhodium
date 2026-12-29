using System.Text;

namespace Rhodium.Shell.Sessions;

/// <summary>One line running in a session: its thread, what it has printed, and whether it was told to stop.</summary>
internal sealed class ShellRun : IColoredOutput
{
    /// <summary>
    /// The most lines that wait to be shown. A command can print faster than anyone can read, and past this the oldest go.
    /// </summary>
    public const int MostWaiting = 2000;

    /// <summary>What someone sees when they stopped it.</summary>
    public const string Interrupted = "Interrupted.";

    private readonly Queue<IReadOnlyList<OutputPart>> lines = [];
    private readonly Func<string?> consoleInterruption;
    private readonly Func<IShellOutput?> after;
    private readonly CommandThread thread;
    private bool isStopped;

    /// <param name="consoleInterruption">What stops code that can't be paused, since nobody can press Stop meanwhile.</param>
    /// <param name="after">Where what's written once it's over goes, or <see langword="null"/> for nowhere.</param>
    /// <param name="run">Runs the line. It begins once this is resumed.</param>
    public ShellRun(string line, Func<string?> consoleInterruption, Func<IShellOutput?> after, Action run)
    {
        this.after = after;
        Line = line;
        this.consoleInterruption = consoleInterruption;
        thread = CommandThread.Start(() => Run(run));
    }

    public string Line { get; }

    public bool IsFinished { get; private set; }

    /// <summary>Whether someone stopped it.</summary>
    public bool WasStopped => isStopped;

    /// <summary>Whether it's waiting for something outside the system, so it has no use for more time.</summary>
    public bool IsWaiting => !IsFinished && thread.IsApart;

    /// <summary>Whether the screen was cleared before the lines that are waiting.</summary>
    public bool HasCleared { get; private set; }

    /// <summary>Whether the code asking is this command's.</summary>
    public bool IsHere => CommandThread.Current == thread;

    /// <summary>Lets it run for a moment.</summary>
    public void Resume()
    {
        if (!IsFinished)
            IsFinished = thread.Resume();
    }

    /// <summary>Tells it to stop, which it does the next time it's resumed.</summary>
    public void Stop() => isStopped = true;

    /// <summary>Why it should stop, or <see langword="null"/>. It's asked often, which is when the desktop gets its turn.</summary>
    public string? Interruption()
    {
        if (!isStopped)
        {
            if (thread.IsHeld)
                return consoleInterruption();
            thread.Pause();
        }

        return isStopped ? Interrupted : null;
    }

    public void WriteLine(string text) => WriteLine([new OutputPart(text ?? "")]);

    public void WriteLine(IReadOnlyList<OutputPart> parts)
    {
        // An app it opened keeps this as its output for as long as it's open.
        if (IsFinished)
        {
            after()?.WriteParts(parts);
            return;
        }

        if (lines.Count == MostWaiting)
            lines.Dequeue();
        lines.Enqueue(parts);
    }

    public void Clear()
    {
        if (IsFinished)
            return;
        lines.Clear();
        HasCleared = true;
    }

    /// <summary>Takes what it has printed, a line break after each line, with neighbours that look the same joined.</summary>
    public IReadOnlyList<OutputPart> TakeLines()
    {
        HasCleared = false;
        List<OutputPart> taken = [];
        StringBuilder text = new();
        Interface.Documents.ColorRole? role = null;
        foreach (var line in lines)
        {
            foreach (var part in line)
            {
                if (part.Role != role)
                    Finish();
                role = part.Role;
                text.Append(part.Text);
            }

            text.Append('\n');
        }

        lines.Clear();
        Finish();
        return taken;

        void Finish()
        {
            if (text.Length > 0)
                taken.Add(new OutputPart(text.ToString(), role));
            text.Clear();
        }
    }

    // Nothing under this thread catches for it, and an exception that got out would stop the machine.
    private void Run(Action run)
    {
        try
        {
            run();
        }
        catch (Exception exception)
        {
            this.WriteWarning($"Command failed ({exception.GetType().Name}): {exception.Message}");
        }
    }
}
