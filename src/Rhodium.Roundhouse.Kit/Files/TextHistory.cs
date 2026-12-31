namespace Rhodium.Roundhouse.Files;

/// <summary>What can be undone, and what can be done again. Typing that runs on is one step.</summary>
internal sealed class TextHistory
{
    /// <summary>How long a pause in typing starts a new step.</summary>
    public static readonly TimeSpan Pause = TimeSpan.FromSeconds(1);

    private const int MostSteps = 1000;

    private readonly List<TextEdit> done = [];
    private readonly Stack<TextEdit> undone = new();

    // When the last step was typed, if it was and more can join it.
    private TimeSpan? typedAt;

    public bool CanUndo => done.Count > 0;

    public bool CanRedo => undone.Count > 0;

    public void Add(TextEdit edit, TimeSpan? typed = null)
    {
        undone.Clear();
        if (typed is { } now && typedAt is { } before && now - before < Pause && Joined(done[^1], edit) is { } joined)
        {
            (done[^1], typedAt) = (joined, now);
            return;
        }

        if (done.Count == MostSteps)
            done.RemoveAt(0);
        done.Add(edit);
        typedAt = typed;
    }

    /// <summary>Takes the last step back.</summary>
    /// <returns>The edit to make.</returns>
    public TextEdit Undo()
    {
        var edit = done[^1];
        done.RemoveAt(done.Count - 1);
        undone.Push(edit);
        typedAt = null;
        return edit.Reversed;
    }

    /// <inheritdoc cref="Undo"/>
    public TextEdit Redo()
    {
        var edit = undone.Pop();
        done.Add(edit);
        typedAt = null;
        return edit;
    }

    // Letters after letters, or a deletion next to the last one. A new line starts a new step.
    private static TextEdit? Joined(TextEdit last, TextEdit next)
    {
        if (last.Removed.Length == 0 && next.Removed.Length == 0)
        {
            return next.Start == last.Start + last.Inserted.Length && !next.Inserted.Contains('\n')
                ? last with { Inserted = last.Inserted + next.Inserted }
                : null;
        }

        if (last.Inserted.Length > 0 || next.Inserted.Length > 0)
            return null;
        return next.Start == last.Start ? last with { Removed = last.Removed + next.Removed }
            : next.Start + next.Removed.Length == last.Start ? new TextEdit(next.Start, next.Removed + last.Removed, "")
            : null;
    }
}
