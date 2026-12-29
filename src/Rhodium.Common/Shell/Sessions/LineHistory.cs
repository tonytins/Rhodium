namespace Rhodium.Shell.Sessions;

/// <summary>The lines that were run, which Up and Down go through.</summary>
internal sealed class LineHistory
{
    /// <summary>How many are kept.</summary>
    public const int Most = 500;

    private readonly List<string> lines = [];

    // Which one is shown. Past the last is what was being typed.
    private int at;
    private string typed = "";

    /// <summary>Keeps a line, unless it's blank or the same as the last, and starts again from the newest.</summary>
    public void Add(string line)
    {
        if (!string.IsNullOrWhiteSpace(line) && (lines.Count == 0 || lines[^1] != line))
            lines.Add(line);
        if (lines.Count > Most)
            lines.RemoveAt(0);
        at = lines.Count;
        typed = "";
    }

    public string? Older(string shown)
    {
        if (at == 0)
            return null;
        if (at == lines.Count)
            typed = shown;
        return lines[--at];
    }

    public string? Newer()
    {
        if (at == lines.Count)
            return null;
        at++;
        return at == lines.Count ? typed : lines[at];
    }
}
