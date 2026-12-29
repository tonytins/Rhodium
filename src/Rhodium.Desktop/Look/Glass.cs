using Rhodium.Desktop.Drawing;
using Rhodium.Interface;

namespace Rhodium.Desktop.Look;

/// <summary>What's laid over the blur of whatever is behind something.</summary>
/// <param name="Tint">The colour that keeps what's on it readable, whatever is behind.</param>
/// <param name="Sheen">The light on it, from the top down.</param>
/// <param name="Edge">The line around it.</param>
public readonly record struct Glass(Color Tint, Color Sheen, Color Edge)
{
    /// <summary>How far what's behind is blurred.</summary>
    public const int Blur = 22;

    /// <summary>Draws a pane of it, with its shadow.</summary>
    /// <param name="sheenHeight">How far down the light reaches.</param>
    /// <param name="rest">Where it will come to rest, when it's sliding.</param>
    public void Draw(IPainter painter, Rect area, Corners corners, int sheenHeight, Shadow? shadow = null, Rect? rest = null)
    {
        ArgumentNullException.ThrowIfNull(painter);
        painter.Frost(area, corners, Blur, shadow, rest);
        painter.Fill(area, corners, new Paint(Tint));
        var clip = painter.Clip;
        painter.Clip = clip.Intersect(area with { Height = sheenHeight });
        painter.Fill(area with { Height = Math.Max(sheenHeight, corners.Top * 2) }, corners with { Bottom = 0 }, new Paint(Sheen, Sheen with { Alpha = 0 }));
        painter.Clip = clip;
    }
}
