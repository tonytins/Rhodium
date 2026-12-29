using Rhodium.Desktop.Drawing;

namespace Rhodium.Desktop.Look;

/// <summary>The bell at the end of the menu bar: an outline, or filled in when there's something new.</summary>
internal static class Bell
{
    public const int Width = 14;
    public const int Height = 15;

    private const double Reach = 0.7;

    // Its left side from the top, the bottom, and its right side back up. Each curve is four points.
    private static readonly double[][] Sides =
    [
        [7, 1.5, 4.4, 1.5, 3, 3.4, 3, 5.8], [3, 5.8, 3, 8.8, 1.3, 9.5, 1.3, 11],
        [1.3, 11, 5, 11, 9, 11, 12.7, 11],
        [12.7, 11, 12.7, 9.5, 11, 8.8, 11, 5.8], [11, 5.8, 11, 3.4, 9.6, 1.5, 7, 1.5],
    ];

    private static readonly double[] Clapper = [5.3, 13.2, 6.4, 14.1, 7.6, 14.1, 8.7, 13.2];

    public static TextMask Outline { get; } = Draw(isFilled: false);

    public static TextMask Filled { get; } = Draw(isFilled: true);

    private static TextMask Draw(bool isFilled)
    {
        double[][] around = [.. Sides.SelectMany(Lines)];
        return Symbols.Draw([.. around, .. Lines(Clapper)], Width, Height, Reach, isFilled ? around.Length : 0);
    }

    private static IEnumerable<double[]> Lines(double[] curve)
    {
        const int Steps = 8;
        for (var step = 0; step < Steps; step++)
        {
            var (x, y) = At(curve, (double)step / Steps);
            var (nextX, nextY) = At(curve, (double)(step + 1) / Steps);
            yield return [x, y, nextX, nextY];
        }
    }

    private static (double X, double Y) At(double[] curve, double along)
    {
        var left = 1 - along;
        Span<double> parts = [left * left * left, 3 * left * left * along, 3 * left * along * along, along * along * along];
        var (x, y) = (0.0, 0.0);
        for (var point = 0; point < parts.Length; point++)
            (x, y) = (x + (parts[point] * curve[point * 2]), y + (parts[point] * curve[(point * 2) + 1]));
        return (x, y);
    }
}
