using Rhodium.Desktop.Drawing;

namespace Rhodium.Desktop.Views;

/// <summary>A line as it's shown: where it starts in the text, and how much of the text is on it, without its line break.</summary>
internal readonly record struct FlowLine(int Start, int Length)
{
    public int End => Start + Length;
}

/// <summary>
/// Text that can be edited, wrapped to a width. Unlike <see cref="TextLines"/>, it knows which characters are on each line,
/// spaces included, so the caret has somewhere to be.
/// </summary>
internal sealed class TextFlow
{
    private readonly ITypeface typeface;
    private readonly int size;
    private readonly int width;
    private readonly List<FlowLine> lines;

    /// <param name="previous">
    /// How it was wrapped before. Only the paragraphs between the first change and the last are wrapped again, so typing in a long
    /// text, or adding to its end, doesn't take longer the longer it is.
    /// </param>
    public TextFlow(string text, int width, int size, ITypeface typeface, TextFlow? previous = null)
    {
        Text = text;
        this.typeface = typeface;
        this.size = size;
        this.width = Math.Max(1, width);

        var isSameShape = previous is not null && (previous.width, previous.size, previous.typeface) == (this.width, size, typeface);
        if (!isSameShape)
        {
            lines = [];
            Wrap(0, text.Length + 1);
            return;
        }

        var old = previous!.Text;
        if (old == text)
        {
            lines = previous.lines;
            return;
        }

        // What's the same at the start, up to where a paragraph starts.
        var start = text.AsSpan().CommonPrefixLength(old);
        start = start == 0 ? 0 : text.LastIndexOf('\n', start - 1) + 1;

        // What's the same at the end, from where one does. One past the text means that nothing is.
        var most = Math.Min(text.Length, old.Length) - start;
        var same = 0;
        while (same < most && text[^(same + 1)] == old[^(same + 1)])
            same++;
        var end = same == 0 ? -1 : text.IndexOf('\n', text.Length - same);
        end = end < 0 ? text.Length + 1 : end + 1;

        lines = new List<FlowLine>(previous.lines.Count + 1);
        lines.AddRange(previous.lines.GetRange(0, start == 0 ? 0 : previous.LineOf(start)));
        Wrap(start, end);
        if (end > text.Length)
            return;
        var moved = text.Length - old.Length;
        for (var line = previous.LineOf(end - moved); line < previous.lines.Count; line++)
            lines.Add(previous.lines[line] with { Start = previous.lines[line].Start + moved });
    }

    public string Text { get; }

    public IReadOnlyList<FlowLine> Lines => lines;

    /// <summary>The line a position is on. One where the text wraps is on the line below.</summary>
    public int LineOf(int position)
    {
        int first = 0, last = lines.Count - 1;
        while (first < last)
        {
            var middle = (first + last + 1) / 2;
            if (lines[middle].Start <= position)
                first = middle;
            else
                last = middle - 1;
        }

        return first;
    }

    /// <summary>How far across its line a position is.</summary>
    public int XOf(int position)
    {
        var line = lines[LineOf(position)];
        return typeface.Measure(Text[line.Start..Math.Min(position, line.End)], size);
    }

    /// <summary>The position nearest to a point on a line.</summary>
    public int PositionAt(int line, int x)
    {
        var on = lines[Math.Clamp(line, 0, lines.Count - 1)];
        var position = on.Start + Nearest(Text.Substring(on.Start, on.Length), x, size, typeface);

        // Past the end of a line that wraps is the start of the next, so it stops at the last character here.
        var wraps = on.End < Text.Length && Text[on.End] != '\n';
        return wraps && position == on.End && on.Length > 0 ? position - 1 : position;
    }

    /// <summary>How many characters are before the gap nearest to <paramref name="x"/>.</summary>
    public static int Nearest(string text, int x, int size, ITypeface typeface)
    {
        int before = 0, after = text.Length;
        while (after - before > 1)
        {
            var middle = (before + after) / 2;
            if (typeface.Measure(text[..middle], size) <= x)
                before = middle;
            else
                after = middle;
        }

        var left = typeface.Measure(text[..before], size);
        var right = typeface.Measure(text[..after], size);
        return x - left < right - x ? before : after;
    }

    // Wraps the paragraphs from one that starts at a position up to one that starts at another.
    private void Wrap(int start, int end)
    {
        while (start < end)
        {
            var stop = Text.IndexOf('\n', start);
            if (stop < 0)
                stop = Text.Length;
            WrapParagraph(Text[start..stop], start);
            start = stop + 1;
        }
    }

    private void WrapParagraph(string paragraph, int at)
    {
        var start = 0;
        while (Fitting(paragraph, start) is var fits && start + fits < paragraph.Length)
        {
            // A space that doesn't fit stays at the end of its line, where it can't be seen.
            var space = paragraph.LastIndexOf(' ', start + fits, fits + 1);
            var length = space >= start ? space + 1 - start : fits;
            lines.Add(new FlowLine(at + start, length));
            start += length;
        }

        lines.Add(new FlowLine(at + start, paragraph.Length - start));
    }

    // It looks a little further each time, since measuring all of a long paragraph for every line of it would be slow.
    private int Fitting(string paragraph, int start)
    {
        var left = paragraph.Length - start;
        int fits = 0, over = Math.Min(left, 64);
        while (typeface.Measure(paragraph.Substring(start, over), size) <= width)
        {
            fits = over;
            if (over == left)
                return left;
            over = Math.Min(left, over * 2);
        }

        while (over - fits > 1)
        {
            var middle = (fits + over) / 2;
            if (typeface.Measure(paragraph.Substring(start, middle), size) <= width)
                fits = middle;
            else
                over = middle;
        }

        if (fits > 1 && char.IsHighSurrogate(paragraph[start + fits - 1]))
            fits--;

        // Something has to go on every line, however narrow it is.
        return Math.Max(fits, char.IsHighSurrogate(paragraph[start]) && left > 1 ? 2 : 1);
    }
}
