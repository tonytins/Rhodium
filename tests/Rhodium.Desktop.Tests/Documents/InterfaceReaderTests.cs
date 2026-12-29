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
    [InlineData("""<Slider name="a"/>""", "<Slider> isn't something this can read.")]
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
    [InlineData("""<VStack x="0" y="0" width="9"><Window width="1" height="1"/></VStack>""", "A <Window> can't be in a stack.")]
    [InlineData("""<Text x="0" y="0" width="9"><Text/></Text>""", "<Text> can't hold anything.")]
    [InlineData("""<Text x="0" y="0" width="9" style="loud"/>""", "There's no style called \"loud\".")]
    [InlineData("""<Text x="0" y="0" width="9" alignment="middle"/>""", "alignment=\"middle\" has to be left or center or right.")]
    [InlineData("""<Text x="0" y="0" width="9" name=" "/>""", "Its name is empty.")]
    [InlineData("""<Style name="a" textColor="reddish"/>""", "textColor=\"reddish\" isn't a colour, such as secondaryText or #203020.")]
    [InlineData("""<Style name="a" fontSize="0"/>""", "fontSize=\"0\" isn't a size, such as title or a number from 1 to 200.")]
    [InlineData("""<Style name="a"/><Style name="a"/>""", "There's more than one style called \"a\".")]
    [InlineData("""<Window width="1" height="1"/>""", "There's more than one <Window>.")]
    [InlineData("""<Button name="a" x="0" y="0" width="9" keys="Enter"/>""", "keys: \"Enter\" isn't a character, or Escape, Backspace, or Delete.")]
    [InlineData("""<Button name="a" x="0" y="0" width="9" keys="c C"/>""", "keys: C is there twice.")]
    [InlineData("""<Button name="a" x="0" y="0" width="9" keys="c"/><Button name="b" x="0" y="0" width="9" keys="C"/>""", "The key C already presses \"a\".")]
    [InlineData("""<Button name="a" x="0" y="0" width="9" default="true"/><Button name="b" x="0" y="0" width="9" default="true"/>""", "\"a\" is already the default button.")]
    [InlineData("""<Text name="a" x="0" y="0" width="9"/><Text name="a" x="0" y="0" width="9"/>""", "There's more than one thing called \"a\".")]
    public void RefusesWhatItCantReadAndSaysWhere(string contents, string reason)
    {
        var exception = Assert.Throws<InterfaceException>(() => Read(contents));

        Assert.Equal(reason, exception.Reason);
        Assert.Equal(3, exception.Line);
    }

    [Theory]
    [InlineData("<UIScript/>", "The document has to start with <Interface>, not <UIScript>.")]
    [InlineData("<Interface/>", "There's no <Window>.")]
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
}
