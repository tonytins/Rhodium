using Rhodium.Interface;
using Rhodium.Interface.Documents;

namespace Rhodium.Tests.Documents;

public sealed class InterfaceReaderTests
{
    private static InterfaceDocument Read(string contents) => InterfaceReader.Parse($"""
        <Interface version="1">
        <Window width="200" height="100"/>
        {contents}
        </Interface>
        """);

    [Fact]
    public void ReadsStacksInTheOrderTheyreWritten()
    {
        var document = Read("""
            <VStack name="page" x="10" y="20" width="180" spacing="6">
              <Text name="title" text="Milk &amp; eggs" style="heading"/>
              <HStack align="center"><Button name="ok" text="OK" default="true"/><Button name="no" width="40" tone="alternate"/></HStack>
            </VStack>
            """);

        Assert.Equal((200, 100), (document.Window.Width, document.Window.Height));
        var page = Assert.IsType<StackElement>(Assert.Single(document.Roots));
        Assert.Equal((10, 20, 180, 6), (page.X, page.Y, page.Width, page.Spacing));
        var row = Assert.IsType<StackElement>(page.Children[1]);
        Assert.Equal((true, RowAlignment.Center, StackElement.DefaultSpacing), (row.IsRow, row.Alignment, row.Spacing));
        Assert.Equal("Milk & eggs", Assert.IsType<TextElement>(document.Find("title")).Text);
        Assert.True(Assert.IsType<ButtonElement>(document.Find("ok")).IsDefault);
        Assert.Equal([0, 1, 2, 3, 4], document.Elements.Select(element => element.Index));
        Assert.Equal(["page", "title", null, "ok", "no"], document.Elements.Select(element => element.Name));
    }

    [Fact]
    public void ReadsTheBarsAndPanesApartFromTheContent()
    {
        var document = Read("""
            <Toolbar><HStack joined="true"><Button name="back" symbol="back"/><Button name="on" symbol="forward"/></HStack><TextField name="find"/></Toolbar>
            <Sidebar width="120"><List name="places"><Item text="Home" pane="home"/></List></Sidebar>
            <Pane name="home"><Box x="0" right="0" y="0"><Text text="Hi"/></Box></Pane>
            """);

        Assert.Equal(["home"], document.Roots.Select(root => root.Name));
        Assert.Equal((false, true), Assert.IsType<ButtonElement>(document.Find("back")).Joins);
        Assert.Same(document.Find("back"), Assert.IsType<StackElement>(document.Toolbar!.Children[0]).Children[0]);
        Assert.True(Assert.IsType<TextFieldElement>(document.Find("find")).IsInToolbar);
        Assert.Equal(120, document.Sidebar!.Width);
        Assert.True(Assert.IsType<ListElement>(document.Find("places")).IsInSidebar);
    }

    [Fact]
    public void AStyleWithAReadyMadeNameKeepsWhatItDoesntSet()
    {
        var document = Read("""
            <FormattedText name="a" x="0" y="0" width="9" style="readout"/>
            <Style name="readout" textColor="#203020" darkTextColor="#D9F4D9"/>
            """);

        var style = Assert.IsType<TextElement>(document.Find("a")).Style!;
        Assert.Equal<ColorValue?>(new Color(0x20, 0x30, 0x20), style.TextColor);
        Assert.Equal<ColorValue?>(new Color(0xD9, 0xF4, 0xD9), style.DarkTextColor);
        Assert.Equal<ColorValue?>(ColorRole.Readout, style.BackgroundColor);
        Assert.Equal<SizeValue?>(SizeRole.LargeTitle, style.FontSize);
    }

    [Fact]
    public void ReadsTheKeysThatPressAButton()
    {
        var document = Read("""<Button name="clear" x="0" y="0" width="9" keys="c Escape Delete"/>""");

        Assert.Equal(
            [new ButtonKey('C'), new ButtonKey(NamedKey.Escape), new ButtonKey(NamedKey.Delete)],
            Assert.IsType<ButtonElement>(document.Find("clear")).Keys);
    }

