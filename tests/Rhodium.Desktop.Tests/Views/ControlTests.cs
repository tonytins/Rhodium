using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Editing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Views.Controls;
using Rhodium.Interface.Documents;

namespace Rhodium.Tests.Views;

/// <summary>Each control as a person uses it, through the view that holds it.</summary>
public sealed class ControlTests
{
    private readonly Clipboard clipboard = new();
    private TimeSpan now = TimeSpan.FromSeconds(10);
    private InterfaceView view = null!;

    private void Show(string contents, int width = 300, int height = 200, bool isResizable = false) =>
        view = new InterfaceView(InterfaceReader.Parse($"""
            <Interface><Window width="{width}" height="{height}" resizable="{(isResizable ? "true" : "false")}" minWidth="10" minHeight="10"/>{contents}</Interface>
            """), new FakeTypeface());

    private T Named<T>(string name)
        where T : InterfaceElement => (T)view.Document.Find(name)!;

    private string Says(string name) => view.TextOf(Named<LabelledElement>(name));

    private void Press(DesktopKey key, bool shift = false, bool control = false) =>
        view.Press(new KeyPress(key, '\0', control, shift), now);

    private void Type(string text)
    {
        foreach (var character in text)
            view.Press(new KeyPress(DesktopKey.Character, character), now);
    }

    private void Click(int x, int y, bool isSecond = false)
    {
        now += isSecond ? TimeSpan.FromSeconds(0.1) : TimeSpan.FromSeconds(5);
        view.PointerDown(x, y, now);
        view.PointerUp(x, y);
    }

    private void ClickOn(string name) => Click(Middle(name).X, Middle(name).Y);

    private (int X, int Y) Middle(string name)
    {
        var area = view.AreaOf(view.Document.Find(name)!);
        return (area.X + (area.Width / 2), area.Y + (area.Height / 2));
    }

    private void ClickItem(string name, int index, bool isSecond = false)
    {
        var area = view.AreaOf(Named<ItemsElement>(name), index);
        Click(area.X + 5, area.Y + 5, isSecond);
    }

