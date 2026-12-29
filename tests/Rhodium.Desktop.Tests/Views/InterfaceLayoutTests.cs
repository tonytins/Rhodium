using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Views;
using Rhodium.Interface.Documents;

namespace Rhodium.Tests.Views;

public sealed class InterfaceLayoutTests
{
    private static InterfaceView View(string contents) => new(
        InterfaceReader.Parse($"<Interface><Window width=\"400\" height=\"300\"/>{contents}</Interface>"), new FakeTypeface());

    private static Rect Area(InterfaceView view, string name) => view.AreaOf(view.Document.Find(name)!);

    [Fact]
    public void ARowSharesWhatsLeftAndReachesItsEnd()
    {
        var view = View("""
            <HStack name="row" x="10" y="20" width="101" spacing="4">
              <Button name="a"/><Button name="b" width="30" height="40"/><Button name="c"/>
            </HStack>
            """);

        Assert.Equal(new Rect(10, 20, 101, 40), Area(view, "row"));
        Assert.Equal(new Rect(10, 20, 32, 27), Area(view, "a"));
        Assert.Equal(new Rect(46, 20, 30, 40), Area(view, "b"));
        Assert.Equal(new Rect(80, 20, 31, 27), Area(view, "c"));
    }

    [Theory]
    [InlineData("top", 0)]
    [InlineData("center", 10)]
    [InlineData("bottom", 21)]
    public void ARowLinesUpItsShorterThings(string align, int y)
    {
        var view = View($"""<HStack x="0" y="0" width="90" align="{align}"><Button name="a" height="19"/><Button name="b" height="40"/></HStack>""");

        Assert.Equal(y, Area(view, "a").Y);
    }

    [Fact]
    public void AColumnIsAsTallAsWhatItHolds()
    {
        var view = View("""
            <VStack name="page" x="0" y="0" width="100">
              <Text name="a" text="One"/>
              <VStack name="inner" spacing="2"><Button name="b" width="50"/><Button name="c"/></VStack>
              <HStack name="gap"/>
              <Button name="d"/>
            </VStack>
            """);

        Assert.Equal(new Rect(0, 0, 100, 17), Area(view, "a"));
        Assert.Equal(new Rect(0, 25, 100, 56), Area(view, "inner"));
        Assert.Equal(new Rect(0, 25, 50, 27), Area(view, "b"));
        Assert.Equal(0, Area(view, "gap").Height);
        Assert.Equal(97, Area(view, "d").Y);
        Assert.Equal(124, Area(view, "page").Height);
    }

    [Fact]
    public void TextThatWrapsPushesDownWhatsBelow()
    {
        // Letters are 6 across, so 60 holds ten of them.
        var view = View("""
            <VStack x="0" y="0" width="60" spacing="0"><Text name="a" overflow="wrap" text="Short"/><Button name="b"/></VStack>
            """);
        Assert.Equal(17, Area(view, "b").Y);

        view.SetText((LabelledElement)view.Document.Find("a")!, "A few more words");

        Assert.Equal(34, Area(view, "b").Y);
    }

    [Fact]
    public void WhatsHeldToAnEdgeFollowsItAsTheWindowIsResized()
    {
        var view = View("""
            <Text name="wide" x="10" y="0" right="20"/>
            <Button name="corner" right="10" bottom="10" width="50"/>
            <FormattedText name="fills" x="0" y="40" right="0" bottom="60"/>
            <HStack right="10" bottom="50" width="100"><Button name="a"/></HStack>
            """);
        Assert.Equal((370, 340, 200), (Area(view, "wide").Width, Area(view, "corner").X, Area(view, "fills").Height));

        view.Resize(500, 200);

        Assert.Equal(new Rect(10, 0, 470, 17), Area(view, "wide"));
        Assert.Equal(new Rect(440, 163, 50, 27), Area(view, "corner"));
        Assert.Equal(new Rect(0, 40, 500, 100), Area(view, "fills"));
        Assert.Equal(new Rect(390, 123, 100, 27), Area(view, "a"));

        view.Resize(5, 5);
        Assert.Equal((0, 0), (Area(view, "wide").Width, Area(view, "fills").Height));
    }

    [Fact]
    public void ARowWithNoRoomLeftGivesNothingRatherThanLess()
    {
        var view = View("""<HStack x="0" y="0" width="20"><Button name="a" width="50"/><Button name="b"/></HStack>""");

        Assert.Equal(0, Area(view, "b").Width);
    }

    [Theory]
    [InlineData("one two three", 60, "one two|three")]
    [InlineData("incomprehensible", 60, "incomprehe|nsible")]
    [InlineData("a\nb", 60, "a|b")]
    [InlineData("", 60, "")]
    [InlineData("ab", 1, "a|b")]
    public void WrapsAtWordsWhereItCan(string text, int width, string expected) =>
        Assert.Equal(expected.Split('|'), TextLines.Break(text, width, 13, TextOverflow.Wrap, new FakeTypeface()));

    [Theory]
    [InlineData("Short", 60, "Short")]
    [InlineData("Much too long", 60, "Much too…")]
    [InlineData("Any", 0, "…")]
    [InlineData("ab😀cd", 24, "ab…")]
    public void ShortensWithAnEllipsis(string text, int width, string expected) =>
        Assert.Equal([expected], TextLines.Break(text, width, 13, TextOverflow.Shorten, new FakeTypeface()));
}
