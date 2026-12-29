using Rhodium.Desktop.Drawing;
using Rhodium.Interface;

namespace Rhodium.Tests;

/// <summary>Remembers what it was asked to draw.</summary>
internal sealed class RecordingPainter : IPainter
{
    public List<(Rect Area, Paint Paint)> Fills { get; } = [];

    /// <summary>What the clip was for each fill.</summary>
    public List<Rect> FillClips { get; } = [];

    public List<(string Text, int X, int Y, Color Color, Rect Clip)> Texts { get; } = [];

    public List<Rect> Shadows { get; } = [];

    public ITypeface Typeface { get; } = new FakeTypeface();

    public Rect Clip { get; set; } = new(0, 0, 1000, 800);

    public void Fill(Rect area, Corners corners, Paint paint)
    {
        Fills.Add((area, paint));
        FillClips.Add(Clip);
    }

    public void DrawText(string text, int x, int y, int size, bool isBold, Color color, ITypeface? typeface = null) => Texts.Add((text, x, y, color, Clip));

    public List<TextMask> Masks { get; } = [];

    public List<(Picture Picture, Rect Area)> Pictures { get; } = [];

    public void DrawMask(TextMask mask, int x, int y, Color color) => Masks.Add(mask);

    public void DrawPicture(Picture picture, Rect area) => Pictures.Add((picture, area));

    public void KeepCorners(Rect area, Corners corners)
    {
    }

    public void RoundCorners()
    {
    }

    public List<Rect> Frosted { get; } = [];

    public void Frost(Rect area, Corners corners, int blur, Shadow? shadow, Rect? rest = null) => Frosted.Add(area);

    public void Outline(Rect area, Corners corners, Color color)
    {
    }

    public void DrawShadow(Rect window, Shadow shadow) => Shadows.Add(window);
}
