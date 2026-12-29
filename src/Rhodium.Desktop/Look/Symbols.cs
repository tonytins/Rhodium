using Rhodium.Desktop.Drawing;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Look;

/// <summary>The small drawings on buttons, made of lines, so any colour can be put through them.</summary>
internal static class Symbols
{
    /// <summary>How far across each is.</summary>
    public const int Size = 14;

    // Half of how thick a line is.
    private const double Reach = 0.8;

    private static readonly Dictionary<Symbol, TextMask> Drawn = [];

    public static TextMask Get(Symbol symbol)
    {
        if (!Drawn.TryGetValue(symbol, out var mask))
            Drawn[symbol] = mask = Draw(LinesOf(symbol), Size, Size, Reach);
        return mask;
    }

    // Each line is where it starts and where it ends, as x, y, x, y.
    private static double[][] LinesOf(Symbol symbol) => symbol switch
    {
        Symbol.Back => [[9, 2.5, 4.5, 7], [4.5, 7, 9, 11.5]],
        Symbol.Forward => [[5, 2.5, 9.5, 7], [9.5, 7, 5, 11.5]],
        Symbol.Up => [[2.5, 9, 7, 4.5], [7, 4.5, 11.5, 9]],
        Symbol.List => [[2, 3.5, 12, 3.5], [2, 7.5, 12, 7.5], [2, 11.5, 12, 11.5]],
        Symbol.Icons => [.. Square(2.5, 2.5), .. Square(8.5, 2.5), .. Square(2.5, 8.5), .. Square(8.5, 8.5)],
        _ => throw new ArgumentOutOfRangeException(nameof(symbol), symbol, "There's no such symbol."),
    };

    private static double[][] Square(double x, double y) =>
        [[x, y, x + 3, y], [x + 3, y, x + 3, y + 3], [x + 3, y + 3, x, y + 3], [x, y + 3, x, y]];

    /// <summary>Draws lines, each <c>x, y, x, y</c>.</summary>
    /// <param name="reach">Half of how thick they are.</param>
    /// <param name="filled">How many of the first lines go around something that's filled in.</param>
    internal static TextMask Draw(double[][] lines, int width, int height, double reach, int filled = 0)
    {
        var coverage = new byte[width * height];
        for (var index = 0; index < coverage.Length; index++)
        {
            var (x, y) = ((index % width) + 0.5, (index / width) + 0.5);
            var nearest = double.MaxValue;
            foreach (var line in lines)
                nearest = Math.Min(nearest, Distance(x, y, line));
            coverage[index] = IsInside(x, y, lines.AsSpan(0, filled)) ? (byte)255 : (byte)Math.Round(255 * Math.Clamp(reach + 0.5 - nearest, 0, 1));
        }

        return new TextMask(coverage, width, height, 0);
    }

    // A point is inside when going right from it crosses an odd number of lines.
    private static bool IsInside(double x, double y, ReadOnlySpan<double[]> around)
    {
        var isInside = false;
        foreach (var line in around)
        {
            if (line[1] > y != line[3] > y && x < line[0] + ((line[2] - line[0]) * (y - line[1]) / (line[3] - line[1])))
                isInside = !isInside;
        }

        return isInside;
    }

    private static double Distance(double x, double y, double[] line)
    {
        var (across, down) = (line[2] - line[0], line[3] - line[1]);
        var along = Math.Clamp((((x - line[0]) * across) + ((y - line[1]) * down)) / ((across * across) + (down * down)), 0, 1);
        return Math.Sqrt(Math.Pow(x - line[0] - (along * across), 2) + Math.Pow(y - line[1] - (along * down), 2));
    }
}
