namespace Rhodium.Desktop.Drawing;

/// <summary>Keeps text that was drawn lately, since nearly every frame says what the last one did.</summary>
internal sealed class TextCache
{
    /// <summary>How many lines are kept. A screen full of text has far fewer.</summary>
    public const int Capacity = 512;

    private readonly Dictionary<(string Text, int Size, ITypeface Typeface), TextMask> masks = [];

    public TextMask Get(string text, int size, ITypeface typeface)
    {
        if (masks.TryGetValue((text, size, typeface), out var mask))
            return mask;

        // Starting over costs one slow frame now and then, where tracking what's oldest would cost every frame.
        if (masks.Count >= Capacity)
            masks.Clear();
        return masks[(text, size, typeface)] = typeface.Render(text, size);
    }
}
