using Cosmos.Kernel.System.Graphics;
using Cosmos.Kernel.System.Graphics.Fonts;
using Rhodium.Desktop.Drawing;
using Rhodium.Storage;

namespace Rhodium.Kernel.Desktop;

/// <summary>The desktop's font, drawn by Cosmos. It's read the first time it's needed, not at boot.</summary>
/// <param name="monospacePath">The font whose letters are all as wide as each other. Without it, text for it is drawn in this one.</param>
/// <param name="report">Hears why the second one couldn't be read.</param>
/// <remarks>Roundhouse compiles this file too, and <see cref="FixedWidthTypeface"/> and <see cref="PngLoader"/>, so its canvas has the same letters.</remarks>
internal sealed class CosmosTypeface(string path, string monospacePath, Action<string> report) : ITypeface
{
    // Room beside the text for a letter that leans past where it starts or ends.
    private const int Overhang = 2;

    private TrueTypeFont? font;
    private double heightPerEm;
    private ITypeface? monospace;

    public ITypeface Monospace => monospace ??= LoadMonospace();

    /// <summary>Reads the font, unless it has been already.</summary>
    /// <returns>Why it couldn't, or <see langword="null"/> when it's ready.</returns>
    public string? Load()
    {
        if (font is not null)
            return null;

        try
        {
            (font, heightPerEm) = Read(path);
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
        var width = Measure(text, size) + (Overhang * 2);
        var height = LineHeight(size);
        return new TextMask(Cover(Font, Spaced(text), Height(size), width, height, Overhang), width, height, Overhang);
    }

    /// <summary>Draws text as how much of each pixel it covers.</summary>
    /// <param name="pixels">The font's height, from <see cref="Pixels"/>.</param>
    /// <param name="x">Where the text starts.</param>
    internal static byte[] Cover(TrueTypeFont font, string text, int pixels, int width, int height, int x)
    {
        // White on black is the coverage itself, and a canvas of its own keeps the screen out of it.
        Canvas canvas = new(width, height);
        canvas.Clear(System.Drawing.Color.Black);
        canvas.DrawString(text, font, pixels, System.Drawing.Color.White, x, 0);

        var drawn = canvas.GetBuffer() ?? throw new InvalidOperationException("A canvas in memory has no pixels.");
        var coverage = new byte[width * height];
        for (var index = 0; index < coverage.Length; index++)
            coverage[index] = (byte)drawn[index];
        return coverage;
    }

    /// <summary>What Cosmos calls a font's height, from a size in pixels to the em.</summary>
    internal static int Pixels(int size, double heightPerEm) => Math.Max(1, (int)Math.Round(size * heightPerEm));

    private static (TrueTypeFont Font, double HeightPerEm) Read(string path)
    {
        var bytes = LargeArray.OfFile(path);
        return (new TrueTypeFont(bytes), FontUnits.HeightPerEm(bytes));
    }

    private ITypeface LoadMonospace()
    {
        try
        {
            var (fixedWidth, height) = Read(monospacePath);
            return new FixedWidthTypeface(fixedWidth, height);
        }
        catch (Exception exception)
        {
            // Text in the wrong font can still be read.
            report($"{monospacePath} couldn't be read: {exception.Message}");
            return this;
        }
    }

    // An app opened from the prompt can need it before the desktop has shown.
    private TrueTypeFont Font => Load() is { } problem ? throw new InvalidOperationException(problem) : font!;

    // The font has no tab, and would draw a box for it.
    private static string Spaced(string text) => text.Replace("\t", "    ");

    private int Height(int size) => Pixels(size, heightPerEm);
}
