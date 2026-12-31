using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.TextFormatting;

namespace Rhodium.Roundhouse.Look;

/// <summary>
/// Bold text. Rhodium's font only comes in one weight, and Avalonia doesn't thicken it, so it's drawn twice, a part of a pixel over.
/// </summary>
internal sealed class StrongText : TextBlock
{
    /// <summary>A line around the letters, for a background they can't be read on alone.</summary>
    public static readonly StyledProperty<IBrush?> LetterEdgeProperty = AvaloniaProperty.Register<StrongText, IBrush?>(nameof(LetterEdge));

    private const double Thickness = 0.45;

    // All around, and a little more under, as if the letters stood up.
    private static readonly Vector[] Around = [new(-0.8, 0), new(0.8 + Thickness, 0), new(0, -0.8), new(Thickness, -0.8), new(0, 0.9), new(Thickness, 0.9)];

    static StrongText() => AffectsRender<StrongText>(LetterEdgeProperty);

    public IBrush? LetterEdge
    {
        get => GetValue(LetterEdgeProperty);
        set => SetValue(LetterEdgeProperty, value);
    }

    protected override void RenderTextLayout(DrawingContext context, Point origin)
    {
        if (LetterEdge is { } edge)
        {
            using TextLayout behind = new(Text, new Typeface(FontFamily), FontSize, edge);
            foreach (var step in Around)
                behind.Draw(context, origin + step);
        }

        base.RenderTextLayout(context, origin);
        base.RenderTextLayout(context, origin + new Vector(Thickness, 0));
    }
}
