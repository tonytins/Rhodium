using Rhodium.Interface;
using Rhodium.Storage;

namespace Rhodium.Desktop.Drawing;

/// <summary>Draws into a frame: a screen's worth of pixels in memory, each 0xAARRGGBB.</summary>
public sealed class FramePainter : IPainter
{
    private readonly int[] pixels;
    private readonly int width;
    private readonly int height;
    private readonly TextCache text;
    private readonly Dictionary<int, byte[]> corners = [];
    private Rect clip;
    private (Rect Area, Corners Corners) kept;
    private int[] behind = [];
    private int[] frosted = [];
    private byte[] shadowRow = [];

    /// <param name="pixels">The frame, row by row.</param>
    /// <exception cref="ArgumentException"><paramref name="pixels"/> is smaller than its size says.</exception>
    public FramePainter(int[] pixels, int width, int height, ITypeface typeface)
    {
        ArgumentNullException.ThrowIfNull(pixels);
        ArgumentNullException.ThrowIfNull(typeface);
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        if (pixels.Length < (long)width * height)
            throw new ArgumentException($"A frame of {width} by {height} needs more than {pixels.Length} pixels.", nameof(pixels));

        this.pixels = pixels;
        this.width = width;
        this.height = height;
        Typeface = typeface;
        text = new TextCache();
        clip = new Rect(0, 0, width, height);
    }

    public ITypeface Typeface { get; }

    internal Frosting Frosting { get; } = new();

    public Rect Clip
    {
        get => clip;
        set => clip = value.Intersect(new Rect(0, 0, width, height));
    }

    public void Fill(Rect area, Corners corners, Paint paint)
    {
        var seen = area.Intersect(clip);
        if (seen.IsEmpty)
            return;

        // A corner can't be rounder than half the area.
        var most = Math.Min(area.Width, area.Height) / 2;
        var top = Math.Min(corners.Top, most);
        var bottom = Math.Min(corners.Bottom, most);

        for (var y = seen.Y; y < seen.Bottom; y++)
        {
            var row = y - area.Y;
            var color = paint.Row(row, area.Height);
            var line = pixels.AsSpan(y * width, width);
            var fromBottom = area.Height - 1 - row;
            var (radius, cornerRow) = row < top ? (top, row) : fromBottom < bottom ? (bottom, fromBottom) : (0, 0);
            if (radius == 0)
            {
                FillSpan(line[seen.X..seen.Right], color);
                continue;
            }

            var coverage = CornerRow(radius, cornerRow);
            for (var column = 0; column < radius; column++)
            {
                var share = coverage[column] * color.Alpha / 255;
                Blend(line, area.X + column, color, share);
                Blend(line, area.Right - 1 - column, color, share);
            }

            var start = Math.Max(seen.X, area.X + radius);
            var end = Math.Min(seen.Right, area.Right - radius);
            if (start < end)
                FillSpan(line[start..end], color);
        }
    }

    public void DrawText(string text, int x, int y, int size, bool isBold, Color color, ITypeface? typeface = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length == 0 || y >= clip.Bottom || x >= clip.Right)
            return;

        var mask = MaskOf(text, size, typeface);
        DrawMask(mask, x, y, color);

