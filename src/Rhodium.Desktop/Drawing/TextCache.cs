namespace Rhodium.Desktop.Drawing;

/// <summary>Keeps text that was drawn lately, since nearly every frame says what the last one did.</summary>
internal sealed class TextCache(ITypeface typeface)
{
    /// <summary>How many lines are kept. A screen full of text has far fewer.</summary>
    public const int Capacity = 512;

    private readonly Dictionary<(string Text, int Size), TextMask> masks = [];

    public TextMask Get(string text, int size)
    {
        if (masks.TryGetValue((text, size), out var mask))
            return mask;

        // Starting over costs one slow frame now and then, where tracking what's oldest would cost every frame.
        if (masks.Count >= Capacity)
            masks.Clear();
        return masks[(text, size)] = typeface.Render(text, size);
    }
}