    [Fact]
    public void ReadsMenusInOrderWithWhatTheyHold()
    {
        var document = Read("""
            <Menu role="file"><MenuItem name="new" title="New" shortcut="Ctrl+Shift+N"/><MenuSeparator/></Menu>
            <Menu title="Shapes"><Menu name="corners" title="Corners"><MenuItem name="square" title="Square"/></Menu></Menu>
            """);

        Assert.Equal([MenuRole.File, null], document.Menus.Select(menu => menu.Role));
        var item = Assert.IsType<MenuItem>(document.FindMenuEntry("new"));
        Assert.Equal(new Shortcut('n', Control: true, Shift: true, Alt: false), item.Shortcut);
        Assert.Equal("Ctrl+Shift+N", item.Shortcut.ToString());
        Assert.Equal("Square", Assert.IsType<MenuItem>(document.FindMenuEntry("square")).Title);
        Assert.IsType<InterfaceMenu>(document.FindMenuEntry("corners"));
        Assert.Null(document.FindMenuEntry("circle"));
        Assert.Empty(document.Elements);
    }

    [Fact]
    public void WordsComeFromTheirTableAndMissingOnesShow()
    {
        var document = InterfaceReader.Parse("""
            <Interface><Window width="9" height="9"/>
            <Text name="a" x="0" y="0" width="9" string="there"/><Text name="b" x="0" y="0" width="9" string="gone"/>
            <String name="there" table="1" key="hello"/><String name="gone" table="2" key="3"/></Interface>
            """, (table, key) => (table, key) == (1, "hello") ? "Hello" : null);

        Assert.Equal("Hello", Assert.IsType<TextElement>(document.Find("a")).Text);
        Assert.Equal("2:3", Assert.IsType<TextElement>(document.Find("b")).Text);
        Assert.Equal(["2:3"], document.MissingStrings);
    }

    [Fact]
    public void AMenuCanOnlyHoldWhatFitsOnAScreen()
    {
        var most = string.Concat(Enumerable.Repeat("<MenuSeparator/>", InterfaceReader.MostMenuEntries));
        Read($"<Menu title=\"A\">{most}</Menu>");

        Assert.Throws<InterfaceException>(() => Read($"<Menu title=\"A\">{most}<MenuSeparator/></Menu>"));
        Assert.Throws<InterfaceException>(() => Read(string.Concat(
            Enumerable.Repeat("<Menu title=\"A\"><MenuSeparator/></Menu>", InterfaceReader.MostMenus + 1))));
    }

    [Fact]
    public void SkipsAnAttributeItDoesntKnowAndSaysSo()
    {
        var document = Read("""<Text name="a" x="0" y="0" width="9" text="Hello" sparkle="yes"/>""");

        Assert.Equal("Hello", Assert.IsType<TextElement>(document.Find("a")).Text);
        Assert.Equal("line 3: <Text> has no sparkle, so it was skipped.", Assert.Single(document.Skipped).ToString());
    }

