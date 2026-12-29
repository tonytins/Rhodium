using Rhodium.Desktop.Drawing;

namespace Rhodium.Airo.Simulation;

/// <summary>
/// A font for a system with no screen. Only Cosmos can read the real one, so this gives every letter the width that
/// letters have on average in it. That's near enough to wrap text and lay out a window.
/// </summary>
internal sealed class RoughTypeface : ITypeface
{
    // Letters are given the same width already.
    public ITypeface Monospace => this;

    public int LineHeight(int size) => (size * 4 / 3) + 1;

    public int Measure(string text, int size) => (int)Math.Ceiling(text.Length * size * 0.55);

    public TextMask Render(string text, int size)
    {
        var (width, height) = (Measure(text, size), LineHeight(size));
        return new TextMask(new byte[width * height], width, height, 0);
    }
}
