namespace Rhodium.Desktop.Drawing;

/// <summary>A font, which knows how much room text takes. Sizes are in pixels to the em, as the interface format has them.</summary>
public interface ITypeface
{
    /// <summary>The font to use when every letter has to be as wide as the next.</summary>
    ITypeface Monospace { get; }

    /// <summary>How tall a line of text is.</summary>
    int LineHeight(int size);

    /// <summary>How wide text is on one line.</summary>
    int Measure(string text, int size);

    /// <summary>Draws a line of text as a mask, which any colour can be put through.</summary>
    TextMask Render(string text, int size);
}

/// <summary>A line of text as how much of each pixel it covers, from 0 to 255.</summary>
/// <param name="Coverage">The pixels, row by row.</param>
/// <param name="Offset">How far left of where the text starts the mask does, since a letter can lean out.</param>
public sealed record TextMask(byte[] Coverage, int Width, int Height, int Offset)
{
    /// <summary>Tells it from every other mask. What it covers never changes.</summary>
    internal long Id { get; } = Fingerprint.Next();
}
