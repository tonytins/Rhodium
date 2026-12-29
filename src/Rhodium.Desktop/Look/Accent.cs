using Rhodium.Desktop.Drawing;
using Rhodium.Interface;

namespace Rhodium.Desktop.Look;

/// <summary>
/// The accent as it's drawn: a fill made from the colour someone chose, and text that can be read on all of it.
/// </summary>
/// <remarks>
/// The chosen colour gives its hue. In light it's darkened until white reads on the lightest part of the fill, and in dark
/// it's lightened until near-black reads on the darkest. Both start from the mockup's blue, which <c>AccentTests</c> hold
/// them to.
/// </remarks>
public sealed record Accent(Color Top, Color Middle, Color Bottom, Color Text)
{
    // How far a dark fill's middle is lightened. Text only needs 4.5, but this is where the mockup's blue is, and anything
    // less looks dull against dark chrome.
    private const double DarkMiddleContrast = 7.5;

    /// <summary>The ready-made accents, by the names people choose them by.</summary>
    public static IReadOnlyList<(string Name, Color Color)> ReadyMade { get; } =
    [
        ("blue", new Color(0x1B, 0x66, 0xCE)),
        ("teal", new Color(0x21, 0x90, 0xA4)),
        ("green", new Color(0x17, 0x6E, 0x4D)),
        ("yellow", new Color(0xC8, 0x88, 0x00)),
        ("orange", new Color(0xED, 0x5B, 0x00)),
        ("red", new Color(0xE6, 0x2D, 0x42)),
        ("pink", new Color(0xD5, 0x61, 0x99)),
        ("violet", new Color(0x5B, 0x43, 0xCE)),
        ("graphite", new Color(0x54, 0x5A, 0x66)),
    ];

    /// <summary>The fill as it's painted.</summary>
    public Paint Paint => new(Top, Middle, Bottom);

    /// <summary>Works out the accent for a theme from the colour someone chose.</summary>
    public static Accent From(Color chosen, bool isDark)
    {
        var (hue, saturation, value) = ToHsv(chosen);
        return isDark ? Dark(hue, saturation, value) : Light(hue, saturation, value);
    }

    private static Accent Light(double hue, double saturation, double value)
    {
        while (true)
        {
            var top = FromHsv(hue, saturation * 0.938, value * 1.048);
            if (value <= 0 || Contrast.Between(top, Color.White) >= Contrast.ForText)
            {
                return new Accent(
                    top, FromHsv(hue, saturation, value), FromHsv(hue, saturation * 1.007, value * 0.816), Color.White);
            }

            value = Math.Max(0, value - 0.005);
        }
    }

    private static Accent Dark(double hue, double saturation, double value)
    {
        // A grey keeps no hue in its text. Anything else tints it, so it belongs with the fill.
        var ink = FromHsv(hue, Math.Min(saturation, 0.82), 0.133);
        while (value < 1 && Contrast.Between(FromHsv(hue, saturation, value), ink) < DarkMiddleContrast)
            value = Math.Min(1, value + 0.005);
        while (saturation > 0 && Contrast.Between(FromHsv(hue, saturation, value), ink) < DarkMiddleContrast)
            saturation = Math.Max(0, saturation - 0.005);

        return new Accent(
            FromHsv(hue, saturation * 0.85, value * 1.05),
            FromHsv(hue, saturation, value),
            FromHsv(hue, saturation * 1.09, value * 0.925),
            ink);
    }

    private static (double Hue, double Saturation, double Value) ToHsv(Color color)
    {
        double red = color.Red / 255.0, green = color.Green / 255.0, blue = color.Blue / 255.0;
        var most = Math.Max(red, Math.Max(green, blue));
        var range = most - Math.Min(red, Math.Min(green, blue));
        if (range == 0)
            return (0, 0, most);

        var hue = most == red ? (green - blue) / range : most == green ? ((blue - red) / range) + 2 : ((red - green) / range) + 4;
        return ((hue + 6) % 6, range / most, most);
    }

    // The hue goes from 0 to 6, a step for each side of the colour wheel's hexagon.
    private static Color FromHsv(double hue, double saturation, double value)
    {
        saturation = Math.Clamp(saturation, 0, 1);
        value = Math.Clamp(value, 0, 1);
        return new Color(Channel(5), Channel(3), Channel(1));

        byte Channel(int offset)
        {
            var step = (offset + hue) % 6;
            return (byte)Math.Round(255 * value * (1 - (saturation * Math.Clamp(Math.Min(step, 4 - step), 0, 1))));
        }
    }
}
