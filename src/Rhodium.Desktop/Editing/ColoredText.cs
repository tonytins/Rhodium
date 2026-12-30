using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Editing;

/// <summary>What each part of some output is for, which decides its colour. The words themselves are kept elsewhere.</summary>
internal sealed class ColoredText
{
    // Where each run starts, counted from the first thing ever added, so dropping the oldest doesn't move the rest.
    private readonly List<(long Start, ColorRole? Role)> runs = [];
    private long dropped;
    private long end;

    /// <summary>Says what the next characters are for.</summary>
    public void Add(int length, ColorRole? role)
    {
        if (length == 0)
            return;
        if (runs.Count == 0 || runs[^1].Role != role)
            runs.Add((end, role));
        end += length;
    }

    /// <summary>Forgets the oldest characters.</summary>
    public void Drop(int length)
    {
        dropped += length;
        runs.RemoveRange(0, dropped >= end ? runs.Count : Math.Max(0, RunAt(dropped)));
    }

    /// <summary>The runs within a part of the text, from first to last. What was never coloured is in none of them.</summary>
    public IEnumerable<(int Start, int End, ColorRole? Role)> Within(int start, int length)
    {
        var (from, to) = (start + dropped, Math.Min(start + dropped + length, end));

        // What's typed after the output is past the end, and has wrapped if a line of it starts there.
        if (from >= to)
            yield break;

        for (var index = Math.Max(0, RunAt(from)); index < runs.Count && runs[index].Start < to; index++)
        {
            var stop = index + 1 < runs.Count ? runs[index + 1].Start : end;
            yield return ((int)(Math.Max(from, runs[index].Start) - dropped), (int)(Math.Min(to, stop) - dropped), runs[index].Role);
        }
    }

    // The last run that starts at or before a character, or -1.
    private int RunAt(long character)
    {
        int first = -1, last = runs.Count - 1;
        while (first < last)
        {
            var middle = first + ((last - first + 1) / 2);
            if (runs[middle].Start <= character)
                first = middle;
            else
                last = middle - 1;
        }

        return first;
    }
}
