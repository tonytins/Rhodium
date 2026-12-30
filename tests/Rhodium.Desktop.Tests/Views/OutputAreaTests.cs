using Rhodium.Desktop.Editing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Views.Controls;
using Rhodium.Interface.Documents;

namespace Rhodium.Tests.Views;

/// <summary>An area that shows output, with typing after it, as a terminal has.</summary>
public sealed class OutputAreaTests
{
    // A letter of the fixed-width test font is 13 wide, and a line 17 tall.
    private const int Letter = 13;
    private const int Line = 17;

    private readonly Clipboard clipboard = new();
    private readonly InterfaceView view;
    private readonly TextAreaElement area;
    private readonly TextControl control;

    public OutputAreaTests()
        : this("")
    {
    }

    private OutputAreaTests(string attributes)
    {
        view = new InterfaceView(InterfaceReader.Parse($"""
            <Interface><Window width="300" height="200"/>
            <Style name="screen" font="monospace" theme="dark"/>
            <TextArea name="a" output="true" maximumLines="8" x="0" y="0" width="300" height="100" frame="false" style="screen" {attributes}/>
            <Button name="after" x="0" y="150" width="50"/></Interface>
            """), new FakeTypeface());
        area = (TextAreaElement)view.Document.Find("a")!;
        control = (TextControl)view.ControlOf(area)!;
        view.Focus(area);
    }

    private void Append(string text, ColorRole? role = null) => view.Append(area, [(text, role)]);

    private void Press(DesktopKey key, bool shift = false, bool control = false, char character = '\0') =>
        view.Press(new KeyPress(key, character, control, shift), TimeSpan.Zero);

    private void Type(string text)
    {
        foreach (var character in text)
            Press(DesktopKey.Character, character: character);
    }

    private string Told() => string.Join(' ', view.TakeEvents().Select(happened => $"{happened.Kind}:{happened.Key ?? happened.Text}"));

    private (int X, int Y) PointOf(int column, int line) =>
        (control.Inside.X + (column * Letter) + 1, control.Inside.Y + (line * Line) - control.Bar.Offset + 2);

    private void Drag((int, int) from, (int, int) to)
    {
        view.PointerDown(PointOf(from.Item1, from.Item2).X, PointOf(from.Item1, from.Item2).Y, TimeSpan.Zero);
        view.PointerMoved(PointOf(to.Item1, to.Item2).X, PointOf(to.Item1, to.Item2).Y);
        view.PointerUp(PointOf(to.Item1, to.Item2).X, PointOf(to.Item1, to.Item2).Y);
    }

    [Fact]
    public void OutputGoesBeforeWhatsTyped()
    {
        Append("> ");
        Type("ls");
        Append("late\n");

        Assert.Equal("ls", view.TextOf(area));
        Assert.Equal("> late\n", view.OutputOf(area));
        Assert.Equal("> late\nls", control.Text);
        Assert.Equal(control.Text.Length, control.BlockCaret);
        Assert.Equal("Changed:l Changed:ls", Told());
    }

    [Fact]
    public void OnlyWhatsTypedCanBeChanged()
    {
        Append("> ");
        Type("ab");
        foreach (var _ in Enumerable.Range(0, 5))
            Press(DesktopKey.Backspace);
        Assert.Equal("> ", control.Text);

        Type("cd");
        Press(DesktopKey.Home);
        Press(DesktopKey.Left);
        Type("x");
        Assert.Equal("> xcd", control.Text);
        Press(DesktopKey.Home, shift: true);
        Press(DesktopKey.Delete);
        Assert.Equal("cd", view.TextOf(area));

        // With some of the output selected, typing goes to the end.
        view.Do(EditCommand.SelectAll, clipboard);
        Assert.False(view.Can(EditCommand.Cut, clipboard));
        Type("!");
        Assert.Equal("> cd!", control.Text);
    }

