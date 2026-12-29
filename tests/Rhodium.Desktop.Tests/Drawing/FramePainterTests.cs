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
}
