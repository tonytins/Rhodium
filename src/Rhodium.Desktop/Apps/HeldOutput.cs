using Rhodium.Shell;

namespace Rhodium.Desktop.Apps;

/// <summary>
/// Keeps what apps write while the desktop shows, since the console would draw over it, until there's a prompt to show it
/// at. A chatty app can't fill the memory: past the limit, the oldest lines go.
/// </summary>
public sealed class HeldOutput : IShellOutput
{
    /// <summary>How many lines are kept.</summary>
    public const int Capacity = 200;

    private readonly Queue<string> lines = [];
    private int dropped;

    /// <summary>The lines that are kept, oldest first.</summary>
    public IReadOnlyCollection<string> Lines => lines;

    /// <summary>Told of each line as it's written, for whoever wants them now.</summary>
    public event Action<string>? Written;

    public void WriteLine(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (lines.Count == Capacity)
        {
            lines.Dequeue();
            dropped++;
        }

        lines.Enqueue(text);
        Written?.Invoke(text);
    }

    public void Clear()
    {
        lines.Clear();
        dropped = 0;
    }

    /// <summary>Writes what was kept, and starts over.</summary>
    public void PassTo(IShellOutput output)
    {
        ArgumentNullException.ThrowIfNull(output);
        if (dropped > 0)
            output.WriteLine($"({dropped} earlier lines aren't shown.)");
        foreach (var line in lines)
            output.WriteLine(line);
        Clear();
    }
}