    [Fact]
    public void UndoTakesBackTypingWhereverOutputMovedIt()
    {
        Type("abc");
        Append("one\ntwo\n");
        view.Do(EditCommand.Undo, clipboard);
        Assert.Equal("one\ntwo\n", control.Text);
        for (var line = 0; line < 9; line++)
            Append($"{line}\n");
        view.Do(EditCommand.Redo, clipboard);

        Assert.Equal("abc", view.TextOf(area));
        Assert.Equal(control.Text.Length, control.BlockCaret);
    }

    [Fact]
    public void KeysThatDontEditAreTheApps()
    {
        Type("l");
        Told();

        Press(DesktopKey.Up);
        Press(DesktopKey.Down);
        Press(DesktopKey.Tab);
        Press(DesktopKey.Escape);
        Press(DesktopKey.Character, control: true, character: 'c');
        Assert.Equal("Key:Up Key:Down Key:Tab Key:Escape Key:Ctrl+C", Told());
        Press(DesktopKey.Enter);
        Assert.Equal("Submitted:l", Told());
        Assert.Equal("l", view.TextOf(area));

        // Shift+Tab is the way out, so the keyboard is never stuck here.
        Press(DesktopKey.Tab, shift: true);
        Assert.Equal("after", view.Focused!.Name);
    }

    [Fact]
    public void ControlCCopiesOnlyWhenSomethingIsSelected()
    {
        KeyPress copy = new(DesktopKey.Character, 'c', Control: true);
        Append("hello there\n");
        Assert.True(view.Wants(copy));

        Drag((0, 0), (5, 0));
        Assert.False(view.Wants(copy));
        view.Do(EditCommand.Copy, clipboard);

        Assert.Equal("hello", clipboard.Text);
        Assert.True(view.Wants(copy));
        Assert.Equal(control.Text.Length, control.Caret);
    }

    [Fact]
    public void AClickOnOutputLeavesTheCaretAlone()
    {
        Append("hello there\n> ");
        Type("abc");
        Press(DesktopKey.Left);

        Drag((2, 0), (2, 0));

        Type("!");
        Assert.Equal("ab!c", view.TextOf(area));
    }

    [Fact]
    public void ASelectionStaysOnTheWordsItWasOn()
    {
        Append("hello there\n");
        Drag((0, 0), (5, 0));
        Append("more\n");
        Assert.Equal((0, 5), control.Selection);

        for (var line = 0; line < 7; line++)
            Append($"{line}\n");
        Assert.Equal((0, 0), (control.Selection.End - control.Selection.Start, control.Selection.Start - control.Text.Length));
    }

    [Fact]
    public void OneLineIsPastedAndSeveralAreAskedAbout()
    {
        clipboard.Text = "info\r\n";
        view.Do(EditCommand.Paste, clipboard);
        Assert.Equal("Changed:info", Told());

        clipboard.Text = "a\r\nb\n";
        view.Do(EditCommand.Paste, clipboard);
        Assert.Equal("Pasted:a\nb", Told());
        Assert.Equal("info", view.TextOf(area));
    }

    [Fact]
    public void ItKeepsOnlySoManyLines()
    {
        for (var line = 1; line <= 20; line++)
            Append($"{line}\n", line % 2 == 0 ? ColorRole.Good : null);
        Type("x");

        Assert.Equal("13\n14\n15\n16\n17\n18\n19\n20\nx", control.Text);
        Assert.Equal(
            [(0, 3, null), (3, 6, ColorRole.Good)],
            control.Colors.Within(0, 6));

        view.ClearOutput(area);
        Assert.Equal("x", control.Text);
        Assert.Empty(control.Colors.Within(0, 1));
        Append("a\n", ColorRole.Warning);
        Assert.Equal([(0, 2, ColorRole.Warning)], control.Colors.Within(0, 3));
    }

