using Rhodium.Interface;
using Rhodium.Storage;

namespace Rhodium.Desktop.Drawing;

/// <summary>
/// Draws only the parts of a frame that differ from the last one. It writes down everything it's asked to draw, and <see cref="Finish"/>
/// compares that with the frame before, a tile of the screen at a time. So nothing that draws has to say what it changed, and nothing can
/// forget to.
/// </summary>
/// <remarks>The idea of summing up what touches each tile is from rxi's "Cached Software Rendering".</remarks>
public sealed class TiledPainter : IPainter
{
    /// <summary>How wide and tall a tile is.</summary>
    public const int TileSize = 64;

    private readonly int[] pixels;
    private readonly int width;
    private readonly int height;
    private readonly int columns;
    private readonly int rows;
    private readonly FramePainter frame;
    private readonly KeptGlass glass = new();

    // What's drawn on each tile, summed up, now and in the last frame, and which of them differ.
    private Fingerprint[] tiles;
    private Fingerprint[] lastTiles;
    private readonly bool[] isChanged;
    private readonly List<Rect> regions = [];

    private DrawingStep[] steps = LargeArray.Of<DrawingStep>(256);
    private int count;
    private Rect clip;
    private (Rect Area, Corners Corners)? kept;

    // Whether the pixels are the last frame's, all of it.
    private bool isKnown;

    /// <param name="pixels">The frame, row by row. Between frames, nothing else may leave a change in it.</param>
    /// <exception cref="ArgumentException"><paramref name="pixels"/> is smaller than its size says.</exception>
    public TiledPainter(int[] pixels, int width, int height, ITypeface typeface)
    {
        frame = new FramePainter(pixels, width, height, typeface);
        (this.pixels, this.width, this.height) = (pixels, width, height);
        (columns, rows) = ((width + TileSize - 1) / TileSize, (height + TileSize - 1) / TileSize);
        tiles = LargeArray.Of<Fingerprint>(columns * rows);
        lastTiles = LargeArray.Of<Fingerprint>(columns * rows);
        isChanged = LargeArray.Of<bool>(columns * rows);
        clip = Screen;
    }

    /// <summary>How many tiles the screen has.</summary>
    public int TileCount => tiles.Length;

    public ITypeface Typeface => frame.Typeface;

    public Rect Clip
    {
        get => clip;
        set => clip = value.Intersect(Screen);
    }

    private Rect Screen => new(0, 0, width, height);

    public void Fill(Rect area, Corners corners, Paint paint)
    {
        if (Add(DrawingKind.Fill, area, area) is { } step)
            (step.Corners, step.Paint) = (corners, paint);
    }

    public void DrawText(string text, int x, int y, int size, bool isBold, Color color, ITypeface? typeface = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length == 0 || y >= clip.Bottom || x >= clip.Right)
            return;

