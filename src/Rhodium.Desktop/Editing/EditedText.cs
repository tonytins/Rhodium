namespace Rhodium.Desktop.Editing;

/// <summary>
/// Text being edited: what it says, where the caret is, what's selected, and what can be undone. Fields and areas both use
/// it, so they select, type over, and delete alike.
/// </summary>
/// <remarks>
/// <para>The selection is between where it started, <see cref="Anchor"/>, and <see cref="Caret"/>. When they're the same,
/// nothing is selected. Neither is ever between the two halves of one character.</para>
/// <para>From VentureOS's TextCursor.</para>
/// </remarks>
internal sealed class EditedText(string text, int maximumLength)
{
    private readonly TextHistory history = new();

    public string Text { get; private set; } = text;

    /// <summary>Where what can be edited starts. What's before it is only read, and this only changes as that does.</summary>
    public int Start { get; private set; }

    /// <summary>The part that can be edited.</summary>
    public string Typed => Text[Start..];

    /// <summary>Where typing goes.</summary>
    public int Caret { get; private set; }

    public int Anchor { get; private set; }

    public bool HasSelection => Anchor != Caret;

    public int SelectionStart => Math.Min(Anchor, Caret);

    public int SelectionEnd => Math.Max(Anchor, Caret);

    public string Selected => Text[SelectionStart..SelectionEnd];

    /// <summary>Whether some of what's selected can't be changed.</summary>
    public bool IsSelectionFixed => HasSelection && SelectionStart < Start;

    public bool CanUndo => history.CanUndo;

    public bool CanRedo => history.CanRedo;

    /// <summary>Replaces what can be edited, from code. What came before can't be undone.</summary>
    public void Set(string value)
    {
        Text = string.Concat(Text.AsSpan(0, Start), value);
        history.Clear();
        (Anchor, Caret) = (Whole(Anchor), Whole(Caret));
    }

    /// <summary>Adds to the end of what's only read. The caret and any selection stay on the characters they were on.</summary>
    public void AddFixed(string value)
    {
        // A selection that's all in what's read doesn't grow because more came after it.
        var isApart = HasSelection && SelectionEnd <= Start;
        Text = Text.Insert(Start, value);
        if (!isApart)
            (Anchor, Caret) = (Moved(Anchor), Moved(Caret));
        Start += value.Length;
        history.Shift(value.Length);

        int Moved(int position) => position >= Start ? position + value.Length : position;
    }

    /// <summary>Removes the start of what's only read.</summary>
    public void DropFixed(int length)
    {
        length = Math.Min(length, Start);
        Text = Text[length..];
        Start -= length;
        (Anchor, Caret) = (Math.Max(0, Anchor - length), Math.Max(0, Caret - length));
        if (!HasSelection)
            Anchor = Caret = Math.Max(Caret, Start);
        history.Shift(-length);
    }

    /// <summary>Moves the caret, which stays in what can be edited unless it's selecting.</summary>
    /// <param name="extend">Whether what's between here and there is selected.</param>
    public void MoveTo(int position, bool extend)
    {
        if (extend)
            Extend(position);
        else
            Point(Math.Max(position, Start));
    }

    /// <summary>Puts the caret anywhere, to start selecting from.</summary>
    public void Point(int position)
    {
        Anchor = Caret = Whole(position);
        history.EndStep();
    }

    public void SelectAll()
    {
        Point(0);
        Extend(Text.Length);
    }

    /// <summary>Selects the word at a position, or the run of anything else.</summary>
    public void SelectWord(int position)
    {
        if (Text.Length == 0)
            return;

        var on = Math.Min(Whole(position), Text.Length - 1);
        var kind = KindOf(Text[on]);
        var (start, end) = (on, on);
        while (start > 0 && KindOf(Text[start - 1]) == kind)
            start--;
        while (end < Text.Length && KindOf(Text[end]) == kind)
            end++;
        Point(start);
        Extend(end);
    }

    /// <summary>One character left, or to the start of a selection that isn't being extended.</summary>
    public void Left(bool extend) => MoveTo(HasSelection && !extend ? SelectionStart : Before(Caret), extend);

    /// <summary>One character right, or to the end of a selection that isn't being extended.</summary>
    public void Right(bool extend) => MoveTo(HasSelection && !extend ? SelectionEnd : After(Caret), extend);

    /// <summary>To the start of a word.</summary>
    public void WordLeft(bool extend)
    {
        var position = Caret;
        while (position > 0 && KindOf(Text[position - 1]) != CharacterKind.Word)
            position--;
        while (position > 0 && KindOf(Text[position - 1]) == CharacterKind.Word)
            position--;
        MoveTo(position, extend);
    }

