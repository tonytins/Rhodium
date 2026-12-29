using Rhodium.Desktop.Drawing;

namespace Rhodium.Tests;

/// <summary>A font whose letters are all half as wide as they're tall, so a test can work out where text goes.</summary>
internal sealed class FakeTypeface : ITypeface
{
    /// <summary>One twice as wide, so a test can tell it was used.</summary>
    public ITypeface Monospace => field ??= new Wide();

    public int Rendered { get; private set; }

    public int LineHeight(int size) => size + 4;

    public int Measure(string text, int size) => text.Length * (size / 2);

    public TextMask Render(string text, int size)
    {
        Rendered++;
        var width = Measure(text, size);
        var coverage = new byte[width * LineHeight(size)];
        Array.Fill(coverage, (byte)255);
        return new TextMask(coverage, width, LineHeight(size), 0);
    }

    private sealed class Wide : ITypeface
    {
        public ITypeface Monospace => this;

        public int LineHeight(int size) => size + 4;

        public int Measure(string text, int size) => text.Length * size;

        public TextMask Render(string text, int size) => new(new byte[Measure(text, size) * LineHeight(size)], Measure(text, size), LineHeight(size), 0);
    }
}
