namespace Rhodium.Kernel.Desktop;

/// <summary>How long one kind of frame takes, for the serial log, since nobody can see the difference in a picture.</summary>
internal sealed class FrameTimes(string name)
{
    private int count;
    private double total;
    private double longest;

    /// <summary>Counts a frame that began at a <see cref="Stopwatch"/> time.</summary>
    public void Add(long started)
    {
        var time = Stopwatch.GetElapsedTime(started).TotalMilliseconds;
        count++;
        total += time;
        longest = Math.Max(longest, time);
    }

    public override string ToString() =>
        count == 0 ? $"{name}: none" : $"{name}: {count}, {total / count:0.0} ms on average, {longest:0.0} at most";
}
