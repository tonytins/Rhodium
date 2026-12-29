using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Graphics.Fonts;
using Rhodium.Desktop.Drawing;

namespace Rhodium.Kernel.Desktop;

/// <summary>The desktop's font, drawn by Cosmos. It's read the first time it's needed, not at boot.</summary>
internal sealed class CosmosTypeface(string path) : ITypeface
{
    // Room beside the text for a letter that leans past where it starts or ends.
    private const int Overhang = 2;

    private TrueTypeFont? font;
    private double heightPerEm;

    /// <summary>Reads the font, unless it has been already.</summary>
    /// <returns>Why it couldn't, or <see langword="null"/> when it's ready.</returns>
    public string? Load()
    {
        if (font is not null)
            return null;

        try
        {
            var bytes = File.ReadAllBytes(path);
            heightPerEm = FontUnits.HeightPerEm(bytes);
            font = new TrueTypeFont(bytes);
            return null;
        }
        catch (Exception exception)
        {
            // Cosmos' reader doesn't say what it throws for a font it can't read, and the prompt works without one.
            return $"{path} couldn't be read: {exception.Message}";
        }
    }

    public int LineHeight(int size) => Font.GetLineHeight(Height(size));

    public int Measure(string text, int size) => Font.MeasureString(Spaced(text), Height(size));

    public TextMask Render(string text, int size)
    {
        // White on black is the coverage itself, and a canvas of its own keeps the screen out of it.
        var width = Measure(text, size) + (Overhang * 2);
        var height = LineHeight(size);
        Canvas canvas = new(width, height);
        canvas.Clear(System.Drawing.Color.Black);
        canvas.DrawString(Spaced(text), Font, Height(size), System.Drawing.Color.White, Overhang, 0);

        var pixels = canvas.GetBuffer() ?? throw new InvalidOperationException("A canvas in memory has no pixels.");
        var coverage = new byte[width * height];
        for (var index = 0; index < coverage.Length; index++)
            coverage[index] = (byte)pixels[index];
        return new TextMask(coverage, width, height, Overhang);
    }

    // An app opened from the prompt can need it before the desktop has shown.
    private TrueTypeFont Font => Load() is { } problem ? throw new InvalidOperationException(problem) : font!;

    // The font has no tab, and would draw a box for it.
    private static string Spaced(string text) => text.Replace("\t", "    ");

    private int Height(int size) => Math.Max(1, (int)Math.Round(size * heightPerEm));
}
