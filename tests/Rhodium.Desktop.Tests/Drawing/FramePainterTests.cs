using Rhodium.Desktop.Drawing;
using Rhodium.Interface;

namespace Rhodium.Tests.Drawing;

public sealed class FramePainterTests
{
    private const int Size = 60;
    private const int White = -1;
    private readonly int[] pixels = new int[Size * Size];
    private readonly FakeTypeface typeface = new();
    private readonly FramePainter painter;

    public FramePainterTests()
    {
        Array.Fill(pixels, White);
        painter = new FramePainter(pixels, Size, Size, typeface);
    }

    private int At(int x, int y) => pixels[(y * Size) + x];

    [Fact]
    public void RoundsCornersTheSameAllTheWayAround()
    {
        painter.Fill(new Rect(10, 10, 20, 20), Corners.All(6), new Paint(Color.Black));

        Assert.Equal(White, At(10, 10));
        Assert.Equal(Color.Black.Packed, At(20, 20));
        Assert.Equal(Color.Black.Packed, At(10, 20));
        for (var y = 0; y < 20; y++)
        {
            for (var x = 0; x < 20; x++)
            {
                Assert.Equal(At(10 + x, 10 + y), At(29 - x, 10 + y));
                Assert.Equal(At(10 + x, 10 + y), At(10 + x, 29 - y));
                Assert.Equal(At(10 + x, 10 + y), At(10 + y, 10 + x));
            }
        }
    }

    [Theory]
    [InlineData(-50, -50, 40, 40)]
    [InlineData(-5, -5, 100, 100)]
    [InlineData(55, 55, 20, 20)]
    [InlineData(200, 200, 20, 20)]
    [InlineData(10, 10, 0, 0)]
    [InlineData(10, 10, 3, 3)]
    public void DrawsNothingPastTheFrameOrTheClip(int x, int y, int width, int height)
    {
        painter.Clip = new Rect(20, 20, 10, 10);

        painter.Fill(new Rect(x, y, width, height), Corners.All(9), new Paint(Color.Black));
        painter.DrawText("Wide text", x, y, 13, isBold: true, Color.Black);
        painter.DrawShadow(new Rect(x, y, width, height), new Shadow(10, 12, 5, 110));

        for (var row = 0; row < Size; row++)
        {
            for (var column = 0; column < Size; column++)
            {
                if (!painter.Clip.Contains(column, row))
                    Assert.Equal(White, At(column, row));
            }
        }
    }

    [Fact]
    public void AShadowFadesOutwardsAndLeansDown()
    {
        painter.DrawShadow(new Rect(20, 10, 20, 20), new Shadow(Blur: 4, Drop: 6, Inset: 2, Strength: 110));

        var below = At(30, 31) & 0xFF;
        Assert.True(below < (At(30, 40) & 0xFF), "It should fade with distance.");
        Assert.True(below < (At(30, 8) & 0xFF), "It should be darker below than above.");
        Assert.True(Math.Abs((At(19, 25) & 0xFF) - (At(40, 25) & 0xFF)) <= 1, "It should be the same on both sides.");
        Assert.True(below >= 255 - 110 - 1, "It should never be darker than its strength.");
    }

    [Fact]
    public void LaysPinstripesOverEveryThirdRow()
    {
        Paint paint = new(Color.Black) { Stripe = Color.White with { Alpha = 77 } };

        Assert.Equal(
            [77, 0, 0, 77, 0, 0, 77],
            Enumerable.Range(0, 7).Select(row => (int)paint.Row(row, 7).Red));
    }

    [Fact]
    public void AGradientGoesFromItsTopToItsBottom()
    {
        Paint paint = new(Color.Black, Color.White);

        Assert.Equal(Color.Black, paint.Row(0, 30));
        Assert.Equal(Color.White, paint.Row(29, 30));
        Assert.True(paint.Row(10, 30).Red < paint.Row(20, 30).Red);
    }

    [Fact]
    public void KeepsTextItHasDrawnButNotForever()
    {
        painter.DrawText("Same", 0, 0, 13, isBold: false, Color.Black);
        painter.DrawText("Same", 5, 5, 13, isBold: true, Color.White);
        Assert.Equal(1, typeface.Rendered);

        TextCache cache = new();
        for (var index = 0; index <= TextCache.Capacity; index++)
            cache.Get($"{index}", 13, typeface);
        cache.Get("0", 13, typeface);
        Assert.Equal(1 + TextCache.Capacity + 2, typeface.Rendered);
    }

