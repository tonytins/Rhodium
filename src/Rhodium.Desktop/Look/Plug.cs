using Rhodium.Desktop.Drawing;

namespace Rhodium.Desktop.Look;

/// <summary>The plug in the menu bar, while a computer is connected.</summary>
internal static class Plug
{
    public const int Width = 14;
    public const int Height = 15;

    private const double Reach = 0.75;

    public static TextMask Shape { get; } = Draw();

    private static TextMask Draw()
    {
        // Two pins, the body with its round end, and the cord.
        const int Steps = 12;
        List<double[]> lines = [[4.5, 1, 4.5, 4], [9.5, 1, 9.5, 4], [3, 4.5, 11, 4.5], [3, 4.5, 3, 7], [11, 4.5, 11, 7], [7, 11, 7, 14]];
        for (var step = 0; step < Steps; step++)
        {
            var (from, to) = (Math.PI * step / Steps, Math.PI * (step + 1) / Steps);
            lines.Add([7 + (4 * Math.Cos(from)), 7 + (4 * Math.Sin(from)), 7 + (4 * Math.Cos(to)), 7 + (4 * Math.Sin(to))]);
        }

        return Symbols.Draw([.. lines], Width, Height, Reach);
    }
}