        var mask = frame.MaskOf(text, size, typeface);
        DrawMask(mask, x, y, color);
        if (isBold)
            DrawMask(mask, x + 1, y, color);
    }

    public void DrawMask(TextMask mask, int x, int y, Color color)
    {
        ArgumentNullException.ThrowIfNull(mask);
        Rect area = new(x, y, mask.Width, mask.Height);
        if (Add(DrawingKind.Mask, area, area.Offset(-mask.Offset, 0)) is { } step)
            (step.Mask, step.Color) = (mask, color);
    }

    public void DrawPicture(Picture picture, Rect area)
    {
        ArgumentNullException.ThrowIfNull(picture);
        if (Add(DrawingKind.Picture, area, area) is { } step)
            step.Picture = picture;
    }

    public void Frost(Rect area, Corners corners, int blur, Shadow? shadow, Rect? rest = null)
    {
        if (Add(DrawingKind.Frost, area, shadow is null ? area : Around(area, shadow.Reaches(area))) is not { } step)
            return;
        var whole = (rest ?? area).Intersect(clip);
        (step.Corners, step.Shadow, step.Glass) = (corners, shadow, (area.Intersect(whole).IsEmpty ? default : whole, blur));
    }

    public void Outline(Rect area, Corners corners, Color color)
    {
        if (Add(DrawingKind.Outline, area, area) is { } step)
            (step.Corners, step.Color) = (corners, color);
    }

    public void KeepCorners(Rect area, Corners corners)
    {
        kept = null;
        if (Add(DrawingKind.KeepCorners, area, area) is not { } step)
            return;
        step.Corners = corners;
        kept = (area, corners);
    }

    public void RoundCorners()
    {
        if (kept is var (area, corners) && Add(DrawingKind.RoundCorners, area, area) is { } step)
            step.Corners = corners;
    }

    public void DrawShadow(Rect window, Shadow shadow)
    {
        ArgumentNullException.ThrowIfNull(shadow);
        if (Add(DrawingKind.Shadow, window, shadow.Reaches(window)) is { } step)
            step.Shadow = shadow;
    }

    /// <summary>Ends a frame, by drawing what's different in it.</summary>
    /// <returns>How many tiles were drawn.</returns>
    /// <exception cref="OutOfMemoryException">There's no room for a blur. The next frame is drawn whole.</exception>
    public int Finish()
    {
        var wasKnown = isKnown;
        isKnown = false;
        try
        {
            SumUp();
            for (var tile = 0; tile < tiles.Length; tile++)
                isChanged[tile] = !wasKnown || tiles[tile] != lastTiles[tile];
            FindGlass();
            var drawn = FindRegions();
            Draw();
            (tiles, lastTiles) = (lastTiles, tiles);
            isKnown = true;
            return drawn;
        }
        finally
        {
            if (!isKnown)
                glass.Clear();
            for (var index = 0; index < count; index++)
                steps[index].Forget();
            (count, clip, kept) = (0, Screen, null);
        }
    }

    // What can't be seen isn't written down.
    private DrawingStep? Add(DrawingKind kind, Rect area, Rect reaches)
    {
        var bounds = reaches.Intersect(clip);
        if (bounds.IsEmpty)
            return null;

        if (count == steps.Length)
        {
            var more = LargeArray.Of<DrawingStep>(count * 2);
            steps.CopyTo(more, 0);
            steps = more;
        }

        var step = steps[count++] ??= new DrawingStep();
        (step.Kind, step.Area, step.Bounds) = (kind, area, bounds);
        return step;
    }

    private void SumUp()
    {
        Array.Clear(tiles);
        for (var index = 0; index < count; index++)
        {
            var step = steps[index];
            if (step.Kind == DrawingKind.Frost)
                step.Under = Under(step.Glass.Whole, index);
            step.SumUp();
            var (left, top, right, bottom) = TilesOf(step.Bounds);
            for (var row = top; row < bottom; row++)
            {
                for (var column = left; column < right; column++)
                    tiles[(row * columns) + column] = tiles[(row * columns) + column].With(step.Sum.Value);
            }
        }
    }

    // Glass shows more than what touches its own tile, so what it blurs is part of what it looks like.
    private Fingerprint Under(Rect whole, int before)
    {
        Fingerprint sum = default;
        for (var index = 0; index < before; index++)
        {
            if (!steps[index].Bounds.Intersect(whole).IsEmpty)
                sum = sum.With(steps[index].Sum.Value);
        }

        return sum;
    }

    // A blur that wasn't kept has to be worked out from what's behind it, which is only in the frame if all of that is drawn again. That
    // can reach under another pane, so it goes round until nothing more is needed.
    private void FindGlass()
    {
        glass.Begin();
        for (var index = 0; index < count; index++)
        {
            if (steps[index] is { Kind: DrawingKind.Frost } step)
                step.Pane = glass.Find(step.Glass.Whole, step.Glass.Reach, step.Under);
        }

        bool isMore;
        do
        {
            isMore = false;
            for (var index = 0; index < count; index++)
            {
                var step = steps[index];
                if (step.Kind != DrawingKind.Frost || step.Pane is not null || step.Glass.Whole.IsEmpty || !IsAnyChanged(step.Bounds))
                    continue;
                step.Pane = glass.Make(step.Glass.Whole, step.Glass.Reach, step.Under);
                Change(step.Glass.Whole);
                isMore = true;
            }
        }
        while (isMore);
    }

    private bool IsAnyChanged(Rect area)
    {
        var (left, top, right, bottom) = TilesOf(area);
        for (var row = top; row < bottom; row++)
        {
            if (isChanged.AsSpan((row * columns) + left, right - left).Contains(true))
                return true;
        }

        return false;
    }

    private void Change(Rect area)
    {
        var (left, top, right, bottom) = TilesOf(area);
        for (var row = top; row < bottom; row++)
            isChanged.AsSpan((row * columns) + left, right - left).Fill(true);
    }

    // Puts neighbouring tiles together, across and then down, since each region goes through the steps again.
    private int FindRegions()
    {
        regions.Clear();
        var drawn = 0;
        for (var row = 0; row < rows; row++)
        {
            for (var column = 0; column < columns; column++)
            {
                if (!isChanged[(row * columns) + column])
                    continue;
                var start = column;
                while (column < columns && isChanged[(row * columns) + column])
                    column++;
                drawn += column - start;
                AddRegion(new Rect(start * TileSize, row * TileSize, (column - start) * TileSize, TileSize).Intersect(Screen));
            }
        }

        return drawn;
    }

    private void AddRegion(Rect run)
    {
        for (var index = 0; index < regions.Count; index++)
        {
            var above = regions[index];
            if ((above.X, above.Width, above.Bottom) != (run.X, run.Width, run.Y))
                continue;
            regions[index] = above with { Height = above.Height + run.Height };
            return;
        }

        regions.Add(run);
    }

    // Every region takes a step before any takes the next, so what glass blurs is there in all of them.
    private void Draw()
    {
        for (var index = 0; index < count; index++)
        {
            var step = steps[index];
            foreach (var region in regions)
            {
                var seen = region.Intersect(step.Bounds);
                if (seen.IsEmpty)
                    continue;
                frame.Clip = seen;
                Draw(step);
            }
        }
    }

    private void Draw(DrawingStep step)
    {
        switch (step.Kind)
        {
            case DrawingKind.Fill:
                frame.Fill(step.Area, step.Corners, step.Paint);
                break;
            case DrawingKind.Mask:
                frame.DrawMask(step.Mask!, step.Area.X, step.Area.Y, step.Color);
                break;
            case DrawingKind.Picture:
                frame.DrawPicture(step.Picture!, step.Area);
                break;
            case DrawingKind.Frost:
                if (step.Pane is { IsBlurred: false } pane)
                {
                    frame.Frosting.Blur(pixels, width, pane.Area, pane.Reach, pane.Blurred);
                    pane.IsBlurred = true;
                }

                frame.DrawFrosted(step.Area, step.Corners, step.Shadow, step.Pane?.Blurred, step.Glass.Whole);
                break;
            case DrawingKind.Outline:
                frame.Outline(step.Area, step.Corners, step.Color);
                break;
            case DrawingKind.KeepCorners:
                frame.KeepCorners(step.Area, step.Corners);
                break;
            case DrawingKind.RoundCorners:
                frame.RoundCorners();
                break;
            case DrawingKind.Shadow:
                frame.DrawShadow(step.Area, step.Shadow!);
                break;
        }
    }

    private static (int Left, int Top, int Right, int Bottom) TilesOf(Rect area) => area.IsEmpty
        ? default
        : (area.X / TileSize, area.Y / TileSize, (area.Right + TileSize - 1) / TileSize, (area.Bottom + TileSize - 1) / TileSize);

    // The smallest area that has both in it.
    private static Rect Around(Rect one, Rect other)
    {
        var (x, y) = (Math.Min(one.X, other.X), Math.Min(one.Y, other.Y));
        return new(x, y, Math.Max(one.Right, other.Right) - x, Math.Max(one.Bottom, other.Bottom) - y);
    }
}
