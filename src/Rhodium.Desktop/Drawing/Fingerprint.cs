namespace Rhodium.Desktop.Drawing;

/// <summary>
/// Sums up values in one number, so that two lots can be compared without keeping either. Different ones give the same number about once
/// in 18 quintillion.
/// </summary>
internal readonly record struct Fingerprint(ulong Value)
{
    private static long made;

    /// <summary>A number nothing else has been given, for something that's too large to sum up and never changes, such as a picture.</summary>
    public static long Next() => Interlocked.Increment(ref made);

    /// <summary>This with another value after it. The order counts.</summary>
    public Fingerprint With(ulong value)
    {
        var mixed = (Value ^ value) * 0x9E3779B97F4A7C15;
        return new(mixed ^ (mixed >> 32));
    }

    public Fingerprint With(int first, int second) => With(((ulong)(uint)first << 32) | (uint)second);

    public Fingerprint With(Rect area) => With(area.X, area.Y).With(area.Width, area.Height);
}