    [Theory]
    [InlineData("""<Slyder name="a"/>""", "<Slyder> isn't something this can read.")]
    [InlineData("""<Button x="0" y="0" width="9"/>""", "A <Button> needs a name, which is how code hears it's pressed.")]
    [InlineData("""<Text y="0" width="9"/>""", "It needs two of x, right, and width.")]
    [InlineData("""<Text x="0" y="0" right="0" width="9"/>""", "It needs two of x, right, and width.")]
    [InlineData("""<Text x="0" width="9"/>""", "It needs a y or a bottom.")]
    [InlineData("""<Text x="0" y="0" bottom="0" width="9" height="9"/>""", "Its y and bottom give it a height, so it can't have one of its own.")]
    [InlineData("""<VStack x="0" y="0" bottom="0" width="9"/>""", "A stack is as tall as what it holds, so it can't have a y and a bottom.")]
    [InlineData("""<VStack x="0" y="0" width="9"><Text right="1"/></VStack>""", "Its stack places it, so it can't have right.")]
    [InlineData("""<Text x="0" y="0" width="9" string="a"/>""", "There's no string called \"a\".")]
    [InlineData("""<String name="a" table="1" key="b"/><Text x="0" y="0" width="9" text="b" string="a"/>""", "It can have text or string, not both.")]
    [InlineData("""<String name="a" table="1" key="b"/><String name="a" table="1" key="c"/>""", "There's more than one string called \"a\".")]
    [InlineData("""<String name="a" table="1"/>""", "<String> needs a key.")]
    [InlineData("""<Menu title="A"/>""", "A <Menu> needs something in it.")]
    [InlineData("""<Menu><MenuSeparator/></Menu>""", "A <Menu> needs a title or a role.")]
    [InlineData("""<Menu role="file" title="A"><MenuSeparator/></Menu>""", "Its role gives it a title, so it can't have one of its own.")]
    [InlineData("""<Menu role="file"><MenuSeparator/></Menu><Menu role="file"><MenuSeparator/></Menu>""", "There's already a menu with that role.")]
    [InlineData("""<Menu title="A"><Menu role="file"><MenuSeparator/></Menu></Menu>""", "Only a menu in the menu bar can have a role.")]
    [InlineData("""<Menu title="A"><Menu><MenuSeparator/></Menu></Menu>""", "A submenu needs a title.")]
    [InlineData("""<Menu title="A"><MenuItem title="B"/></Menu>""", "A <MenuItem> needs a name, which is how code hears it's chosen.")]
    [InlineData("""<Menu title="A"><MenuItem name="b"/></Menu>""", "A <MenuItem> needs a title.")]
    [InlineData("""<Menu title="A"><Button name="b"/></Menu>""", "A <Button> can't be in a menu.")]
    [InlineData("""<Menu title="A"><MenuItem name="b" title="B" shortcut="Shift+B"/></Menu>""", "shortcut=\"Shift+B\" isn't a shortcut, such as Ctrl+N or Ctrl+Shift+S.")]
    [InlineData("""<Menu title="A"><MenuItem name="b" title="B" shortcut="Ctrl+w"/></Menu>""", "Ctrl+W is the system's.")]
    [InlineData("""<Menu title="A"><MenuItem name="b" title="B" shortcut="Ctrl+B"/><MenuItem name="c" title="C" shortcut="Ctrl+b"/></Menu>""", "Ctrl+B already chooses something else.")]
    [InlineData("""<Button name="b" x="0" y="0" width="9"/><Menu title="A"><MenuItem name="b" title="B"/></Menu>""", "There's more than one thing called \"b\".")]
    [InlineData("""<Text x="a" y="0" width="9"/>""", "x=\"a\" isn't a whole number.")]
    [InlineData("""<Text x="0" y="0" width="99999"/>""", "width=\"99999\" has to be from 0 to 16384.")]
    [InlineData("""<Text x="0" y="0" width="99999999999"/>""", "width=\"99999999999\" isn't a whole number.")]
    [InlineData("""<VStack x="0" y="0" width="9"><Text x="1"/></VStack>""", "Its stack places it, so it can't have x.")]
    [InlineData("""<VStack x="0" y="0" width="9" height="9"/>""", "A stack is as tall as what it holds, so it can't have a height.")]
    [InlineData("""<VStack x="0" y="0" width="9" align="top"/>""", "Only an <HStack> can have align.")]
    [InlineData("""<VStack x="0" y="0" width="9"><Window width="1" height="1"/></VStack>""", "A <Window> can only be directly in <Interface>.")]
    [InlineData("""<Text x="0" y="0" width="9"><Text/></Text>""", "<Text> can't hold anything.")]
    [InlineData("""<Text x="0" y="0" width="9" style="loud"/>""", "There's no style called \"loud\".")]
    [InlineData("""<Text x="0" y="0" width="9" alignment="middle"/>""", "alignment=\"middle\" has to be left or center or right.")]
    [InlineData("""<Text x="0" y="0" width="9" name=" "/>""", "Its name is empty.")]
    [InlineData("""<Style name="a" textColor="reddish"/>""", "textColor=\"reddish\" isn't a colour, such as secondaryText or #203020.")]
    [InlineData("""<Style name="a" fontSize="0"/>""", "fontSize=\"0\" isn't a size, such as title or a number from 1 to 200.")]
    [InlineData("""<Style name="a"/><Style name="a"/>""", "There's more than one style called \"a\".")]
    [InlineData("""<Window width="1" height="1"/>""", "A document is for one thing, so it can't have a <Window> too.")]
    [InlineData("""<Button name="a" x="0" y="0" width="9" keys="Enter"/>""", "keys: \"Enter\" isn't a character, or Escape, Backspace, or Delete.")]
    [InlineData("""<Button name="a" x="0" y="0" width="9" keys="c C"/>""", "keys: C is there twice.")]
    [InlineData("""<Button name="a" x="0" y="0" width="9" keys="c"/><Button name="b" x="0" y="0" width="9" keys="C"/>""", "The key C already presses \"a\".")]
    [InlineData("""<Button name="a" x="0" y="0" width="9" default="true"/><Button name="b" x="0" y="0" width="9" default="true"/>""", "\"a\" is already the default button.")]
    [InlineData("""<Text name="a" x="0" y="0" width="9"/><Text name="a" x="0" y="0" width="9"/>""", "There's more than one thing called \"a\".")]
    [InlineData("""<Toolbar x="1"><Button name="a"/></Toolbar>""", "The window places it, so it can't have x.")]
    [InlineData("""<Toolbar/>""", "A <Toolbar> needs something in it.")]
    [InlineData("""<Toolbar><Button name="a"/></Toolbar><Toolbar><Button name="b"/></Toolbar>""", "There's more than one <Toolbar>.")]
    [InlineData("""<Toolbar><TextField name="a"/><TextField name="b"/></Toolbar>""", "A <Toolbar> can have one <TextField>.")]
    [InlineData("""<Toolbar><Slider name="a"/></Toolbar>""", "A <Slider> can't be in a <Toolbar>.")]
    [InlineData("""<Toolbar><HStack><Button name="a"/></HStack></Toolbar>""", "An <HStack> in a <Toolbar> has to be joined.")]
    [InlineData("""<Sidebar><Text/></Sidebar>""", "<Sidebar> needs a width.")]
    [InlineData("""<Sidebar width="99" height="9"><Text/></Sidebar>""", "The window places it, so it can't have height.")]
    [InlineData("""<HStack x="0" y="0" width="9" joined="true" spacing="1"/>""", "Joined buttons touch, so it can't have spacing.")]
    [InlineData("""<HStack x="0" y="0" width="9" joined="true"><Text/></HStack>""", "Only a <Button> can be in a joined row.")]
    [InlineData("""<Box x="0" y="0" width="9" joined="true"/>""", "Only an <HStack> can have joined.")]
    [InlineData("""<Button name="a" x="0" y="0" width="9" symbol="star"/>""", "symbol=\"star\" has to be back or forward or up or icons or list.")]
    [InlineData("""<TextField x="0" y="0" width="9"/>""", "A <TextField> needs a name, which is how code uses it.")]
    [InlineData("""<TextField name="a" x="0" y="0" width="9" text="b&#10;c"/>""", "A <TextField> has one line.")]
    [InlineData("""<TextArea name="a" x="0" y="0" width="9" maximumLength="0"/>""", "maximumLength=\"0\" has to be from 1 to 1048576.")]
    [InlineData("""<TextArea name="a" x="0" y="0" width="9" maximumLines="5"/>""", "maximumLines is for a <TextArea> with output=\"true\".")]
    [InlineData("""<Style name="a" font="serif"/>""", "font=\"serif\" has to be monospace.")]
    [InlineData("""<Style name="a" theme="light"/>""", "theme=\"light\" has to be dark.")]
    [InlineData("""<TextField name="a" x="0" y="0" width="9"/><Menu title="A"><MenuItem name="b" title="B" shortcut="Ctrl+Z"/></Menu>""", "Ctrl+Z is the Edit menu's, in a window with a text field or area.")]
    [InlineData("""<Item text="a"/>""", "An <Item> can only be in a <List>, a <Grid>, a <Popup>, or <Swatches>.")]
    [InlineData("""<List name="a" x="0" y="0" width="9"><Text/></List>""", "It holds <Item>s, not a <Text>.")]
    [InlineData("""<List name="a" x="0" y="0" width="9"><Item/></List>""", "An <Item> needs text.")]
    [InlineData("""<Popup x="0" y="0" width="9"/>""", "A <Popup> needs a name, which is how code uses it.")]
    [InlineData("""<Popup name="a" x="0" y="0" width="9"><Item text="B" pane="b"/></Popup>""", "Only an <Item> in a <List> or a <Grid> can show a pane.")]
    [InlineData("""<Swatches name="a" x="0" y="0" width="9"><Item text="Red"/></Swatches>""", "Every <Item> in <Swatches> needs a color.")]
    [InlineData("""<Checkbox name="a" x="0" y="0" width="9"/>""", "A <Checkbox> needs text, which is what it turns on.")]
    [InlineData("""<Checkbox x="0" y="0" width="9" text="A"/>""", "A <Checkbox> needs a name, which is how code uses it.")]
    [InlineData("""<Row text="A"/>""", "A <Row> can only be in a <Form>.")]
    [InlineData("""<Form x="0" y="0" width="9"><Text/></Form>""", "A <Form> holds <Row>s, not a <Text>.")]
    [InlineData("""<Form x="0" y="0" width="9" height="9"/>""", "A form is as tall as what it holds, so it can't have a height.")]
    [InlineData("""<Form x="0" y="0" bottom="0" width="9"/>""", "A form is as tall as what it holds, so it can't have a y and a bottom.")]
    [InlineData("""<Form x="0" y="0" width="9"><Row width="9"/></Form>""", "Its form places it, so it can't have width.")]
    [InlineData("""<Grid name="a" x="0" y="0" width="9" height="9" flow="up"/>""", "flow=\"up\" has to be across or down.")]
    [InlineData("""<Grid name="a" x="0" y="0" width="9" flow="down"/>""", "A <Grid> needs a height, since it fills one before it starts another column.")]
    [InlineData("""<Grid name="a" x="0" y="0" width="9" icons="huge"/>""", "icons=\"huge\" has to be small or large.")]
    [InlineData("""<Grid name="a" x="0" y="0" width="9"><Item name="b" text="B"/><Item name="b" text="C"/></Grid>""", "There's already an item called \"b\" here.")]
    [InlineData("""<List name="a" x="0" y="0" width="9"><Item text="B" pane="b"/><Item text="C"/></List>""", "Either every <Item> in it shows a pane, or none does.")]
    [InlineData("""<List name="a" x="0" y="0" width="9"><Item text="B" pane="b"/></List>""", "There's no pane called \"b\".")]
    [InlineData("""<Pane name="b"/>""", "No <Item> or <Button> shows the pane \"b\".")]
    [InlineData("""<Pane/>""", "A <Pane> needs a name, which is how an <Item> or a <Button> shows it.")]
    [InlineData("""<Pane name="b"><List name="a" x="0" y="0" width="9"><Item text="B" pane="b"/></List></Pane>""", "It's in a pane, so choosing another could hide it for good.")]
    [InlineData("""<List name="a" x="0" y="0" width="9"><Item text="B" pane="b"/></List><List name="c" x="0" y="0" width="9"><Item text="B" pane="b"/></List>""", "What's on line 3 already chooses the pane.")]
    [InlineData("""<Button name="a" x="0" y="0" width="9" pane="b"/>""", "Only a <Button> in a joined row can show a pane.")]
    [InlineData("""<HStack joined="true" x="0" y="0" width="9"><Button name="a" pane="b"/><Button name="c"/></HStack>""", "Either every <Button> in it shows a pane, or none does.")]
    [InlineData("""<HStack joined="true" x="0" y="0" width="9"><Button name="a" pane="b"/></HStack><List name="c" x="0" y="0" width="9"><Item text="B" pane="b"/></List>""", "What's on line 3 already chooses the pane.")]
    [InlineData("""<Pane name="b"><HStack joined="true" x="0" y="0" width="9"><Button name="a" pane="b"/></HStack></Pane>""", "It's in a pane, so choosing another could hide it for good.")]
    [InlineData("""<Slider name="a" x="0" y="0" width="9" min="2" max="2"/>""", "Its min has to be below its max.")]
    [InlineData("""<ProgressBar x="0" y="0" width="9" value="2"/>""", "Its value has to be from its min to its max.")]
    [InlineData("""<Slider name="a" x="0" y="0" width="9" step="2"/>""", "Its step has to be above 0, and no bigger than from its min to its max.")]
    [InlineData("""<Slider name="a" x="0" y="0" width="9" value="NaN"/>""", "value=\"NaN\" isn't a number, such as 0.5.")]
    [InlineData("""<Slider name="a" x="0" y="0" width="9" max="99999999999"/>""", "max=\"99999999999\" is too big.")]
    [InlineData("""<Region name="a" x="0" y="0" width="9"/>""", "A <Region> needs a height, since what's drawn in it doesn't give it one.")]
    [InlineData("""<Scroll x="0" y="0" width="9"><Text/></Scroll>""", "A <Scroll> needs a height, since what it holds can be longer than it is.")]
    [InlineData("""<Scroll x="0" y="0" width="9" height="9"/>""", "A <Scroll> needs something in it.")]
    [InlineData("""<Scroll x="0" y="0" width="9" height="9"><VStack><Scroll height="9"><Text/></Scroll></VStack></Scroll>""", "A <Scroll> can't be in another, since the wheel could only turn one of them.")]
    [InlineData("""<Scroll x="0" y="0" width="9" height="9"><Text y="9"/></Scroll>""", "Its stack places it, so it can't have y.")]
    [InlineData("""<Tabs name="a" x="0" y="0" width="9"><Tab text="A"/></Tabs>""", "A <Tabs> needs a height, since it stays the same size whichever tab shows.")]
    [InlineData("""<Tabs x="0" y="0" width="9" height="9"><Tab text="A"/></Tabs>""", "A <Tabs> needs a name, which is how code uses it.")]
    [InlineData("""<Tabs name="a" x="0" y="0" width="9" height="9"/>""", "A <Tabs> needs a <Tab>.")]
    [InlineData("""<Tabs name="a" x="0" y="0" width="9" height="9"><Text/></Tabs>""", "A <Tabs> holds <Tab>s, not a <Text>.")]
    [InlineData("""<Tabs name="a" x="0" y="0" width="9" height="9"><Tab/></Tabs>""", "A <Tab> needs text, which is what its button says.")]
    [InlineData("""<Tabs name="a" x="0" y="0" width="9" height="9"><Tab text="A" width="9"/></Tabs>""", "It fills its <Tabs>, so it can't have width.")]
    [InlineData("""<Tabs name="a" x="0" y="0" width="9" height="9"><Tab text="A"><Tabs name="b" x="0" y="0" width="9" height="9"><Tab text="B"/></Tabs></Tab></Tabs>""", "There can't be <Tabs> in a tab.")]
    [InlineData("""<Tabs name="a" x="0" y="0" width="9" height="9"><Tab text="A"><Pane name="b"/></Tab></Tabs>""", "A <Pane> can only be directly in <Interface>.")]
    [InlineData("""<Tabs name="a" x="0" y="0" width="9" height="9"><Tab text="A"><List name="c" x="0" y="0" width="9"><Item text="B" pane="b"/></List></Tab></Tabs>""", "It's in a tab, so it could be out of sight. A pane is chosen from outside of them.")]
    [InlineData("""<Tabs name="a" x="0" y="0" width="9" height="9"><Tab name="a" text="A"/><Tab name="a" text="B"/></Tabs>""", "There's already a tab called \"a\" here.")]
    [InlineData("""<Tab text="A"/>""", "A <Tab> can only be in <Tabs>.")]
    public void RefusesWhatItCantReadAndSaysWhere(string contents, string reason)
    {
        var exception = Assert.Throws<InterfaceException>(() => Read(contents));

        Assert.Equal(reason, exception.Reason);
        Assert.Equal(3, exception.Line);
    }