    // Each thing reported since the last time, as its name, its kind, and whichever value it has.
    private string Told() => string.Join(' ', view.TakeEvents().Select(happened =>
        $"{happened.Name}:{happened.Kind}{(happened.Text ?? happened.Value?.ToString("0.##") ?? happened.Item ?? (happened.Index + 1)?.ToString()) switch
        {
            null => "",
            var value => $"={value}",
        }}"));

    private const string Form = """
        <TextField name="who" x="0" y="0" width="100" text="Ada" maximumLength="8"/>
        <TextField name="word" x="0" y="30" width="100" secure="true"/>
        <Button name="save" x="0" y="60" width="50" default="true"/>
        <Button name="drop" x="60" y="60" width="50" keys="d Escape"/>
        """;

    [Fact]
    public void TabbingToAFieldSelectsItSoTypingReplacesIt()
    {
        Show(Form);
        Press(DesktopKey.Tab);
        Type("Bo");

        Assert.Equal("Bo", Says("who"));
        Assert.Equal("who:Changed=B who:Changed=Bo", Told());
    }

    [Fact]
    public void AFieldKeepsLettersFromTheButtons()
    {
        Show(Form);
        ClickOn("who");
        Type("d");
        Assert.Equal("Adad", Says("who"));
        Assert.DoesNotContain("drop", Told(), StringComparison.Ordinal);
    }

    [Fact]
    public void EscapeFirstPutsAFieldBackAndThenAnswers()
    {
        Show(Form);
        ClickOn("who");
        Type("!");
        Told();

        Press(DesktopKey.Escape);
        Assert.Equal("who:Changed=Ada", Told());
        Press(DesktopKey.Escape);
        Assert.Equal("drop:Pressed", Told());
    }

    [Fact]
    public void EnterInAFormAnswersIt()
    {
        Show(Form);
        ClickOn("who");
        Press(DesktopKey.Enter);
        Assert.Equal("save:Pressed", Told());

        view.SetDisabled(Named<ButtonElement>("save"), true);
        Press(DesktopKey.Enter);
        Assert.Equal("who:Submitted=Ada", Told());
    }

    [Fact]
    public void AButtonDoesntTakeTheKeyboardFromAField()
    {
        Show(Form);
        ClickOn("who");
        ClickOn("save");
        Type("s");
        Assert.Equal("Adas", Says("who"));
    }

    [Fact]
    public void TypingStopsAtTheMostAFieldHoldsButCodeDoesnt()
    {
        Show(Form);
        Press(DesktopKey.Tab);
        Type("123456789");
        Assert.Equal("12345678", Says("who"));

        view.TakeEvents();
        view.SetText(Named<TextFieldElement>("who"), "Someone\nelse entirely");
        Assert.Equal("Someone else entirely", Says("who"));
        Assert.Empty(view.TakeEvents());
    }

    [Fact]
    public void TheClipboardGoesBetweenFieldsButNotOutOfASecureOne()
    {
        Show(Form);
        Press(DesktopKey.Tab);
        view.Do(EditCommand.Copy, clipboard);
        Assert.Equal("Ada", clipboard.Text);

        Press(DesktopKey.Tab);
        Assert.False(view.Can(EditCommand.Cut, clipboard));
        view.Do(EditCommand.Paste, clipboard);
        Assert.Equal("Ada", Says("word"));

        clipboard.Text = "same";
        view.Do(EditCommand.SelectAll, clipboard);
        Assert.False(view.Can(EditCommand.Copy, clipboard));
        view.Do(EditCommand.Copy, clipboard);
        view.Do(EditCommand.Cut, clipboard);
        Assert.Equal(("same", "Ada"), (clipboard.Text, Says("word")));

        view.Do(EditCommand.Undo, clipboard);
        Assert.Equal("", Says("word"));
        Assert.False(view.Can(EditCommand.Undo, clipboard));
        view.Do(EditCommand.Redo, clipboard);
        Assert.Equal("Ada", Says("word"));
    }

    [Fact]
    public void PastingLinesIntoAFieldMakesThemOne()
    {
        Show(Form);
        Press(DesktopKey.Tab);
        clipboard.Text = "a\r\nb\tc\u0007";
        view.Do(EditCommand.Paste, clipboard);
        Assert.DoesNotContain(Says("who"), char.IsControl);
        Assert.StartsWith("a b", Says("who"), StringComparison.Ordinal);
    }

    [Fact]
    public void ADoubleClickSelectsAWordAndADragSelectsAcross()
    {
        Show("""<TextField name="a" x="0" y="0" width="200" text="one two"/>""");
        var letter = new FakeTypeface().Measure("a", ((TextControl)view.ControlOf(Named<TextFieldElement>("a"))!).Size);
        var x = TextControl.Sides + (letter * 5);
        Click(x, 10);
        Click(x, 10, isSecond: true);
        view.Do(EditCommand.Copy, clipboard);
        Assert.Equal("two", clipboard.Text);

        now += TimeSpan.FromSeconds(5);
        view.PointerDown(TextControl.Sides + letter, 10, now);
        view.PointerMoved(TextControl.Sides + (letter * 3), 10);
        view.PointerUp(TextControl.Sides + (letter * 3), 10);
        view.PointerMoved(200, 10);
        view.Do(EditCommand.Copy, clipboard);
        Assert.Equal("ne", clipboard.Text);
    }

    [Fact]
    public void ALongFieldSlidesOnlyAsFarAsTheCaret()
    {
        Show("""<TextField name="a" x="0" y="0" width="60" text="abcdefghijklmnopqrstuvwxyz"/>""");
        var control = (TextControl)view.ControlOf(Named<TextFieldElement>("a"))!;
        Click(10, 10);
        Assert.Equal(0, control.Slide);
        Press(DesktopKey.End);
        Assert.True(control.Slide > 0);
        Press(DesktopKey.Home);
        Assert.Equal(0, control.Slide);
    }

    private const string Bar = """
        <Toolbar><Button name="back" symbol="back"/><TextField name="path" text="/mnt"/></Toolbar>
        <List name="files" x="0" right="0" y="0"><Item text="One"/></List>
        <Button name="go" x="0" y="100" width="50" default="true"/>
        """;

    [Fact]
    public void TheTitleBarsFieldAnswersOnlyToEnter()
    {
        Show(Bar);
        view.Focus(Named<TextFieldElement>("path"));
        Type("/a");
        view.TakeEvents();
        Press(DesktopKey.Enter);
        Assert.Equal("path:Submitted=/a", Told());

        Type("b");
        ClickOn("back");
        Assert.Equal("/ab", Says("path"));
        ClickOn("files");
        Assert.Equal("/a", Says("path"));
    }

    [Fact]
    public void AnAreaTakesLinesAndGoesBetweenThem()
    {
        Show("""<TextArea name="a" x="0" y="0" width="200" height="100"/><Button name="ok" x="0" y="120" width="50" default="true"/>""");
        ClickOn("a");
        Type("abcdef");
        Press(DesktopKey.Enter);
        Type("gh");
        Press(DesktopKey.Enter);
        Type("ijklmn");
        Assert.Equal("abcdef\ngh\nijklmn", Says("a"));

        // The short line doesn't lose the place across.
        Press(DesktopKey.Up);
        Press(DesktopKey.Up);
        Type("!");
        Assert.Equal("abcdef!\ngh\nijklmn", Says("a"));

        Press(DesktopKey.Home);
        Press(DesktopKey.End, shift: true);
        Press(DesktopKey.Backspace);
        Press(DesktopKey.End, control: true);
        Type(".");
        Assert.Equal("\ngh\nijklmn.", Says("a"));
    }

    [Fact]
    public void AnAreaThatFollowsStaysAtTheEndUntilSomeoneScrollsUp()
    {
        Show("""<TextArea name="a" x="0" y="0" width="200" height="60" readOnly="true" follows="true"/>""");
        var area = Named<TextAreaElement>("a");
        var bar = ((TextControl)view.ControlOf(area)!).Bar;
        var text = "1\n2\n3\n4\n5\n6\n7\n8";
        view.SetText(area, text);
        Assert.True(bar.IsAtEnd && bar.Offset > 0);

        view.Scroll(10, 10, -40);
        var offset = bar.Offset;
        view.SetText(area, text + "\n9");
        Assert.Equal(offset, bar.Offset);

        ClickOn("a");
        Type("x");
        Press(DesktopKey.Enter);
        Press(DesktopKey.Delete);
        Assert.Equal(text + "\n9", Says("a"));
        Press(DesktopKey.Home);
        Assert.Equal(0, bar.Offset);
    }

    private const string Files = """
        <List name="files" x="0" y="0" width="200" height="80">
          <Item name="a" text="Apples"/><Item name="b" text="Bread"/><Item name="c" text="Butter"/><Item text="Cheese"/><Item text="Dates"/><Item text="Eggs"/>
        </List>
        """;

    [Fact]
    public void AClickChoosesAndASecondOpens()
    {
        Show(Files);
        ClickItem("files", 1);
        Assert.Equal("files:Chosen=b", Told());
        ClickItem("files", 1, isSecond: true);
        Assert.Equal("files:Opened=b", Told());

        // A slow second click is only another click, and so is a quick one on something else.
        ClickItem("files", 1);
        ClickItem("files", 2, isSecond: true);
        Assert.Equal("files:Chosen=c", Told());
    }

    [Fact]
    public void AListWorksFromTheKeyboard()
    {
        Show(Files + """<Button name="ok" x="0" y="100" width="50" default="true"/>""");
        Press(DesktopKey.Tab);
        Press(DesktopKey.Enter);
        Assert.Equal("ok:Pressed", Told());

        Press(DesktopKey.Down);
        Press(DesktopKey.Up);
        Type("bb");
        Press(DesktopKey.Enter);
        Assert.Equal("files:Chosen=a files:Chosen=b files:Chosen=c files:Opened=c", Told());

        Press(DesktopKey.End);
        var list = Named<ListElement>("files");
        Assert.Equal(5, view.ChosenIn(list));
        Assert.True(view.AreaOf(list, 5).Bottom <= view.AreaOf(list).Bottom);
        Press(DesktopKey.PageUp);
        Assert.InRange(view.ChosenIn(list)!.Value, 1, 4);
    }

    [Fact]
    public void ReplacingItemsChoosesNothingAndStartsAtTheTop()
    {
        Show(Files);
        var list = Named<ListElement>("files");
        view.SetChosen(list, 5);
        view.SetItems(list, [new InterfaceItem(null, "New")]);

        Assert.Null(view.ChosenIn(list));
        Assert.Equal(1, view.AreaOf(list, 0).Y);
        Assert.Empty(view.TakeEvents());
        Assert.Throws<ArgumentOutOfRangeException>(() => view.SetChosen(list, 1));
    }

    [Fact]
    public void AClickBelowTheItemsChoosesNothing()
    {
        Show("""<List name="a" x="0" y="0" width="100" height="100"><Item text="One"/></List>""");
        ClickItem("a", 0);
        Click(50, 90);
        Assert.Equal("a:Chosen=1 a:Chosen", Told());
    }

    [Fact]
    public void AGridsArrowsGoAcrossAndDown()
    {
        var items = string.Concat(Enumerable.Range(1, 5).Select(number => $"<Item text=\"{number}\"/>"));
        Show($"""<Grid name="a" x="0" y="0" width="236" height="200">{items}</Grid>""");
        var grid = Named<GridElement>("a");
        Press(DesktopKey.Tab);
        List<int?> visited = [];
        foreach (var key in (DesktopKey[])[DesktopKey.Right, DesktopKey.Right, DesktopKey.Right, DesktopKey.Down, DesktopKey.Down, DesktopKey.Up, DesktopKey.Left])
        {
            Press(key);
            visited.Add(view.ChosenIn(grid));
        }

        Assert.Equal([0, 1, 2, 4, 4, 1, 0], visited);
    }

    // Cells are 78 wide and 86 apart, so there's room for 2 columns of 3.
    private GridElement ShowFlowingDown(int count)
    {
        var items = string.Concat(Enumerable.Range(1, count).Select(number => $"<Item text=\"{number}\"/>"));
        Show($"""<Grid name="a" x="0" right="0" y="0" bottom="0" flow="down">{items}</Grid>""", 180, 276, isResizable: true);
        return Named<GridElement>("a");
    }

    [Fact]
    public void AGridThatFlowsDownFillsAColumnBeforeTheNext()
    {
        var grid = ShowFlowingDown(5);

        var (first, third, fourth) = (view.AreaOf(grid, 0), view.AreaOf(grid, 2), view.AreaOf(grid, 3));

        Assert.Equal(6, view.FitsIn(grid));
        Assert.Equal(first.X, third.X);
        Assert.True(third.Y > first.Y);
        Assert.Equal(first.Y, fourth.Y);
        Assert.True(fourth.X >= first.X + first.Width);
    }

    [Fact]
    public void ItsArrowsFollowTheColumnsAndNeverReachWhatDoesntFit()
    {
        var grid = ShowFlowingDown(5);
        Press(DesktopKey.Tab);
        List<int?> visited = [];
        foreach (var key in (DesktopKey[])[DesktopKey.Down, DesktopKey.Down, DesktopKey.Down, DesktopKey.Right, DesktopKey.Left, DesktopKey.End, DesktopKey.Home, DesktopKey.Up])
        {
            Press(key);
            visited.Add(view.ChosenIn(grid));
        }

        Assert.Equal([0, 1, 2, 4, 1, 4, 0, 0], visited);

        grid = ShowFlowingDown(9);
        Press(DesktopKey.Tab);
        Press(DesktopKey.End);
        Assert.Equal(5, view.ChosenIn(grid));
        Type("9");
        Assert.Equal(5, view.ChosenIn(grid));
    }

    [Fact]
    public void ItSaysWhenHowManyFitChanges()
    {
        var grid = ShowFlowingDown(9);
        view.AreaOf(grid);
        Told();

        view.Resize(181, 276);
        Assert.Equal("", Told());

        view.Resize(180, 190);
        Assert.Equal("a:Resized", Told());
        Assert.Equal(4, view.FitsIn(grid));
    }

    [Fact]
    public void AHugeListOnlyLooksAtWhatCanBeSeen()
    {
        Show(Files);
        var list = Named<ListElement>("files");
        view.SetItems(list, [.. Enumerable.Range(0, 10_000).Select(number => new InterfaceItem(null, $"{number}"))]);
        view.SetChosen(list, 9_999);
        var control = (ItemsControl)view.ControlOf(list)!;
        Assert.InRange(control.Seen.End - control.Seen.First, 1, 10);
        Assert.Equal(10_000, control.Seen.End);
    }

    private const string Panes = """
        <Sidebar width="100"><List name="pages"><Item name="p1" text="One" pane="one"/><Item name="p2" text="Two" pane="two"/></List></Sidebar>
        <Pane name="one"><TextField name="first" x="0" y="0" width="80"/></Pane>
        <Pane name="two"><Button name="second" x="0" y="0" width="80" keys="s" default="true"/></Pane>
        """;

    [Fact]
    public void ChoosingAnItemShowsItsPaneAndNothingInTheOthersAnswers()
    {
        Show(Panes);
        Assert.Equal((true, false), (view.IsShown(Named<TextFieldElement>("first")), view.IsShown(Named<ButtonElement>("second"))));
        Press(DesktopKey.Enter);
        Type("s");
        Assert.Equal("", Told());

        Click(10, 10);
        Assert.Equal("first", view.Focused?.Name);
        ClickItem("pages", 1);
        Assert.Equal("pages:Chosen=p2", Told());
        Assert.False(view.IsShown(Named<TextFieldElement>("first")));
        Type("s");
        Assert.Equal("second:Pressed", Told());
        Assert.Throws<InvalidOperationException>(() => view.SetItems(Named<ListElement>("pages"), []));
        Assert.Throws<ArgumentOutOfRangeException>(() => view.SetChosen(Named<ListElement>("pages"), null));
    }

    [Fact]
    public void JoinedButtonsChooseAPaneAndOneIsAlwaysChecked()
    {
        Show("""
            <Toolbar><HStack joined="true"><Button name="icons" pane="one"/><Button name="list" pane="two"/></HStack></Toolbar>
            <Pane name="one"><TextField name="first" x="0" y="0" width="80"/></Pane>
            <Pane name="two"><TextField name="second" x="0" y="0" width="80"/></Pane>
            """);
        Assert.Equal((true, "icons"), (view.IsShown(Named<TextFieldElement>("first")), Checked()));

        ClickOn("list");
        Assert.Equal((true, false, "list"),
            (view.IsShown(Named<TextFieldElement>("second")), view.IsShown(Named<TextFieldElement>("first")), Checked()));
        ClickOn("list");
        Assert.Equal(("list", "list:Pressed list:Pressed"), (Checked(), Told()));

        // Code can choose too, but never leave none showing.
        view.SetChecked(Named<ButtonElement>("icons"), true);
        view.SetChecked(Named<ButtonElement>("list"), false);
        Assert.Equal(("icons", ""), (Checked(), Told()));
        Assert.Throws<InvalidOperationException>(() => view.SetChecked(Named<ButtonElement>("icons"), false));

        string Checked() => string.Join(' ', view.Document.Elements.OfType<ButtonElement>().Where(view.IsChecked).Select(button => button.Name));
    }

    [Fact]
    public void CodeGivingTheKeyboardShowsItOnlyToSomeoneUsingOne()
    {
        Show("""<List name="a" x="0" y="0" width="50"><Item text="One"/></List><Button name="b" x="0" y="50" width="50"/>""");
        view.Focus(Named<ListElement>("a"));
        Assert.Equal(("a", false), (view.Focused?.Name, view.ShowsFocus));

        Press(DesktopKey.Down);
        view.Focus(Named<ButtonElement>("b"));
        Assert.Equal(("b", true), (view.Focused?.Name, view.ShowsFocus));
    }

    [Fact]
    public void APaneGoingAwayTakesTheKeyboardWithIt()
    {
        Show(Panes);
        view.Focus(Named<TextFieldElement>("first"));
        view.SetChosen(Named<ListElement>("pages"), 1);
        view.AreaOf(Named<TextFieldElement>("first"));
        Assert.Null(view.Focused);
        Assert.False(view.Focus(Named<TextFieldElement>("first")));
    }

    [Fact]
    public void ASliderGoesByItsStepsAndSaysWhenItsLetGo()
    {
        Show("""<Slider name="a" x="0" y="0" width="115" min="0" max="10" step="4" value="0"/>""");
        var slider = Named<SliderElement>("a");
        now += TimeSpan.FromSeconds(1);
        view.PointerDown(view.KnobAt(slider, 0) + 3, 9, now);
        Assert.Equal("", Told());
        view.PointerMoved(view.KnobAt(slider, 4) + 3, 9);
        view.PointerMoved(999, 9);
        Assert.Equal("a:Changed=4 a:Changed=8", Told());
        view.PointerUp(999, 9);
        Assert.Equal("a:Settled=8", Told());

        view.Focus(slider);
        Press(DesktopKey.Left);
        Assert.Equal("a:Changed=4 a:Settled=4", Told());
        Press(DesktopKey.Home);
        Press(DesktopKey.Home);
        Assert.Equal("a:Changed=0 a:Settled=0", Told());
        view.SetValue(slider, 99);
        Assert.Equal((8.0, ""), (view.ValueOf(slider), Told()));
    }

    [Fact]
    public void AProgressBarIsOnlyLookedAt()
    {
        Show("""<ProgressBar name="a" x="0" y="0" width="100" max="4"/><Button name="b" x="0" y="50" width="9"/>""");
        ClickOn("a");
        Press(DesktopKey.Tab);
        Assert.Equal("b", view.Focused?.Name);
        view.SetValue(Named<ProgressBarElement>("a"), 3);
        Assert.Equal(3, view.ValueOf(Named<ProgressBarElement>("a")));
        Assert.Empty(view.TakeEvents());
    }

    [Fact]
    public void ARegionSaysWhereTheMouseIsAndWhenItsSizeChanges()
    {
        Show("""<Region name="a" x="10" right="10" y="10" bottom="10"/>""", isResizable: true);
        now += TimeSpan.FromSeconds(1);
        view.PointerDown(31, 21, now);
        view.PointerMoved(31, 21);
        view.PointerMoved(5, 21);
        view.PointerUp(5, 21);
        var events = view.TakeEvents();
        Assert.Equal([ViewEventKind.Pressed, ViewEventKind.Moved, ViewEventKind.Released], events.Select(happened => happened.Kind));
        Assert.Equal([(20, 10), (-6, 10), (-6, 10)], events.Select(happened => happened.Point!.Value));

        view.Resize(400, 200);
        Assert.Equal((378, 178), Assert.Single(view.TakeEvents()).Size);
        Assert.Equal((378, 178), view.SizeOf(Named<RegionElement>("a")));
    }

    [Fact]
    public void AControlThatsTurnedOffIgnoresEverything()
    {
        Show(Files);
        Press(DesktopKey.Tab);
        view.SetDisabled(Named<ListElement>("files"), true);
        ClickItem("files", 1);
        Press(DesktopKey.Down);
        Press(DesktopKey.Tab);
        Assert.Null(view.Focused);
        Assert.Empty(view.TakeEvents());
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(40, 30)]
    public void AWindowTooSmallForItsControlsIsOnlyCutOff(int width, int height)
    {
        Show(Bar + """<TextArea name="t" x="0" right="0" y="0" bottom="0" text="some words"/><Grid name="g" x="0" right="0" y="0" bottom="0"><Item text="a"/></Grid>""", isResizable: true);
        view.Focus(Named<TextAreaElement>("t"));
        view.Resize(width, height);
        Type("x");
        Press(DesktopKey.Down);
        for (var x = -5; x < width + 5; x += 3)
            Click(x, 5);
        for (var stop = 0; stop < 6; stop++)
            Press(DesktopKey.Tab);
    }

    private const string Choices = """
        <Checkbox name="motion" x="0" y="0" width="100" text="Motion" checked="true"/>
        <Popup name="theme" x="0" y="30" width="100"><Item name="light" text="Light"/><Item name="dark" text="Dark"/></Popup>
        <Swatches name="accent" x="0" y="70" width="90"><Item name="r" text="Red" color="#FF0000"/><Item name="g" text="Green" color="good"/><Item name="b" text="Blue" color="accent"/><Item name="l" text="Lime" color="#80FF00"/></Swatches>
        <Button name="ok" x="200" y="0" width="50" default="true"/>
        """;

    private void ShowChoices() => Show(Choices);

    [Fact]
    public void ACheckboxChangesOnceTheMouseComesUpOnIt()
    {
        ShowChoices();
        var motion = Named<CheckboxElement>("motion");
        Assert.True(view.IsChecked(motion));

        // Its label is part of it.
        view.PointerDown(80, 9, now);
        Assert.True(view.IsChecked(motion));
        view.PointerUp(80, 9);
        Assert.False(view.IsChecked(motion));
        Assert.False(Assert.Single(view.TakeEvents()).IsChecked);

        view.PointerDown(5, 9, now);
        view.PointerUp(5, 60);
        Assert.False(view.IsChecked(motion));
        Assert.Empty(view.TakeEvents());
    }

    [Fact]
    public void SpaceChangesACheckboxAndEnterAnswers()
    {
        ShowChoices();
        Press(DesktopKey.Tab);
        Type(" ");
        Press(DesktopKey.Enter);
        Assert.False(view.IsChecked(Named<CheckboxElement>("motion")));
        Assert.Equal("motion:Changed ok:Pressed", Told());

        // Code already knows what it did.
        view.SetChecked(Named<CheckboxElement>("motion"), true);
        Assert.Empty(view.TakeEvents());
    }

    [Fact]
    public void APopupAlwaysHasSomethingChosen()
    {
        ShowChoices();
        var theme = Named<PopupElement>("theme");
        Assert.Equal(0, view.ChosenIn(theme));
        view.SetChosen(theme, 1);
        Assert.Throws<ArgumentOutOfRangeException>(() => view.SetChosen(theme, null));

        view.SetItems(theme, [new InterfaceItem(null, "One"), new InterfaceItem(null, "Two")]);
        Assert.Equal(0, view.ChosenIn(theme));
        view.SetItems(theme, []);
        Assert.Null(view.ChosenIn(theme));
        ClickOn("theme");
        Assert.Null(view.TakeOpening());
    }

    [Fact]
    public void APopupAsksToOpenByMouseOrKey()
    {
        ShowChoices();
        ClickOn("theme");
        Assert.NotNull(view.TakeOpening());
        Assert.Null(view.TakeOpening());
        foreach (var key in (DesktopKey[])[DesktopKey.Up, DesktopKey.Down])
        {
            Press(key);
            Assert.NotNull(view.TakeOpening());
        }

        Type(" ");
        Assert.NotNull(view.TakeOpening());
        Press(DesktopKey.Enter);
        Assert.Null(view.TakeOpening());
        Assert.Equal("ok:Pressed", Told());
    }

    [Fact]
    public void SwatchesGoOntoAnotherRowAndArrowsFollow()
    {
        ShowChoices();
        var accent = Named<SwatchesElement>("accent");
        Assert.Equal(54, view.AreaOf(accent).Height);
        Assert.Null(view.ChosenIn(accent));
        view.Focus(accent);
        List<int?> visited = [];
        foreach (var key in (DesktopKey[])[DesktopKey.Down, DesktopKey.Down, DesktopKey.Right, DesktopKey.Up, DesktopKey.Up, DesktopKey.Right, DesktopKey.End, DesktopKey.Home])
        {
            Press(key);
            visited.Add(view.ChosenIn(accent));
        }

        Assert.Equal([0, 3, 3, 0, 0, 1, 3, 0], visited);
        Type("b");
        Assert.Equal(2, view.ChosenIn(accent));
        view.TakeEvents();
        var place = view.AreaOf(accent, 3);
        Click(place.X + 2, place.Y + 2);
        Assert.Equal("accent:Chosen=l", Told());
        Click(85, 120);
        Assert.Equal(3, view.ChosenIn(accent));
    }

    [Fact]
    public void AChoiceThatsTurnedOffStaysAsItIs()
    {
        ShowChoices();
        foreach (var name in (string[])["motion", "theme", "accent"])
        {
            view.SetDisabled(view.Document.Find(name)!, true);
            var area = view.AreaOf(view.Document.Find(name)!);
            Click(area.X + 8, area.Y + 8);
        }

        Assert.Null(view.TakeOpening());
        Assert.Empty(view.TakeEvents());
    }

    // Six buttons, 35 apart, on a page 100 tall: 226 pixels of them, and 126 out of sight.
    private const string Page = """
        <Scroll name="page" x="0" right="0" y="0" height="100" padding="12">
          <Button name="b1"/><Button name="b2"/><Button name="b3"/><Button name="b4"/><Button name="b5"/><Button name="b6"/>
        </Scroll>
        <Button name="below" x="0" y="150" width="50"/>
        """;

    private int ScrolledBy() => view.ScrolledIn(Named<ScrollElement>("page")).Offset;

    [Fact]
    public void APageScrollsByTheWheelAndNoFurtherThanItsEnd()
    {
        Show(Page);
        Assert.Equal((0, 126), view.ScrolledIn(Named<ScrollElement>("page")));

        // Over a button, which has no use for the wheel, and over the page itself.
        view.Scroll(20, 20, 30);
        Assert.Equal((30, 12 - 30), (ScrolledBy(), view.AreaOf(Named<ButtonElement>("b1")).Y));
        view.Scroll(4, 50, 1000);
        Assert.Equal(126, ScrolledBy());
        Assert.Equal(100 - 12, view.AreaOf(Named<ButtonElement>("b6")).Bottom);
        view.Scroll(20, 140, -1000);
        Assert.Equal(126, ScrolledBy());
        view.Scroll(20, 50, -1000);
        Assert.Equal(0, ScrolledBy());
    }

    [Fact]
    public void WhatsScrolledOutOfSightCantBeClicked()
    {
        Show(Page);

        // It's at 117, below the page, where nothing is.
        Assert.Null(view.ControlAt(20, 120));
        view.Scroll(20, 50, 1000);
        Assert.Null(view.ControlAt(20, -5));
        ClickOn("b6");
        Assert.Equal("b6:Pressed", Told());
    }

    [Fact]
    public void WhateverTabReachesComesIntoView()
    {
        Show(Page);
        for (var tab = 0; tab < 6; tab++)
        {
            Press(DesktopKey.Tab);
            var place = view.AreaOf(view.Focused!);
            Assert.InRange(place.Y, 0, 100 - place.Height);
        }

        Assert.Equal("b6", view.Focused!.Name);
        Assert.Equal(126, ScrolledBy());
        Press(DesktopKey.Tab);
        Assert.Equal("below", view.Focused!.Name);
        Press(DesktopKey.Tab);
        Assert.Equal(("b1", 0), (view.Focused!.Name, ScrolledBy()));
    }

    [Fact]
    public void PageUpAndPageDownTurnThePageWhereverTheKeyboardIs()
    {
        Show(Page);
        Press(DesktopKey.PageDown);
        Assert.Equal(90, ScrolledBy());
        view.Focus(Named<ButtonElement>("below"));
        Press(DesktopKey.PageDown);
        Assert.Equal(126, ScrolledBy());
        Press(DesktopKey.PageUp);
        Assert.Equal(36, ScrolledBy());
    }

    [Fact]
    public void APageWithNothingToGoToIsSomewhereToGoItself()
    {
        Show("""
            <Scroll name="page" x="0" right="0" y="0" height="50"><Text name="words" text="One&#10;Two&#10;Three&#10;Four&#10;Five" overflow="wrap"/></Scroll>
            <Button name="ok" x="0" y="150" width="50"/>
            """);
        Press(DesktopKey.Tab);
        Assert.Equal("page", view.Focused!.Name);
        Press(DesktopKey.Down);
        Assert.Equal(20, ScrolledBy());
        Press(DesktopKey.End);
        Assert.Equal(59, ScrolledBy());

        // Once it all fits, it isn't.
        view.SetText(Named<TextElement>("words"), "One");
        Assert.Equal(0, ScrolledBy());
        Assert.Null(view.Focused);
        Press(DesktopKey.Tab);
        Assert.Equal("ok", view.Focused!.Name);
    }

    [Fact]
    public void APagesBarTakesItsOwnRoomAndCanBeDragged()
    {
        Show(Page);
        Assert.Equal(300 - 24 - 13, view.AreaOf(Named<ButtonElement>("b1")).Width);
        view.PointerDown(295, 5, now);
        view.PointerMoved(295, 300);
        view.PointerUp(295, 300);
        Assert.Equal(126, ScrolledBy());
        Assert.Empty(view.TakeEvents());

        view.Resize(200, 200);
        Assert.Equal(200 - 24 - 13, view.AreaOf(Named<ButtonElement>("b1")).Width);
        Assert.Equal(126, ScrolledBy());
    }

    [Fact]
    public void AListOnAPageHasTheWheelOnlyWhileItScrolls()
    {
        Show("""
            <Scroll name="page" x="0" right="0" y="0" height="100" padding="0" spacing="0">
              <List name="short" height="30"><Item text="A"/><Item text="B"/><Item text="C"/></List>
              <List name="all"><Item text="D"/><Item text="E"/><Item text="F"/><Item text="G"/><Item text="H"/><Item text="I"/></List>
            </Scroll>
            """);
        view.Scroll(20, 10, 15);
        Assert.Equal(0, ScrolledBy());
        view.Scroll(20, 60, 15);
        Assert.Equal(15, ScrolledBy());

        // The arrows bring what they choose into view, though the list has no bar of its own.
        view.Focus(Named<ListElement>("all"));
        Press(DesktopKey.End);
        var last = view.AreaOf(Named<ListElement>("all"), 5);
        Assert.InRange(last.Bottom, 0, 100);
        Press(DesktopKey.Home);
        Assert.InRange(view.AreaOf(Named<ListElement>("all"), 0).Y, 0, 100);
    }

    [Theory]
    [InlineData("List")]
    [InlineData("Grid")]
    public void OnlyWhatHasTheKeyboardWearsTheAccent(string kind)
    {
        Show($"""
            <{kind} name="one" x="0" y="0" width="140" height="90"><Item text="First"/></{kind}>
            <{kind} name="two" x="150" y="0" width="140" height="90"><Item text="Second"/></{kind}>
            <TextField name="field" x="0" y="150" width="100"/>
            """);
        DesktopLook look = new(new Appearance());
        Assert.NotEqual(look.Selection.Text, look.SelectionBehind.Text);

        ClickItem("one", 0);
        ClickItem("two", 0);
        AssertColors(look.SelectionBehind.Text, look.Selection.Text);
        ClickItem("one", 0);
        AssertColors(look.Selection.Text, look.SelectionBehind.Text);
        AssertColors(look.SelectionBehind.Text, look.SelectionBehind.Text, isFront: false);
        ClickOn("field");
        AssertColors(look.SelectionBehind.Text, look.SelectionBehind.Text);

        void AssertColors(Rhodium.Interface.Color first, Rhodium.Interface.Color second, bool isFront = true)
        {
            RecordingPainter painter = new();
            ViewPainter.Draw(painter, look, view, new Rect(0, 0, 300, 200), isFront);
            Assert.Equal(first, Assert.Single(painter.Texts, text => text.Text == "First").Color);
            Assert.Equal(second, Assert.Single(painter.Texts, text => text.Text == "Second").Color);
        }
    }

    [Fact]
    public void ALabelWithNoRoomIsntDrawnOverItsNeighbours()
    {
        Show($"""<Tabs name="tabs" x="10" right="10" y="10" height="120">{string.Concat(Enumerable.Range(0, 100).Select(number => $"<Tab text='Tab {number}'/>"))}</Tabs>""");
        RecordingPainter painter = new();

        ViewPainter.Draw(painter, new DesktopLook(new Appearance()), view, new Rect(0, 0, 300, 200), isFront: true);

        Assert.Empty(painter.Texts);
    }

    private const string Tabs = """
        <Tabs name="tabs" x="10" y="10" width="200" height="120">
          <Tab name="general" text="General"><Button name="g" x="0" right="0" y="0" keys="G"/></Tab>
          <Tab name="sound" text="Sound"><TextField name="s" x="0" y="0" width="50"/><Button name="low" right="0" bottom="0" width="40"/></Tab>
          <Tab text="Keys"/>
        </Tabs>
        <Button name="after" x="0" y="150" width="50"/>
        """;

    [Fact]
    public void ATabShowsWhatItHoldsInTheRoomInsideTheBox()
    {
        Show(Tabs);
        Assert.True(view.IsShown(Named<ButtonElement>("g")));
        Assert.False(view.IsShown(Named<TextFieldElement>("s")));
        Assert.Equal((22, 47, 176), (view.AreaOf(Named<ButtonElement>("g")).X, view.AreaOf(Named<ButtonElement>("g")).Y, view.AreaOf(Named<ButtonElement>("g")).Width));

        view.SetChosen(Named<TabsElement>("tabs"), 1);
        Assert.False(view.IsShown(Named<ButtonElement>("g")));
        var low = view.AreaOf(Named<ButtonElement>("low"));
        Assert.Equal((198, 118), (low.Right, low.Bottom));
        Assert.Empty(view.TakeEvents());
        Assert.Throws<ArgumentOutOfRangeException>(() => view.SetChosen(Named<TabsElement>("tabs"), null));
        Assert.Throws<InvalidOperationException>(() => view.SetItems(Named<TabsElement>("tabs"), []));
    }

    [Fact]
    public void ATabIsChosenOnceTheMouseComesUpOnItsButton()
    {
        Show(Tabs);
        var sound = view.AreaOf(Named<TabsElement>("tabs"), 1);
        view.PointerDown(sound.X + 5, sound.Y + 5, now);
        Assert.Equal(0, view.ChosenIn(Named<TabsElement>("tabs")));
        view.PointerUp(sound.X + 5, sound.Y + 90);
        Assert.Empty(view.TakeEvents());
        Click(sound.X + 5, sound.Y + 5);
        Assert.Equal("tabs:Chosen=sound", Told());

        // The box around them isn't a button.
        Assert.Null(view.ControlAt(15, 120));
    }

    [Fact]
    public void ArrowsAndLettersChooseATabAndWhatsHiddenIsPassed()
    {
        Show(Tabs);
        Type("g");
        Assert.Equal("g:Pressed", Told());
        view.Focus(Named<TabsElement>("tabs"));
        Press(DesktopKey.Right);
        Press(DesktopKey.Right);
        Press(DesktopKey.Right);
        Assert.Equal("tabs:Chosen=sound tabs:Chosen=3", Told());

        // There's nothing in this one, so Tab goes past, and its neighbour's keys do nothing.
        Press(DesktopKey.Tab);
        Assert.Equal("after", view.Focused!.Name);
        Type("g");
        Assert.Empty(view.TakeEvents());
        view.Focus(Named<TabsElement>("tabs"));
        Type("s");
        Press(DesktopKey.Tab);
        Assert.Equal("s", view.Focused!.Name);

        // What had the keyboard is out of sight now.
        view.SetChosen(Named<TabsElement>("tabs"), 0);
        Assert.False(view.IsShown(Named<TextFieldElement>("s")));
        Assert.Null(view.Focused);
    }

    [Fact]
    public void TabsWithTooMuchToSayShareTheRoom()
    {
        Show("""<Tabs name="tabs" x="0" y="0" width="100" height="90"><Tab text="Something Long"/><Tab text="Something Longer"/></Tabs>""");
        var (first, second) = (view.AreaOf(Named<TabsElement>("tabs"), 0), view.AreaOf(Named<TabsElement>("tabs"), 1));
        Assert.Equal((0, 100), (first.X, second.Right));
        Assert.Equal(first.Right - 1, second.X);
        Assert.InRange(first.Width, 40, 50);
    }
}
