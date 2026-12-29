using Rhodium.Desktop.Editing;

namespace Rhodium.Tests.Editing;

public sealed class EditedTextTests
{
    private static EditedText Text(string text, int caret = 0, int? anchor = null, int maximumLength = 1000)
    {
        EditedText edited = new(text, maximumLength);
        edited.MoveTo(anchor ?? caret, extend: false);
        edited.MoveTo(caret, extend: true);
        return edited;
    }

    private static void Type(EditedText edited, string text)
    {
        foreach (var character in text)
            edited.Insert(character.ToString(), TextChangeKind.Typing);
    }

    [Fact]
    public void TypingReplacesWhatsSelected()
    {
        var edited = Text("one two", caret: 7, anchor: 4);

        edited.Insert("six");

        Assert.Equal(("one six", 7, false), (edited.Text, edited.Caret, edited.HasSelection));
    }

    [Fact]
    public void UndoTakesBackAWordOfTypingAtATime()
    {
        var edited = Text("");
        Type(edited, "one two");

        edited.Undo();
        Assert.Equal("one ", edited.Text);
        edited.Undo();
        Assert.Equal("", edited.Text);
        Assert.False(edited.Undo());

        edited.Redo();
        edited.Redo();
        Assert.Equal(("one two", 7), (edited.Text, edited.Caret));
        Assert.False(edited.Redo());
    }

    [Fact]
    public void MovingEndsAStepAndTypingForgetsWhatCouldBeRedone()
    {
        var edited = Text("");
        Type(edited, "ab");
        edited.Left(extend: false);
        Type(edited, "c");

        edited.Undo();
        Assert.Equal("ab", edited.Text);

        Type(edited, "d");
        Assert.False(edited.CanRedo);
        Assert.Equal("adb", edited.Text);
    }

    [Fact]
    public void DeletingInARowIsOneStepEitherWay()
    {
        var edited = Text("abcd", caret: 2);
        edited.DeleteBackward();
        edited.DeleteBackward();
        Assert.Equal("cd", edited.Text);
        edited.Undo();
        Assert.Equal(("abcd", 2), (edited.Text, edited.Caret));

        edited.DeleteForward();
        edited.DeleteForward();
        Assert.Equal("ab", edited.Text);
        edited.Undo();
        Assert.Equal("abcd", edited.Text);
    }

    [Fact]
    public void UndoingAPasteOverASelectionSelectsItAgain()
    {
        var edited = Text("one two", caret: 3);
        edited.MoveTo(0, extend: true);
        edited.Insert("1");

        edited.Undo();

        Assert.Equal(("one two", "one"), (edited.Text, edited.Selected));
    }

    [Fact]
    public void OldStepsAreDropped()
    {
        var edited = Text("");
        for (var step = 0; step < TextHistory.MostSteps + 5; step++)
            edited.Insert("a");

        while (edited.Undo())
        {
        }

        Assert.Equal(5, edited.Text.Length);
    }

    [Fact]
    public void TextFromCodeCantBeUndoneAndKeepsTheCaretInside()
    {
        var edited = Text("a long line", caret: 11);
        edited.Insert("!");

        edited.Set("abc");

        Assert.Equal((3, 3, false), (edited.Caret, edited.Anchor, edited.CanUndo));
    }

    [Fact]
    public void NothingComesBetweenTheHalvesOfOneCharacter()
    {
        var edited = Text("a😀b", caret: 1);

        edited.Right(extend: false);
        Assert.Equal(3, edited.Caret);
        edited.Left(extend: false);
        Assert.Equal(1, edited.Caret);
        edited.MoveTo(2, extend: false);
        Assert.Equal(1, edited.Caret);
        edited.DeleteForward();
        Assert.Equal("ab", edited.Text);
    }

    [Theory]
    [InlineData("hello", "abcdhel")]
    [InlineData("he😀", "abcdhe")]
    public void NothingGoesPastTheMostItCanHold(string pasted, string expected)
    {
        var edited = Text("abcd", caret: 4, maximumLength: 7);

        edited.Insert(pasted);

        Assert.Equal(expected, edited.Text);
    }

    [Theory]
    [InlineData(0, "one")]
    [InlineData(2, "one")]
    [InlineData(3, ",")]
    [InlineData(5, "two_3")]
    [InlineData(10, "two_3")]
    public void SelectsTheWordAtAPosition(int position, string expected)
    {
        var edited = Text("one, two_3");
        edited.SelectWord(position);
        Assert.Equal(expected, edited.Selected);
    }

    [Fact]
    public void GoesByWords()
    {
        var edited = Text("one, two", caret: 0);
        edited.WordRight(extend: false);
        Assert.Equal(3, edited.Caret);
        edited.WordRight(extend: true);
        Assert.Equal(", two", edited.Selected);
        edited.WordLeft(extend: false);
        Assert.Equal((5, false), (edited.Caret, edited.HasSelection));
    }

    [Fact]
    public void AnArrowLeavesASelectionAtItsEnds()
    {
        var edited = Text("abcdef", caret: 4, anchor: 2);
        edited.Left(extend: false);
        Assert.Equal(2, edited.Caret);

        edited = Text("abcdef", caret: 2, anchor: 4);
        edited.Right(extend: false);
        Assert.Equal(4, edited.Caret);
    }
}
