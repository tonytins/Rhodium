namespace Rhodium.Desktop.Drawing;

/// <summary>How a shadow fades across its edge, worked out once for each blur, since a frame asks for it thousands of times.</summary>
internal sealed class ShadowEdge
{
    // All of the shadow, in the units the table is in.
    private const int Whole = 1 << 16;

    private readonly int reach;
    private readonly int[] inside;

    /// <param name="blur">How gradually it fades. More than three times that from the edge, there's none or all of it.</param>
    public ShadowEdge(int blur)
    {
        reach = 3 * blur;
        inside = new int[2 * reach];
        for (var index = 0; index < inside.Length; index++)
            inside[index] = (int)Math.Round(Whole * Below((index - reach + 0.5) / blur));
    }

    /// <summary>How dark it is at a point between two edges, from 0 to 255.</summary>
    public byte Between(int position, int start, int end) =>
        (byte)(((255 * (Inside(position - start) - Inside(position - end))) + (Whole / 2)) / Whole);

    private int Inside(int past) => past < -reach ? 0 : past >= reach ? Whole : inside[past + reach];

    // How much of a bell curve is below a point, to within one part in ten thousand, which .NET has no function for.
    private static double Below(double point)
    {
        var step = 1 / (1 + (0.33267 * Math.Abs(point)));
        var tail = Math.Exp(-point * point / 2) / Math.Sqrt(2 * Math.PI)
            * step * (0.4361836 + (step * (-0.1201676 + (step * 0.9372980))));
        return point >= 0 ? 1 - tail : tail;
    }
}
