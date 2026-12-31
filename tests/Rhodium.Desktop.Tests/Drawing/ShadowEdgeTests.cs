using Rhodium.Desktop.Drawing;

namespace Rhodium.Tests.Drawing;

public sealed class ShadowEdgeTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    [InlineData(10)]
    public void AShadowIsHalfThereAtItsEdgeAndFadesBothWaysAlike(int blur)
    {
        const int End = 200;
        ShadowEdge edge = new(blur);
        var across = Enumerable.Range(-40, End + 80).Select(position => (int)edge.Between(position, 0, End)).ToList();

        Assert.Equal((0, 255, 0), (across[0], across[40 + (End / 2)], across[^1]));
        Assert.Equal(255, across[39] + across[40], 1.0);
        Assert.Equal(across, Enumerable.Reverse(across));
        Assert.Equal(across.Take(across.Count / 2).Order(), across.Take(across.Count / 2));

        // It goes on for as far as it says, and no single step stands out.
        Assert.Equal(0, across[40 - (3 * blur) - 1]);
        Assert.InRange(across.Zip(across.Skip(1), (one, next) => Math.Abs(one - next)).Max(), 1, 110 / blur);
    }

    [Fact]
    public void ANarrowShadowIsNeverAllThere()
    {
        ShadowEdge edge = new(10);

        Assert.InRange(edge.Between(5, 0, 10), 80, 110);
        Assert.Equal(0, edge.Between(5, 5, 5));
    }
}
