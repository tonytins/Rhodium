using Rhodium.Interface;

namespace Rhodium.Desktop.Look;

/// <summary>How well two colours stand apart, by WCAG's measure.</summary>
public static class Contrast
{
    /// <summary>The least that text needs against what's behind it.</summary>
    public const double ForText = 4.5;

    /// <summary>The least that a focus ring, or the edge of a control, needs.</summary>
    public const double ForShapes = 3;

    /// <summary>The ratio between two solid colours, from 1 to 21.</summary>
    public static double Between(Color one, Color other)
    {
        var first = Luminance(one);
        var second = Luminance(other);
        return (Math.Max(first, second) + 0.05) / (Math.Min(first, second) + 0.05);
    }

    private static double Luminance(Color color) =>
        (0.2126 * Channel(color.Red)) + (0.7152 * Channel(color.Green)) + (0.0722 * Channel(color.Blue));

    private static double Channel(byte value)
    {
        var part = value / 255.0;
        return part <= 0.04045 ? part / 12.92 : Math.Pow((part + 0.055) / 1.055, 2.4);
    }
}
