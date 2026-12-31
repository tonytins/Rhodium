namespace Rhodium.Roundhouse.Files;

/// <summary>One stretch of a text replaced by another.</summary>
/// <param name="Start">Where it starts, which is the same before and after.</param>
public readonly record struct TextEdit(int Start, string Removed, string Inserted)
{
    /// <summary>The same edit, the other way.</summary>
    public TextEdit Reversed => new(Start, Inserted, Removed);

    public string ApplyTo(string text) => string.Concat(text.AsSpan(0, Start), Inserted, text.AsSpan(Start + Removed.Length));

    /// <summary>The shortest edit that makes one text into another.</summary>
    public static TextEdit Between(string before, string after)
    {
        ArgumentNullException.ThrowIfNull(before);
        ArgumentNullException.ThrowIfNull(after);
        var shorter = Math.Min(before.Length, after.Length);
        var start = 0;
        while (start < shorter && before[start] == after[start])
            start++;
        if (start > 0 && char.IsHighSurrogate(before[start - 1]))
            start--;

        var end = 0;
        while (end < shorter - start && before[^(end + 1)] == after[^(end + 1)])
            end++;
        if (end > 0 && char.IsLowSurrogate(before[^end]))
            end--;
        return new TextEdit(start, before[start..^end], after[start..^end]);
    }
}