    [Fact]
    public void ReadsAPanelWithItsShelf()
    {
        var document = InterfaceReader.Parse("""<Interface><Panel/><Shelf name="apps"/></Interface>""");

        Assert.Equal(DocumentKind.Panel, document.Window.Kind);
        Assert.IsType<ShelfElement>(document.Find("apps"));
        Assert.Equal(DocumentKind.Window, Read("").Window.Kind);
    }

    [Theory]
    [InlineData("""<Panel/><Panel/><Shelf name="a"/>""", "A document is for one thing, so it can't have a <Panel> too.")]
    [InlineData("""<Panel/>""", "A <Panel> needs one <Shelf>.")]
    [InlineData("""<Panel/><Shelf name="a"/><Shelf name="b"/>""", "A <Panel> needs one <Shelf>.")]
    [InlineData("""<Panel/><Shelf/>""", "A <Shelf> needs a name, which is how code uses it.")]
    [InlineData("""<Panel width="9"/><Shelf name="a"/>""", "It's as big as its <Shelf>, so it can't have width.")]
    [InlineData("""<Panel/><Shelf name="a" x="9"/>""", "Its panel places it, so it can't have x.")]
    [InlineData("""<Panel/><Shelf name="a"><Item text="b"/></Shelf>""", "<Shelf> can't hold anything.")]
    [InlineData("""<Panel/><Shelf name="a"/><Text x="0" y="0" width="9"/>""", "A <Panel> only has a <Shelf> on it.")]
    [InlineData("""<Panel/><Shelf name="a"/><Menu title="b"><MenuItem name="c" title="C"/></Menu>""", "A <Panel> has no menus, since it's never in front.")]
    [InlineData("""<Window width="9" height="9"/><Shelf name="a"/>""", "A <Shelf> can only be on a <Panel>.")]
    [InlineData("""<Window width="9" height="9"/><VStack x="0" y="0" width="9"><Shelf name="a"/></VStack>""", "A <Shelf> can only be directly in <Interface>.")]
    public void RefusesAPanelThatIsntJustAShelf(string contents, string reason) =>
        Assert.Equal(reason, Assert.Throws<InterfaceException>(() => InterfaceReader.Parse($"<Interface>{contents}</Interface>")).Reason);

