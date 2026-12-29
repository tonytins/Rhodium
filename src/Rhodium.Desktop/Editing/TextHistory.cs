namespace Rhodium.Desktop.Editing;

/// <summary>What kind of edit a change was, which decides whether it joins the step before it.</summary>
internal enum TextChangeKind
{
    /// <summary>A step of its own, such as a paste.</summary>
    Other,

    /// <summary>Typing, which joins the typing before it until a space or a line break ends the step.</summary>
    Typing,

    /// <summary>Backspace or Delete, which joins the deleting before it.</summary>
    Deleting,
}

/// <summary>
/// One edit: at <paramref name="Start"/>, <paramref name="Removed"/> was replaced by <paramref name="Inserted"/>. A history
/// keeps only what changed, not the whole text.
/// </summary>
/// <param name="Before">The selection as it was.</param>
/// <param name="After">The selection it left.</param>
internal readonly record struct TextChange(
    int Start, string Removed, string Inserted, (int Anchor, int Caret) Before, (int Anchor, int Caret) After);

/// <summary>The changes Undo and Redo go through for one piece of text.</summary>
/// <remarks>From VentureOS's TextHistory.</remarks>
internal sealed class TextHistory
{
    /// <summary>How many steps are kept. Older ones are dropped, so the memory they take has an end.</summary>
    public const int MostSteps = 100;

    private readonly List<TextChange> undo = [];
    private readonly List<TextChange> redo = [];

    // The kind of change that can still join the newest step.
    private TextChangeKind joining;

    public bool CanUndo => undo.Count > 0;

    public bool CanRedo => redo.Count > 0;

    public void Clear()
    {
        undo.Clear();
        redo.Clear();
        EndStep();
    }

    /// <summary>Keeps up with text that was added or removed before all of the changes.</summary>
    public void Shift(int distance)
    {
        foreach (var changes in (ReadOnlySpan<List<TextChange>>)[undo, redo])
        {
            for (var index = 0; index < changes.Count; index++)
            {
                var change = changes[index];
                changes[index] = change with
                {
                    Start = change.Start + distance,
                    Before = (change.Before.Anchor + distance, change.Before.Caret + distance),
                    After = (change.After.Anchor + distance, change.After.Caret + distance),
                };
            }
        }
    }

    /// <summary>Makes the next change a step of its own.</summary>
    public void EndStep() => joining = TextChangeKind.Other;

    /// <summary>Keeps a change, and drops what could have been redone.</summary>
    public void Record(TextChange change, TextChangeKind kind)
    {
        redo.Clear();
        if (kind != TextChangeKind.Other && kind == joining && Join(undo[^1], change, kind) is { } joined)
        {
            undo[^1] = joined;
        }
        else
        {
            undo.Add(change);
            if (undo.Count > MostSteps)
                undo.RemoveAt(0);
        }

        // A space ends a step of typing, so Undo takes back a word at a time.
        var endsWord = kind == TextChangeKind.Typing && change.Inserted.Length > 0 && char.IsWhiteSpace(change.Inserted[^1]);
        joining = endsWord ? TextChangeKind.Other : kind;
    }

    /// <summary>Takes the newest step, which can then be redone.</summary>
    public TextChange? Undo() => Move(undo, redo);

    /// <summary>Takes the step that was undone last, which can then be undone again.</summary>
    public TextChange? Redo() => Move(redo, undo);

    private TextChange? Move(List<TextChange> from, List<TextChange> to)
    {
        EndStep();
        if (from.Count == 0)
            return null;

        var change = from[^1];
        from.RemoveAt(from.Count - 1);
        to.Add(change);
        return change;
    }

    private static TextChange? Join(TextChange last, TextChange next, TextChangeKind kind)
    {
        if (kind == TextChangeKind.Typing)
        {
            return next.Removed.Length == 0 && next.Start == last.Start + last.Inserted.Length
                ? last with { Inserted = last.Inserted + next.Inserted, After = next.After }
                : null;
        }

        if (next.Start + next.Removed.Length == last.Start)
            return last with { Start = next.Start, Removed = next.Removed + last.Removed, After = next.After };
        return next.Start == last.Start ? last with { Removed = last.Removed + next.Removed, After = next.After } : null;
    }
}
