namespace Rhodium.Tests;

public class SystemVersionTests
{
    [Theory]
    [InlineData("43df49c", false, "Rhodium 0.1.4 (43df49c)")]
    [InlineData("43df49c", true, "Rhodium 0.1.4 (43df49c, modified)")]
    [InlineData("", true, "Rhodium 0.1.4 (modified)")]
    [InlineData("", false, "Rhodium 0.1.4")]
    public void ToString_SaysWhatIsKnownOfTheBuild(string commit, bool isModified, string expected) =>
        Assert.Equal(expected, new SystemVersion("0.1.4", commit, isModified).ToString());
}