    /// <summary>To the end of a word.</summary>
    public void WordRight(bool extend)
    {
        var position = Caret;
        while (position < Text.Length && KindOf(Text[position]) != CharacterKind.Word)
            position++;
        while (position < Text.Length && KindOf(Text[position]) == CharacterKind.Word)
            position++;
        MoveTo(position, extend);
    }

    /// <summary>Puts text in place of the selection, or as much of it as there's room for.</summary>
    /// <returns>Whether anything changed.</returns>
    public bool Insert(string value, TextChangeKind kind = TextChangeKind.Other)
    {
        LeaveFixed();
        var room = Math.Max(0, maximumLength - (Text.Length - Start - (SelectionEnd - SelectionStart)));
        if (value.Length > room)
            value = value[..(room > 0 && char.IsHighSurrogate(value[room - 1]) ? room - 1 : room)];
        return value.Length > 0 && Replace(SelectionStart, SelectionEnd, value, kind);
    }

    /// <summary>Replaces all of it as one step, whatever its length.</summary>
    /// <returns>Whether anything changed.</returns>
    public bool ReplaceAll(string value) => Typed != value && Replace(Start, Text.Length, value, TextChangeKind.Other);

    /// <summary>Removes the selection, or the character before the caret.</summary>
    /// <returns>Whether anything changed.</returns>
    public bool DeleteBackward()
    {
        LeaveFixed();
        return HasSelection ? DeleteSelection() : Replace(Math.Max(Start, Before(Caret)), Caret, "", TextChangeKind.Deleting);
    }

    /// <summary>Removes the selection, or the character after the caret.</summary>
    /// <returns>Whether anything changed.</returns>
    public bool DeleteForward()
    {
        LeaveFixed();
        return HasSelection ? DeleteSelection() : Replace(Caret, After(Caret), "", TextChangeKind.Deleting);
    }

    /// <summary>Removes the selection, unless some of it can't be changed.</summary>
    /// <returns>Whether anything changed.</returns>
    public bool DeleteSelection() => !IsSelectionFixed && Replace(SelectionStart, SelectionEnd, "", TextChangeKind.Other);

    /// <returns>Whether there was anything to undo.</returns>
    public bool Undo()
    {
        if (history.Undo() is not { } change)
            return false;
        Text = Text.Remove(change.Start, change.Inserted.Length).Insert(change.Start, change.Removed);
        (Anchor, Caret) = change.Before;
        return true;
    }

    /// <returns>Whether there was anything to redo.</returns>
    public bool Redo()
    {
        if (history.Redo() is not { } change)
            return false;
        Text = Text.Remove(change.Start, change.Removed.Length).Insert(change.Start, change.Inserted);
        (Anchor, Caret) = change.After;
        return true;
    }

    private void Extend(int position)
    {
        Caret = Whole(position);
        history.EndStep();
    }

    // Typing while something that can't be changed is selected goes to the end, rather than being lost.
    private void LeaveFixed()
    {
        if (SelectionStart < Start)
            Point(Text.Length);
    }

    private bool Replace(int start, int end, string value, TextChangeKind kind)
    {
        if (start == end && value.Length == 0)
            return false;

        var before = (Anchor, Caret);
        var removed = Text[start..end];
        Text = string.Concat(Text.AsSpan(0, start), value, Text.AsSpan(end));
        Anchor = Caret = start + value.Length;
        history.Record(new TextChange(start, removed, value, before, (Anchor, Caret)), kind);
        return true;
    }

    private int Before(int position) => Whole(position - 1);

    private int After(int position)
    {
        position = Math.Min(Text.Length, position + 1);
        return Whole(position) < position ? position + 1 : position;
    }

    // Two halves can make one character, and nothing may come between them.
    private int Whole(int position)
    {
        position = Math.Clamp(position, 0, Text.Length);
        var isBetween = position > 0 && position < Text.Length
            && char.IsHighSurrogate(Text[position - 1]) && char.IsLowSurrogate(Text[position]);
        return isBetween ? position - 1 : position;
    }

    private enum CharacterKind
    {
        Word,
        Space,
        Other,
    }

    private static CharacterKind KindOf(char character) =>
        char.IsLetterOrDigit(character) || character == '_' || char.IsSurrogate(character) ? CharacterKind.Word
        : char.IsWhiteSpace(character) ? CharacterKind.Space
        : CharacterKind.Other;
}