    [Theory]
    [InlineData("<UIScript/>", "The document has to start with <Interface>, not <UIScript>.")]
    [InlineData("<Interface/>", "There's no <Window>, <Panel>, <Drawer>, <Shell>, or <StatusItem>.")]
    [InlineData("<Interface><Window width=\"9\" height=\"9\" minWidth=\"10\"/></Interface>", "Its smallest size is bigger than its size.")]
    [InlineData("<Interface version=\"2\"/>", "It's version 2 of the format, and this reads up to 1.")]
    [InlineData("<Interface version=\"0\"/>", "version=\"0\" isn't a version, such as 1.")]
    [InlineData("<Interface><Window width=\"0\" height=\"9\"/></Interface>", "width=\"0\" has to be from 1 to 16384.")]
    public void RefusesADocumentItCantOpen(string document, string reason) =>
        Assert.Equal(reason, Assert.Throws<InterfaceException>(() => InterfaceReader.Parse(document)).Reason);

    [Fact]
    public void SaysWhichLineBrokenXmlIsOn()
    {
        var exception = Assert.Throws<InterfaceException>(() => InterfaceReader.Parse("<Interface>\n<Window width=\"1\"\n<Text/>\n</Interface>"));

        Assert.InRange(exception.Line, 2, 3);
    }

