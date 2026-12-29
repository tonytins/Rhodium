using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Views;

namespace Rhodium.Tests.Views;

public sealed class ScrollBarTests
{
    private static ScrollBar Bar(int content, int room = 100, Rect corner = default)
    {
        ScrollBar bar = new();
        bar.Arrange(new Rect(0, 0, 50, room), content, room, corner);
        return bar;
    }

    [Fact]
    public void ItsOnlyThereWhenThereIsMoreToSee()
    {
        Assert.True(Bar(100).Track.IsEmpty);
        Assert.Equal(new Rect(50 - ScrollBar.Width, 0, ScrollBar.Width, 100), Bar(101).Track);
        Assert.False(Bar(100).ScrollBy(10));
    }

    [Fact]
    public void DraggingTheThumbToTheEndsReachesTheEnds()
    {
        var bar = Bar(100_000);
        Assert.Equal(ScrollBar.LeastThumb, bar.Thumb.Height);

        bar.PointerDown(5);
        bar.PointerMoved(500);
        Assert.True(bar.IsAtEnd);
        Assert.Equal(100, bar.Thumb.Bottom);

        bar.PointerMoved(-500);
        Assert.Equal(0, bar.Offset);
        bar.Release();
        Assert.False(bar.PointerMoved(50));
    }

    [Fact]
    public void ClickingBesideTheThumbGoesAPage()
    {
        var bar = Bar(1000);
        bar.PointerDown(99);
        Assert.Equal(90, bar.Offset);
        bar.PointerDown(0);
        Assert.Equal(0, bar.Offset);
        Assert.False(bar.IsHeld);
    }

    [Theory]
    [InlineData(50, 20, 50)]
    [InlineData(120, 20, 100)]
    [InlineData(250, 20, 170)]
    [InlineData(300, 200, 300)]
    public void RevealingMovesNoFurtherThanItHasTo(int top, int height, int expected)
    {
        var bar = Bar(1000);
        bar.ScrollTo(100);
        bar.Reveal(top, height);
        Assert.Equal(expected, bar.Offset);
    }

    [Fact]
    public void ItStopsAboveTheCornerThatResizesTheWindow() =>
        Assert.Equal(84, Bar(1000, corner: new Rect(34, 84, 16, 16)).Track.Height);

    [Fact]
    public void LosingWhatItShowedBringsItBack()
    {
        var bar = Bar(1000);
        bar.ScrollTo(900);
        bar.Arrange(new Rect(0, 0, 50, 100), 300, 100, default);
        Assert.Equal(200, bar.Offset);
        bar.Arrange(new Rect(0, 0, 50, 100), 30, 100, default);
        Assert.Equal((0, true), (bar.Offset, bar.Track.IsEmpty));
    }
}
