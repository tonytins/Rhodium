using Rhodium.Desktop.Drawing;

namespace Rhodium.Tests.Drawing;

public sealed class FontUnitsTests
{
    private static readonly byte[] Font = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "OpenSans-Regular.ttf"));

    [Fact]
    public void ReadsAFontsHeight() => Assert.Equal(1.362, FontUnits.HeightPerEm(Font), precision: 3);

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    [InlineData(40)]
    [InlineData(200)]
    public void RefusesAFontThatsCutShort(int length) =>
        Assert.Throws<InvalidDataException>(() => FontUnits.HeightPerEm(Font.AsSpan(0, length)));

    [Fact]
    public void RefusesWhatIsntAFont() =>
        Assert.Throws<InvalidDataException>(() => FontUnits.HeightPerEm("This is only a sentence, and not a font."u8));
}