    [Fact]
    public void ReadsTheSpecsOwnExample()
    {
        var spec = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "interface-format.md"));
        var start = spec.IndexOf("```xml", StringComparison.Ordinal) + "```xml".Length;
        var example = spec[start..spec.IndexOf("```", start, StringComparison.Ordinal)].Trim();

        var document = InterfaceReader.Parse(example);

        Assert.NotNull(document.Find("add"));
        Assert.Empty(document.Skipped);
    }

    [Theory]
    [InlineData("#1B66CE", "#1B66CE")]
    [InlineData("#1b66ce80", "#1B66CE80")]
    [InlineData("#1B66C", null)]
    [InlineData("#1B66C ", null)]
    [InlineData("1B66CE0", null)]
    public void ReadsColours(string text, string? expected) =>
        Assert.Equal(expected, Color.TryParse(text, out var color) ? color.ToString() : null);

    [Fact]
    public void ReadsADrawer()
    {
        var left = InterfaceReader.Parse("""<Interface><Drawer width="240" height="500" edge="left"/><Text x="0" y="0" width="10"/></Interface>""").Window;
        var plain = InterfaceReader.Parse("""<Interface><Drawer width="240"/></Interface>""").Window;

        Assert.Equal((DocumentKind.Drawer, DrawerEdge.Left, 240), (left.Kind, left.Edge, left.Width));
        Assert.Equal((DocumentKind.Drawer, DrawerEdge.Right), (plain.Kind, plain.Edge));
    }

    [Theory]
    [InlineData("""<Drawer/>""", "<Drawer> needs a width.")]
    [InlineData("""<Drawer width="9" edge="top"/>""", "edge=\"top\" has to be right or left.")]
    [InlineData("""<Drawer width="9"/><Button name="a" x="0" y="0" width="9" default="true"/>""", "A button in a <Drawer> can't have default or the Escape key, since Escape closes it.")]
    [InlineData("""<Drawer width="9"/><Button name="a" x="0" y="0" width="9" keys="Escape"/>""", "A button in a <Drawer> can't have default or the Escape key, since Escape closes it.")]
    [InlineData("""<Drawer width="9"/><Menu title="a"><MenuItem name="b" title="b"/></Menu>""", "A <Drawer> has no menus. They belong to its app's windows.")]
    [InlineData("""<Drawer width="9"/><Toolbar><Button name="a" text="a"/></Toolbar>""", "A <Drawer> can't have a <Toolbar>, a <Sidebar>, or a <Pane>.")]
    [InlineData("""<Drawer width="9"/><Shelf name="a"/>""", "A <Shelf> can only be on a <Panel>.")]
    [InlineData("""<StatusItem name="a"/>""", "A <StatusItem> needs a title or an image, or there'd be nothing to click.")]
    [InlineData("""<StatusItem title="a"/>""", "A <StatusItem> that opens nothing needs a name, which is how code hears it's clicked.")]
    [InlineData("""<StatusItem name="a" title="a" width="9" height="9"/>""", "A <StatusItem> only has a size when it opens controls.")]
    [InlineData("""<StatusItem title="a"/><Text x="0" y="0" width="9"/>""", "A <StatusItem> that opens controls needs a width and a height.")]
    [InlineData("""<StatusItem title="a" width="9" height="9"/><Text x="0" y="0" width="9"/><Menu title="a"><MenuItem name="b" title="b"/></Menu>""", "A <StatusItem> can open menus or controls, not both.")]
    [InlineData("""<StatusItem title="a"/><Menu role="file"><MenuItem name="b" title="b"/></Menu>""", "A <StatusItem>'s menus can't have a role.")]
    [InlineData("""<StatusItem title="a"/><Menu title="a"><MenuItem name="b" title="b" shortcut="Ctrl+B"/></Menu>""", "A <StatusItem>'s menu items can't have a shortcut, since only the window in front has those.")]
    [InlineData("""<StatusItem name="a" title="a"/><Menu title="a"><MenuItem name="a" title="b"/></Menu>""", "There's more than one thing called \"a\".")]
    public void RefusesADrawerOrAStatusItemThatWouldntWork(string contents, string reason) =>
        Assert.Equal(reason, Assert.Throws<InterfaceException>(() => InterfaceReader.Parse($"<Interface>{contents}</Interface>")).Reason);
}
