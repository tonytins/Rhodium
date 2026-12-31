using Rhodium.Interface;

namespace Rhodium.Desktop.Drawing;

/// <summary>What everything on the desktop is drawn with.</summary>
public interface IPainter
{
    /// <summary>The font text is drawn in.</summary>
    ITypeface Typeface { get; }

    /// <summary>The only area that drawing changes. Whoever narrows it puts it back.</summary>
    Rect Clip { get; set; }

    /// <summary>Fills an area, with its corners rounded.</summary>
    void Fill(Rect area, Corners corners, Paint paint);

    /// <summary>Draws a line of text from its top left corner.</summary>
    /// <param name="typeface">Another font to draw it in, or <see langword="null"/> for <see cref="Typeface"/>.</param>
    void DrawText(string text, int x, int y, int size, bool isBold, Color color, ITypeface? typeface = null);

    /// <summary>Puts a colour through a shape, from the shape's top left corner.</summary>
    void DrawMask(TextMask mask, int x, int y, Color color);

    /// <summary>Draws a picture at a size, as large as fits an area without stretching it, in the middle.</summary>
    void DrawPicture(Picture picture, Rect area);

    /// <summary>Blurs what's behind an area, with its corners rounded, and draws a shadow around it that doesn't show through.</summary>
    /// <param name="blur">How far the blur reaches.</param>
    /// <param name="rest">
    /// Where something that's sliding will come to rest, or <see langword="null"/> when it isn't. What's behind that is blurred once, for
    /// every step of the way there.
    /// </param>
    void Frost(Rect area, Corners corners, int blur, Shadow? shadow, Rect? rest = null);

    /// <summary>Draws a line, a pixel wide, just inside an area.</summary>
    void Outline(Rect area, Corners corners, Color color);

    /// <summary>
    /// Remembers what's at an area's corners now, so that what's drawn next can go right to its edges.
    /// <see cref="RoundCorners"/> then puts back what's outside them.
    /// </summary>
    void KeepCorners(Rect area, Corners corners);

    /// <summary>Rounds the corners that were kept last.</summary>
    void RoundCorners();

    /// <summary>Draws a soft shadow around where <paramref name="window"/> will be.</summary>
    void DrawShadow(Rect window, Shadow shadow);
}

/// <summary>A soft shadow under a rectangle.</summary>
/// <param name="Blur">How gradually it fades.</param>
/// <param name="Drop">How far below the rectangle it falls.</param>
/// <param name="Inset">How far in from the rectangle's sides it starts.</param>
/// <param name="Strength">How dark it is at its darkest, from 0 to 255.</param>
public sealed record Shadow(int Blur, int Drop, int Inset, int Strength)
{
    /// <summary>The area it's strongest over, which its blur spreads out from.</summary>
    internal Rect Under(Rect window) => window.Inset(Inset).Offset(0, Drop);

    /// <summary>Everywhere it can be seen.</summary>
    internal Rect Reaches(Rect window) => Under(window).Inset(-3 * Blur);
}
