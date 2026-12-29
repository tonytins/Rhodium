using Rhodium.Desktop.Views;

namespace Rhodium.Tests.Views;

public sealed class TextFlowTests
{
    // At size 20, each letter is 10 wide.
    private static TextFlow Flow(string text, int letters) => new(text, letters * 10, 20, new FakeTypeface());

    private static string[] Lines(TextFlow flow) => [.. flow.Lines.Select(line => flow.Text.Substring(line.Start, line.Length))];

    [Theory]
    [InlineData("", 5, new[] { "" })]
    [InlineData("one two", 5, new[] { "one ", "two" })]
    [InlineData("one  two", 4, new[] { "one  ", "two" })]
    [InlineData("abcdefgh", 3, new[] { "abc", "def", "gh" })]
    [InlineData("a\n\nb\n", 3, new[] { "a", "", "b", "" })]
    [InlineData("abc", 0, new[] { "a", "b", "c" })]
    [InlineData("😀😀", 1, new[] { "😀", "😀" })]
    public void WrapsAtSpacesAndKeepsEveryCharacter(string text, int letters, string[] expected) =>
        Assert.Equal(expected, Lines(Flow(text, letters)));

    [Fact]
    public void EveryPositionHasAPlaceAndComesBackFromIt()
    {
        const string Text = "one two three\nfour\n\nfive six";
        var flow = Flow(Text, 6);

        for (var position = 0; position <= Text.Length; position++)
        {
            var line = flow.LineOf(position);
            Assert.InRange(position, flow.Lines[line].Start, flow.Lines[line].End);
            Assert.Equal(position, flow.PositionAt(line, flow.XOf(position)));
        }
    }

    [Theory]
    [InlineData(-50, 0)]
    [InlineData(4, 0)]
    [InlineData(6, 1)]
    [InlineData(999, 3)]
    public void AClickGoesToTheNearestGap(int x, int expected) => Assert.Equal(expected, Flow("abc", 9).PositionAt(0, x));

    [Fact]
    public void WrappingAgainAfterAnEditGivesWhatStartingOverWould()
    {
        var typeface = new FakeTypeface();
        TextFlow before = new("one two three\nfour five", 60, 20, typeface);

        TextFlow after = new("one two three\nfour, five six", 60, 20, typeface, before);

        Assert.Equal(Lines(new TextFlow(after.Text, 60, 20, typeface)), Lines(after));
    }

    [Fact]
    public void ALongParagraphWrapsLikeAShortOne()
    {
        var lines = Lines(Flow(string.Concat(Enumerable.Repeat("word ", 2000)), 100));

        Assert.Equal(100, lines.Length);
        Assert.All(lines[..^1], line => Assert.Equal(100, line.Length));
    }
}
