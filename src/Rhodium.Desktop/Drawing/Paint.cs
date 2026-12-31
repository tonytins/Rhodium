using Rhodium.Interface;

namespace Rhodium.Desktop.Drawing;

/// <summary>
/// What an area is filled with: a gradient from top to bottom, and lines across it. Every pixel in a row is the same
/// colour, so a row is worked out once.
/// </summary>
public readonly record struct Paint(Color Top, Color Middle, Color Bottom)
{
    /// <summary>How far down the middle colour is, in hundredths.</summary>
    private const int MiddleAt = 46;

    /// <summary>One colour throughout.</summary>
    public Paint(Color color)
        : this(color, color, color)
    {
    }

    /// <summary>An even gradient.</summary>
    public Paint(Color top, Color bottom)
        : this(top, Mix(top, bottom, MiddleAt * 255 / 100), bottom)
    {
    }

    /// <summary>A line laid over the first row, as light catches a raised edge.</summary>
    public Color FirstRow { get; init; }

    /// <summary>A line laid over the last row.</summary>
    public Color LastRow { get; init; }

    /// <summary>A line laid over every third row, from the first.</summary>
    public Color Stripe { get; init; }

    /// <summary>The colour of one row out of <paramref name="height"/>.</summary>
    public Color Row(int row, int height)
    {
        var last = Math.Max(1, height - 1);
        var middle = Math.Max(1, last * MiddleAt / 100);
        var color = row <= middle
            ? Mix(Top, Middle, row * 255 / middle)
            : Mix(Middle, Bottom, (row - middle) * 255 / Math.Max(1, last - middle));

        if (row % 3 == 0)
            color = Over(color, Stripe);
        if (row == 0)
            color = Over(color, FirstRow);
        return row == height - 1 ? Over(color, LastRow) : color;
    }

    /// <summary>Adds every colour in it to a sum.</summary>
    internal Fingerprint AddTo(Fingerprint sum) =>
        sum.With(Top.Packed, Middle.Packed).With(Bottom.Packed, FirstRow.Packed).With(LastRow.Packed, Stripe.Packed);

    /// <summary>A colour part of the way from one to another, where 255 is all the way.</summary>
    public static Color Mix(Color from, Color to, int amount) => new(
        Mix(from.Red, to.Red, amount),
        Mix(from.Green, to.Green, amount),
        Mix(from.Blue, to.Blue, amount),
        Mix(from.Alpha, to.Alpha, amount));

    /// <summary>What's seen when <paramref name="top"/> is laid over a solid colour.</summary>
    public static Color Over(Color under, Color top) =>
        top.Alpha == 0 ? under : Mix(under, top with { Alpha = 255 }, top.Alpha);

    private static byte Mix(byte from, byte to, int amount) => (byte)(((from * (255 - amount)) + (to * amount) + 127) / 255);
}
