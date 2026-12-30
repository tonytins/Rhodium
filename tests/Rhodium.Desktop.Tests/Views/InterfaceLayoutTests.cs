using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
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

    [Fact]
    public void AToolbarIsInTheTitleBarAndItsFieldTakesWhatsLeft()
    {
        var view = View("""
            <Toolbar>
              <HStack name="pair" joined="true"><Button name="back" symbol="back"/><Button name="on" symbol="forward"/></HStack>
              <TextField name="path"/><Button name="go" text="Go"/>
            </Toolbar>
            """);

        Assert.Equal(new Rect(45, -33, 30, 27), Area(view, "back"));
        Assert.Equal(new Rect(74, -33, 30, 27), Area(view, "on"));

        // Its letters are 6 across, with 8 at each side and one for the edge.
        Assert.Equal(new Rect(363, -33, 29, 27), Area(view, "go"));
        Assert.Equal(new Rect(112, -33, 243, 27), Area(view, "path"));
        Assert.True(view.TitleRoom.IsEmpty);
        Assert.Equal("path", view.ControlAt(200, -20)?.Name);
    }

    [Fact]
    public void AToolbarWithNoFieldLeavesRoomForTheTitle()
    {
        var view = View("""<Toolbar><Button name="a" symbol="list"/></Toolbar>""");

        Assert.Equal(362, Area(view, "a").X);
        Assert.Equal(new Rect(45, -38, 309, 38), view.TitleRoom);

        view.Resize(20, 100);
        Assert.Equal(0, view.TitleRoom.Width);
    }

    [Fact]
    public void ASidebarIsBesideTheContentAndDoesntMoveIt()
    {
        var view = View("""<Sidebar width="100"><Text name="title" text="Places"/><List name="places"><Item text="Home"/></List></Sidebar><Button name="a" x="0" y="0" width="50"/>""");

        Assert.Equal(new Rect(-100, -26, 100, 326), view.AreaOf(view.Document.Sidebar!));
        Assert.Equal((-93, 86), (Area(view, "title").X, Area(view, "title").Width));
        Assert.Equal(DesktopLook.SidebarRowHeight, Area(view, "places").Height);
        Assert.Equal(new Rect(0, 0, 50, 27), Area(view, "a"));
    }

    [Fact]
    public void ABoxKeepsWhatItHoldsOffItsEdge()
    {
        var view = View("""<Box name="box" x="10" y="10" width="100"><Button name="a"/><Slider name="b"/></Box>""");

        Assert.Equal(new Rect(10, 10, 100, 24 + 27 + 8 + 18), Area(view, "box"));
        Assert.Equal(new Rect(22, 22, 76, 27), Area(view, "a"));
    }

    [Fact]
    public void AListIsAsTallAsItsRowsUntilItsToldOtherwise()
    {
        var view = View("""<List name="a" x="0" y="0" width="90"><Item text="1"/><Item text="2"/></List><List name="b" x="0" y="0" width="90" height="30" frame="false"/>""");

        Assert.Equal((DesktopLook.RowHeight * 2) + 2, Area(view, "a").Height);
        view.SetItems((ItemsElement)view.Document.Find("a")!, [new InterfaceItem(null, "1")]);
        Assert.Equal(DesktopLook.RowHeight + 2, Area(view, "a").Height);
        Assert.Equal(30, Area(view, "b").Height);
    }

    // The letters are 6 across and 17 tall, and a name has a pixel to spare.
    [Fact]
    public void AFormsControlsStartTogetherWithTheirNamesAtTheirRight()
    {
        var view = View("""
            <Form name="form" x="10" y="20" width="200" spacing="6">
              <Row name="theme" text="Theme"><Popup name="a" width="80"/></Row>
              <Row name="menu" text="Menu bar"><Checkbox name="b" text="B"/><Checkbox name="c" text="C"/></Row>
              <Row/>
              <Row><Button name="d"/></Row>
            </Form><Text name="after" x="0" y="0" width="50" text="After"/>
            """);

        const int Left = 10 + (8 * 6) + 1 + InterfaceLayout.FormGap;
        Assert.Equal(new Rect(Left, 20, 80, 27), Area(view, "a"));
        Assert.Equal(new Rect(Left, 53, 210 - Left, 18), Area(view, "b"));
        Assert.Equal(new Rect(Left, 75, 210 - Left, 18), Area(view, "c"));
        Assert.Equal(new Rect(Left, 105, 210 - Left, 27), Area(view, "d"));
        Assert.Equal(new Rect(10, 20, 200, 27 + 40 + 0 + 27 + 18), Area(view, "form"));

        var name = ((RowElement)view.Document.Find("theme")!).Label!;
        Assert.Equal(new Rect(10, 25, 49, 17), view.AreaOf(name));
        Assert.Equal(TextAlignment.Right, name.Alignment);
        Assert.Equal(53, view.AreaOf(((RowElement)view.Document.Find("menu")!).Label!).Y);
    }

    [Fact]
    public void AFormInAStackIsAsTallAsItsRows()
    {
        var view = View("""<VStack x="0" y="0" width="200" spacing="5"><Form name="a"><Row><Text text="one"/></Row></Form><Button name="b"/></VStack>""");

        Assert.Equal(new Rect(0, 0, 200, 17), Area(view, "a"));
        Assert.Equal(22, Area(view, "b").Y);
    }

    [Fact]
    public void WhatsInAFormIsHiddenWithItsPane()
    {
        var view = View("""
            <List name="pages" x="0" y="0" width="50"><Item text="1" pane="one"/><Item text="2" pane="two"/></List>
            <Pane name="one"><Form x="60" y="0" width="100"><Row name="r" text="A"><Checkbox name="a" text="A"/></Row></Form></Pane><Pane name="two"/>
            """);
        var name = ((RowElement)view.Document.Find("r")!).Label!;
        Assert.True(view.IsShown(name));
        view.SetChosen((ChoiceElement)view.Document.Find("pages")!, 1);
        Assert.False(view.IsShown(name));
        Assert.False(view.IsShown(view.Document.Find("a")!));
    }

    [Fact]
    public void AGridsLargeIconsTakeMoreRoom()
    {
        var view = View("""<Grid name="a" x="0" y="0" width="290" icons="large"><Item text="1"/><Item text="2"/><Item text="3"/></Grid>""");
        var grid = (GridElement)view.Document.Find("a")!;

        Assert.Equal(new Rect(1, 9, 144, 130), view.AreaOf(grid, 0));
        Assert.Equal(new Rect(145, 9, 144, 130), view.AreaOf(grid, 1));
        Assert.Equal(new Rect(1, 143, 144, 130), view.AreaOf(grid, 2));
    }

    [Fact]
    public void AListAtTheEndOfASidebarStaysInTheWindow()
    {
        var items = string.Concat(Enumerable.Repeat("""<Item text="A"/>""", 40));
        var view = View($"""<Sidebar width="100"><Text name="heading" text="Notes"/><List name="notes">{items}</List></Sidebar>""");
        var area = Area(view, "notes");
        Assert.InRange(area.Bottom, 1, view.Height);
        view.SetChosen((ListElement)view.Document.Find("notes")!, 39);
        Assert.InRange(view.AreaOf((ListElement)view.Document.Find("notes")!, 39).Bottom, 1, area.Bottom);

        // One that fits is only as tall as what's in it.
        view.SetItems((ListElement)view.Document.Find("notes")!, [new InterfaceItem(null, "One")]);
        Assert.InRange(Area(view, "notes").Height, 1, 30);
    }

    [Fact]
    public void APageMeasuresWhatItHoldsBesideItsBar()
    {
        var view = View("""
            <Scroll x="0" y="10" width="100" height="60" padding="5" spacing="3">
              <Text name="a" text="aaaa aaaa aaaa" overflow="wrap"/><Form><Row text="B"><Button name="b"/></Row></Form>
            </Scroll>
            """);

        // 90 across holds all of it on one line, and it still fits.
        Assert.Equal(new Rect(5, 15, 90, 17), Area(view, "a"));
        Assert.Equal(new Rect(5 + 19, 35, 71, 27), Area(view, "b"));

        // One more line doesn't, so the bar takes its 13.
        view.SetText((TextElement)view.Document.Find("a")!, "aaaa aaaa aaaa aaaa");
        Assert.Equal(77, Area(view, "a").Width);
        Assert.Equal(58, Area(view, "b").Width);
    }
}
