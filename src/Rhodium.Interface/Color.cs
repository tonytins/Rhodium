using System.Globalization;

namespace Rhodium.Interface;

/// <summary>An exact colour, with how opaque it is.</summary>
public readonly record struct Color(byte Red, byte Green, byte Blue, byte Alpha = 255)
{
    public static readonly Color White = new(255, 255, 255);
    public static readonly Color Black = new(0, 0, 0);

    /// <summary>The colour as one 0xAARRGGBB number, as a frame keeps it.</summary>
    public int Packed => (Alpha << 24) | (Red << 16) | (Green << 8) | Blue;

    /// <summary>Reads <c>#RRGGBB</c> or <c>#RRGGBBAA</c>.</summary>
    public static bool TryParse(string? text, out Color color)
    {
        color = default;
        if (text is not { Length: 7 or 9 } || text[0] != '#')
            return false;

        // Checked digit by digit, since the number parser alone would allow spaces.
        foreach (var digit in text.AsSpan(1))
        {
            if (!char.IsAsciiHexDigit(digit))
                return false;
        }

        var number = uint.Parse(text.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
        if (text.Length == 7)
            number = (number << 8) | 0xFF;
        color = new Color((byte)(number >> 24), (byte)(number >> 16), (byte)(number >> 8), (byte)number);
        return true;
    }

    /// <summary>The colour as a document writes it.</summary>
    public override string ToString() => Alpha == 255 ? $"#{Red:X2}{Green:X2}{Blue:X2}" : $"#{Red:X2}{Green:X2}{Blue:X2}{Alpha:X2}";
}