    [Fact]
    public void ThePointerPutsBackWhatWasUnderIt()
    {
        var random = new Random(7);
        for (var index = 0; index < pixels.Length; index++)
            pixels[index] = random.Next();
        var before = pixels.ToArray();
        Pointer pointer = new(pixels, Size, Size);

        foreach (var (x, y) in ((int, int)[])[(5, 5), (8, 9), (Size - 1, Size - 1), (-20, 500), (0, 0)])
        {
            pointer.Show(x, y);
            Assert.NotEqual(before, pixels);
        }

        pointer.Hide();
        Assert.Equal(before, pixels);
    }

    [Fact]
    public void RefusesAFrameSmallerThanItsSize() =>
        Assert.Throws<ArgumentException>(() => new FramePainter(new int[10], 4, 4, typeface));

    [Fact]
    public void RoundingCornersPutsBackWhatWasThereAndNothingElse()
    {
        Rect area = new(10, 10, 30, 30);
        painter.KeepCorners(area, new Corners(0, 6));
        painter.Fill(area, default, new Paint(Color.Black));

        painter.RoundCorners();

        Assert.Equal(Color.Black.Packed, At(10, 10));
        Assert.Equal((White, White), (At(10, 39), At(39, 39)));
        Assert.Equal(Color.Black.Packed, At(20, 39));
        Assert.Equal(White, At(9, 39));
    }

    [Theory]
    [InlineData(-3, -3)]
    [InlineData(50, 50)]
    [InlineData(200, 200)]
    public void CornersOffTheFrameAreLeftAlone(int x, int y)
    {
        painter.KeepCorners(new Rect(x, y, 20, 20), Corners.All(6));
        painter.RoundCorners();
        Assert.All(pixels, pixel => Assert.Equal(White, pixel));
    }

    [Fact]
    public void APictureIsScaledClippedAndSeenThrough()
    {
        const int Red = unchecked((int)0xFFFF0000);
        const int Clear = 0x0000FF00;
        Picture picture = new(2, 2, [Red, Clear, Clear, Red]);
        painter.Clip = new Rect(0, 0, 25, 60);

        painter.DrawPicture(picture, new Rect(10, 10, 20, 20));

        Assert.Equal((Red, White), (At(12, 12), At(22, 12)));
        Assert.Equal(White, At(12, 22));
        Assert.Equal(White, At(27, 27));
        Assert.Equal(White, At(9, 10));
    }

    [Fact]
    public void GlassBlursWhatsBehindItAndLeavesPlainColourAlone()
    {
        painter.Fill(new Rect(0, 0, 30, Size), Corners.Square, new Paint(Color.Black));

        painter.Frost(new Rect(10, 10, 40, 40), Corners.All(8), 4, shadow: null);

        // Black fades into white across the join, and is itself again away from it.
        Assert.Equal(Color.Black.Packed, At(14, 30));
        Assert.Equal(White, At(46, 30));
        var row = Enumerable.Range(10, 40).Select(x => At(x, 30) & 0xFF).ToList();
        Assert.Equal(row.Order(), row);
        Assert.InRange(At(30, 30) & 0xFF, 100, 160);

        // Outside its corners, the join is as sharp as it was.
        Assert.Equal((Color.Black.Packed, White), (At(29, 9), At(30, 9)));
        Assert.Equal(White, At(49, 10));
    }

    [Fact]
    public void GlassFollowsWhatsBehindIt()
    {
        Rect area = new(10, 10, 20, 20);
        painter.Frost(area, Corners.Square, 4, shadow: null);
        painter.Fill(new Rect(0, 0, Size, Size), Corners.Square, new Paint(Color.Black));
        painter.Frost(area, Corners.Square, 4, shadow: null);
        Assert.Equal(Color.Black.Packed, At(20, 20));

        // More panes than are kept, over the same colour and then another.
        foreach (var color in (Color[])[Color.White, Color.Black])
        {
            for (var pane = 0; pane < 8; pane++)
            {
                painter.Fill(new Rect(0, 0, Size, Size), Corners.Square, new Paint(color));
                painter.Frost(new Rect(pane, 0, 20, 20), Corners.Square, 4, shadow: null);
                Assert.Equal(color.Packed, At(pane + 5, 5));
            }
        }
    }