    [Fact]
    public void NewOutputFollowsUnlessSomeoneScrolledUp()
    {
        for (var line = 1; line <= 8; line++)
            Append($"{line}\n");
        Assert.True(control.Bar.IsAtEnd);

        view.Scroll(10, 10, -2 * Line);
        var top = Top();
        Append("9\n");
        Assert.Equal(top, Top());

        Type("x");
        Assert.True(control.Bar.IsAtEnd);
        Press(DesktopKey.Home, control: true);
        Assert.Equal(0, control.Bar.Offset);

        string Top()
        {
            var line = control.Flow.Lines[control.Bar.Offset / Line];
            return control.Text.Substring(line.Start, line.Length);
        }
    }

    [Fact]
    public void ALogThatsOnlyReadPassesNothingOn()
    {
        OutputAreaTests log = new("readOnly=\"true\"");
        log.Append("one\n");
        log.Type("x");
        log.Press(DesktopKey.Up);
        log.Press(DesktopKey.Enter);
        Assert.Equal("one\n", log.control.Text);
        Assert.Equal("", log.Told());

        log.Press(DesktopKey.Tab);
        Assert.Equal("after", log.view.Focused!.Name);
    }

    // What's typed has no colour of its own, and here a line starts part way through it.
    [Fact]
    public void ALongWordThatWrapsAfterTheOutputIsDrawn()
    {
        Append("> ", ColorRole.Folder);
        Type("echo " + new string('x', 40));
        Assert.Equal(7, control.Flow.Lines[1].Start);
        Assert.Empty(control.Colors.Within(7, 20));

        RecordingPainter painter = new();
        ViewPainter.Draw(painter, new DesktopLook(new Appearance()), view, new(0, 0, 300, 200), isFront: true);
        Assert.Contains(painter.Texts, text => text.Text == new string('x', 21));
    }

    [Fact]
    public void ItsDrawnInItsOwnColoursAndFontAndInDark()
    {
        RecordingPainter painter = new();
        DesktopLook look = new(new Appearance());
        Append("notes/", ColorRole.Folder);
        Append(" ok\n> ");

        ViewPainter.Draw(painter, look, view, new(0, 0, 300, 200), isFront: true);

        var dark = new DesktopLook(new Appearance { IsDark = true });
        Assert.Equal(dark.Role(ColorRole.InputBackground), painter.Fills[0].Paint.Middle);
        var first = painter.Texts.Where(text => text.Text == "notes/ ok").ToArray();
        Assert.Equal([dark.Role(ColorRole.Folder), dark.Role(ColorRole.Text)], first.Select(text => text.Color));
        Assert.Equal(first[0].Clip.Right, first[1].Clip.X);
        Assert.Equal(control.Inside.X + (6 * Letter), first[1].Clip.X);

        // The block is filled in front, and an outline behind.
        Assert.Contains(painter.Fills, fill => fill.Area == new Rhodium.Desktop.Drawing.Rect(control.Inside.X + (2 * Letter), control.Inside.Y + Line, Letter, Line));
        var filled = painter.Fills.Count;
        painter.Fills.Clear();
        ViewPainter.Draw(painter, look, view, new(0, 0, 300, 200), isFront: false);
        Assert.Equal(filled + 1, painter.Fills.Count);
    }

    [Fact]
    public void WrappingALittleGivesWhatWrappingItAllWould()
    {
        Random random = new(3);
        FakeTypeface typeface = new();
        var text = "";
        TextFlow flow = new(text, 60, 20, typeface);
        for (var edit = 0; edit < 2000; edit++)
        {
            var at = random.Next(text.Length + 1);
            var removed = random.Next(Math.Min(12, text.Length - at + 1));
            var added = string.Concat(Enumerable.Range(0, random.Next(9)).Select(_ => "ab \n"[random.Next(4)]));
            text = text.Remove(at, removed).Insert(at, added);
            flow = new TextFlow(text, 60, 20, typeface, flow);
            Assert.Equal(new TextFlow(text, 60, 20, typeface).Lines, flow.Lines);
        }
    }
}
