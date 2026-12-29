using System.Buffers.Binary;

namespace Rhodium.Desktop.Drawing;

/// <summary>
/// Reads how a TrueType font measures itself. Rhodium gives sizes in pixels to the em, as the web and most design tools do,
/// where Cosmos' font takes the height from the top of the tallest letter to the bottom of the lowest.
/// </summary>
public static class FontUnits
{
    /// <summary>A font's height from ascent to descent, for each pixel of the em.</summary>
    /// <exception cref="InvalidDataException">It isn't a TrueType font this can read.</exception>
    public static double HeightPerEm(ReadOnlySpan<byte> font)
    {
        // "head" has the em's units 18 bytes in, and "hhea" the ascent and descent 4 and 6 in.
        var unitsPerEm = BinaryPrimitives.ReadUInt16BigEndian(Table(font, "head"u8, 20)[18..]);
        var metrics = Table(font, "hhea"u8, 8);
        var ascent = BinaryPrimitives.ReadInt16BigEndian(metrics[4..]);
        var descent = BinaryPrimitives.ReadInt16BigEndian(metrics[6..]);
        if (unitsPerEm == 0 || ascent - descent <= 0)
            throw new InvalidDataException("The font has no size.");
        return (double)(ascent - descent) / unitsPerEm;
    }

    private static ReadOnlySpan<byte> Table(ReadOnlySpan<byte> font, ReadOnlySpan<byte> name, int needed)
    {
        const int HeaderSize = 12;
        const int EntrySize = 16;
        if (font.Length < HeaderSize)
            throw new InvalidDataException("The font is cut short.");

        var count = BinaryPrimitives.ReadUInt16BigEndian(font[4..]);
        for (var index = 0; index < count && font.Length >= HeaderSize + ((index + 1) * EntrySize); index++)
        {
            var entry = font.Slice(HeaderSize + (index * EntrySize), EntrySize);
            if (!entry[..4].SequenceEqual(name))
                continue;

            var start = BinaryPrimitives.ReadUInt32BigEndian(entry[8..]);
            if (start + (long)needed > font.Length)
                throw new InvalidDataException("The font is cut short.");
            return font.Slice((int)start, needed);
        }

        throw new InvalidDataException("It isn't a TrueType font.");
    }
}