    // What's part of the way there shows the same blur it will at rest, less what hasn't come in yet.
    [Fact]
    public void GlassThatsSlidingShowsWhatsWhereItIs()
    {
        painter.Fill(new Rect(0, 0, 45, Size), Corners.Square, new Paint(Color.Black));
        var before = pixels.ToArray();
        Rect rest = new(30, 0, 30, Size);
        painter.Frost(rest, Corners.Square, 4, shadow: null);
        var there = pixels.ToArray();
        before.CopyTo(pixels, 0);

        painter.Frost(rest.Offset(12, 0), Corners.Square, 4, shadow: null, rest);

        for (var x = 0; x < Size; x++)
            Assert.Equal(x < 42 ? before[(20 * Size) + x] : there[(20 * Size) + x], At(x, 20));
    }

    [Fact]
    public void AShadowDoesntShowThroughItsOwnGlass()
    {
        painter.Frost(new Rect(20, 10, 20, 20), Corners.Square, 4, new Shadow(3, 2, 0, 200));

        Assert.Equal(White, At(21, 28));
        Assert.NotEqual(White, At(30, 32));
    }

    [Fact]
    public void GlassPartlyOffTheScreenIsFrostedWhereItShows()
    {
        painter.Fill(new Rect(0, 0, Size, Size), Corners.Square, new Paint(Color.Black));
        painter.Frost(new Rect(50, -5, 40, 200), Corners.All(8), 4, new Shadow(10, 12, 5, 110));
        painter.Frost(new Rect(200, 5, 40, 40), Corners.All(8), 4, new Shadow(10, 12, 5, 110));

        Assert.Equal(Color.Black.Packed, At(59, 30));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public void AnOutlineIsOnlyTheEdge(int radius)
    {
        painter.Outline(new Rect(10, 10, 20, 20), Corners.All(radius), Color.Black with { Alpha = 128 });

        // Each pixel once, so where two sides meet is no darker.
        Assert.Equal(At(20, 10), At(10, 20));
        Assert.Equal(At(20, 10), At(29, 20));
        Assert.Equal(At(20, 10), At(20, 29));
        Assert.Equal(radius == 0 ? At(20, 10) : White, At(10, 10));
        Assert.Equal(White, At(20, 11));
        Assert.Equal(White, At(9, 20));
        Assert.True(pixels.Min(pixel => pixel & 0xFF) >= (At(20, 10) & 0xFF));
    }

    [Fact]
    public void AWallpaperCoversTheScreenWhateverItsShape()
    {
        // Red, green, and blue side by side, so it's the middle that's left.
        int[] colours = [unchecked((int)0xFFFF0000), unchecked((int)0xFF00FF00), unchecked((int)0xFF0000FF)];
        Picture wide = new(90, 30, [.. Enumerable.Range(0, 90 * 30).Select(index => colours[index % 90 / 30])]);

        painter.DrawPicture(wide.Covering(Size, Size).Veiled(Color.White, new Color(0, 0, 0, 0)), new Rect(0, 0, Size, Size));
        Assert.All(pixels, pixel => Assert.Equal(colours[1], pixel));

        // A veil darkens it, what's clear shows the colour behind, and one far too long to scale is only that.
        Picture clear = new(1, 1, [0]);
        Assert.Equal(Color.White.Packed, clear.Covering(4, 4).Veiled(Color.White, new Color(0, 0, 0, 0)).Pixels[5]);
        Assert.Equal(Color.Black.Packed, clear.Covering(4, 4).Veiled(Color.White, Color.Black).Pixels[5]);
        Assert.Equal(1024 * 768, new Picture(4096, 1, new int[4096]).Covering(1024, 768).Pixels.Length);

        // Each part of a colour keeps its place, and is worked out as it is anywhere else.
        Color veil = new(8, 12, 20, 82);
        Color sea = new(10, 120, 230);
        Assert.Equal(Paint.Over(sea, veil).Packed, new Picture(1, 1, [sea.Packed]).Veiled(Color.White, veil).Pixels[0]);
    }
}
