using Rhodium.Storage;

namespace Rhodium.Tests.Storage;

public sealed class LargeArrayTests
{
    [Fact]
    public void GivesAnArrayOfThatLength() => Assert.Equal(5000, LargeArray.Of<int>(5000).Length);

    [Fact]
    public void NoRoomIsAnErrorThatCanBeHandled() =>
        Assert.Contains("5000", Assert.Throws<OutOfMemoryException>(() => LargeArray.Checked<int>(null, 5000)).Message, StringComparison.Ordinal);
}