        // There's one weight of the font, so bold is the same text again, a pixel over.
        if (isBold)
            DrawMask(mask, x + 1, y, color);
    }

    /// <summary>A line of text as a mask, which is kept for the next time.</summary>
    internal TextMask MaskOf(string text, int size, ITypeface? typeface) => this.text.Get(text, size, typeface ?? Typeface);

    public void KeepCorners(Rect area, Corners corners)
    {
        // One row and column after another, for each of the four: the top two, then the bottom two.
        kept = (area, corners);
        var needed = 2 * ((corners.Top * corners.Top) + (corners.Bottom * corners.Bottom));
        if (behind.Length < needed)
            behind = new int[needed];
        EachCornerPixel((ref int pixel, int index, int _) => behind[index] = pixel);
    }

    public void RoundCorners() => EachCornerPixel((ref int pixel, int index, int covered) =>
    {
        var under = behind[index];
        Mix(ref pixel, new Color((byte)(under >> 16), (byte)(under >> 8), (byte)under), 255 - covered);
    });

    private delegate void CornerPixel(ref int pixel, int index, int covered);

    private void EachCornerPixel(CornerPixel use)
    {
        var (area, rounded) = kept;
        var index = 0;
        foreach (var isTop in (ReadOnlySpan<bool>)[true, false])
        {
            var radius = isTop ? rounded.Top : rounded.Bottom;
            for (var row = 0; row < radius; row++)
            {
                var y = isTop ? area.Y + row : area.Bottom - 1 - row;
                var coverage = CornerRow(radius, row);
                for (var column = 0; column < radius; column++)
                {
                    Use(area.X + column, y, coverage[column]);
                    Use(area.Right - 1 - column, y, coverage[column]);
                }
            }
        }

        void Use(int x, int y, int covered)
        {
            if (clip.Contains(x, y))
                use(ref pixels[(y * width) + x], index, covered);
            index++;
        }
    }

    public void DrawShadow(Rect window, Shadow shadow)
    {
        ArgumentNullException.ThrowIfNull(shadow);

        // A blurred rectangle is how much of the blur falls between its sides, times how much falls between its ends. So
        // a row and a column of numbers stand in for a picture of the whole shadow.
        var area = shadow.Under(window);
        var seen = shadow.Reaches(window).Intersect(clip);
        if (seen.IsEmpty)
            return;

        if (shadowRow.Length < seen.Width)
            shadowRow = new byte[width];
        var across = shadowRow.AsSpan(0, seen.Width);
        for (var x = 0; x < across.Length; x++)
            across[x] = Between(seen.X + x, area.X, area.Right, shadow.Blur);

        // What the window will cover isn't worth drawing. Its rounded corners still show what's behind them.
        var covered = window.Inset(10);
        for (var y = seen.Y; y < seen.Bottom; y++)
        {
            var strength = Between(y, area.Y, area.Bottom, shadow.Blur) * shadow.Strength / 255;
            if (strength == 0)
                continue;

            var line = pixels.AsSpan(y * width, width);
            var skips = y >= covered.Y && y < covered.Bottom && !covered.IsEmpty;
            for (var x = seen.X; x < seen.Right; x++)
            {
                if (skips && x == Math.Max(seen.X, covered.X))
                    x = Math.Max(x, Math.Min(seen.Right, covered.Right));
                if (x >= seen.Right)
                    break;
                Darken(ref line[x], across[x - seen.X] * strength / 255);
            }
        }
    }

    public void Frost(Rect area, Corners corners, int blur, Shadow? shadow, Rect? rest = null)
    {
        var whole = (rest ?? area).Intersect(clip);
        if (area.Intersect(whole).IsEmpty)
        {
            DrawFrosted(area, corners, shadow, blurred: null, whole);
            return;
        }

        if (frosted.Length < whole.Width * whole.Height)
            frosted = LargeArray.Of<int>(whole.Width * whole.Height);
        Frosting.Blur(pixels, width, whole, blur, frosted);
        DrawFrosted(area, corners, shadow, frosted, whole);
    }

    /// <summary>Draws glass over a blur that was worked out before its shadow went on, or the shadow would darken it from inside.</summary>
    /// <param name="blurred">The blur of <paramref name="whole"/>, row by row, or <see langword="null"/> when only the shadow shows.</param>
    internal void DrawFrosted(Rect area, Corners corners, Shadow? shadow, int[]? blurred, Rect whole)
    {
        if (shadow is not null)
            DrawShadow(area, shadow);
        var seen = area.Intersect(whole).Intersect(clip);
        if (blurred is null || seen.IsEmpty)
            return;

        KeepCorners(area, corners);
        for (var y = seen.Y; y < seen.Bottom; y++)
            blurred.AsSpan(((y - whole.Y) * whole.Width) + seen.X - whole.X, seen.Width).CopyTo(pixels.AsSpan((y * width) + seen.X, seen.Width));
        RoundCorners();
    }

    public void Outline(Rect area, Corners corners, Color color)
    {
        if (area.Width < 2 || area.Height < 2)
            return;
        var most = Math.Min(area.Width, area.Height) / 2;
        var (top, bottom) = (Math.Min(corners.Top, most), Math.Min(corners.Bottom, most));
        Fill(new Rect(area.X + top, area.Y, area.Width - (2 * top), 1), Corners.Square, new Paint(color));
        Fill(new Rect(area.X + bottom, area.Bottom - 1, area.Width - (2 * bottom), 1), Corners.Square, new Paint(color));

        // Square corners already have their ends from the lines above and below.
        var (first, last) = (Math.Max(1, top), Math.Max(1, bottom));
        Rect side = new(area.X, area.Y + first, 1, area.Height - first - last);
        Fill(side, Corners.Square, new Paint(color));
        Fill(side with { X = area.Right - 1 }, Corners.Square, new Paint(color));
        OutlineCorners(area, top, isTop: true, color);
        OutlineCorners(area, bottom, isTop: false, color);
    }

    // What the corner covers, less what the one just inside it does.
    private void OutlineCorners(Rect area, int radius, bool isTop, Color color)
    {
        for (var row = 0; row < radius; row++)
        {
            var y = isTop ? area.Y + row : area.Bottom - 1 - row;
            if (y < clip.Y || y >= clip.Bottom)
                continue;
            var line = pixels.AsSpan(y * width, width);
            for (var column = 0; column < radius; column++)
            {
                var inside = row > 0 && column > 0 ? CornerRow(radius - 1, row - 1)[column - 1] : 0;
                var share = (CornerRow(radius, row)[column] - inside) * color.Alpha / 255;
                Blend(line, area.X + column, color, share);
                Blend(line, area.Right - 1 - column, color, share);
            }
        }
    }

    private static byte Between(int position, int start, int end, int blur) =>
        (byte)Math.Round(255 * (Below((position + 0.5 - start) / blur) - Below((position + 0.5 - end) / blur)));

    // How much of a bell curve is below a point, to within one part in ten thousand, which .NET has no function for.
    private static double Below(double point)
    {
        var step = 1 / (1 + (0.33267 * Math.Abs(point)));
        var tail = Math.Exp(-point * point / 2) / Math.Sqrt(2 * Math.PI)
            * step * (0.4361836 + (step * (-0.1201676 + (step * 0.9372980))));
        return point >= 0 ? 1 - tail : tail;
    }

    public void DrawPicture(Picture picture, Rect area)
    {
        ArgumentNullException.ThrowIfNull(picture);
        if (area.IsEmpty || area.Intersect(clip).IsEmpty)
            return;

        var (across, down) = picture.Fitting(area.Width, area.Height);
        var scaled = picture.At(across, down);
        var (x, y) = (area.X + ((area.Width - across) / 2), area.Y + ((area.Height - down) / 2));
        var seen = new Rect(x, y, across, down).Intersect(clip);
        for (var row = seen.Y; row < seen.Bottom; row++)
        {
            var line = pixels.AsSpan(row * width, width);
            var source = scaled.Pixels.AsSpan((row - y) * across, across);
            if (scaled.IsOpaque)
            {
                source.Slice(seen.X - x, seen.Width).CopyTo(line[seen.X..]);
                continue;
            }

            for (var column = seen.X; column < seen.Right; column++)
            {
                var pixel = source[column - x];
                var alpha = (pixel >> 24) & 0xFF;
                if (alpha != 0)
                    Mix(ref line[column], new Color((byte)(pixel >> 16), (byte)(pixel >> 8), (byte)pixel), alpha);
            }
        }
    }

    public void DrawMask(TextMask mask, int x, int y, Color color)
    {
        ArgumentNullException.ThrowIfNull(mask);
        x -= mask.Offset;
        var seen = new Rect(x, y, mask.Width, mask.Height).Intersect(clip);
        for (var row = seen.Y; row < seen.Bottom; row++)
        {
            var line = pixels.AsSpan(row * width, width);
            var coverage = mask.Coverage.AsSpan((row - y) * mask.Width, mask.Width);
            for (var column = seen.X; column < seen.Right; column++)
            {
                var covered = coverage[column - x];
                if (covered != 0)
                    Mix(ref line[column], color, covered * color.Alpha / 255);
            }
        }
    }

    private static void FillSpan(Span<int> span, Color color)
    {
        if (color.Alpha == 255)
        {
            span.Fill(color.Packed);
            return;
        }

        if (color.Alpha == 0)
            return;
        foreach (ref var pixel in span)
            Mix(ref pixel, color, color.Alpha);
    }

    private void Blend(Span<int> line, int x, Color color, int share)
    {
        if (share > 0 && x >= clip.X && x < clip.Right)
            Mix(ref line[x], color, share);
    }

    private static void Mix(ref int pixel, Color color, int share)
    {
        var rest = 255 - share;
        var red = ((((pixel >> 16) & 0xFF) * rest) + (color.Red * share) + 127) / 255;
        var green = ((((pixel >> 8) & 0xFF) * rest) + (color.Green * share) + 127) / 255;
        var blue = (((pixel & 0xFF) * rest) + (color.Blue * share) + 127) / 255;
        pixel = (0xFF << 24) | (red << 16) | (green << 8) | blue;
    }

    // Black, so there's nothing to add: both pairs of channels are scaled in one go, which shadows are big enough to need.
    private static void Darken(ref int pixel, int share)
    {
        var rest = (uint)(256 - share - (share >> 7));
        var color = (uint)pixel;
        var redBlue = ((color & 0x00FF00FF) * rest >> 8) & 0x00FF00FF;
        var green = ((color & 0x0000FF00) * rest >> 8) & 0x0000FF00;
        pixel = (int)(0xFF000000 | redBlue | green);
    }

    /// <summary>How much of each pixel in one row of a rounded corner is covered, counting in from the outside.</summary>
    private ReadOnlySpan<byte> CornerRow(int radius, int row)
    {
        if (!corners.TryGetValue(radius, out var mask))
            corners[radius] = mask = Corner(radius);
        return mask.AsSpan(row * radius, radius);
    }

    private static byte[] Corner(int radius)
    {
        const int Samples = 8;
        var mask = new byte[radius * radius];
        var limit = radius * Samples * radius * Samples * 4;
        for (var y = 0; y < radius; y++)
        {
            for (var x = 0; x < radius; x++)
            {
                var inside = 0;
                for (var sample = 0; sample < Samples * Samples; sample++)
                {
                    // Twice the distance from the corner's centre, so a sample's own centre is a whole number.
                    var across = (2 * ((radius - x) * Samples - (sample % Samples))) - 1;
                    var down = (2 * ((radius - y) * Samples - (sample / Samples))) - 1;
                    if ((across * across) + (down * down) <= limit)
                        inside++;
                }

                mask[(y * radius) + x] = (byte)(inside * 255 / (Samples * Samples));
            }
        }

        return mask;
    }
}
