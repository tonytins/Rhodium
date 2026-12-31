using Rhodium.Desktop;
using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Previews;
using Rhodium.Desktop.Shells;
using Rhodium.Interface;
using Rhodium.Interface.Documents;

namespace Rhodium.Tests.Previews;

public class InterfacePreviewTests
{
    private const string Buttons = """<VStack x="10" y="10" width="100"><Button name="one" text="One"/><Button name="two" text="Two"/></VStack>""";

    [Fact]
    public void A_window_is_by_itself_with_room_for_its_shadow()
    {
        var preview = Preview($"""<Interface><Window width="200" height="100"/>{Buttons}</Interface>""");

        Assert.False(preview.IsOnScreen);
        Assert.Equal((200, 100), (preview.Content.Width, preview.Content.Height));
        Assert.Equal((preview.Area.Width + 64, preview.Area.Height + 64), preview.Size);
        var two = preview.Document.Find("two")!;
        var place = preview.PlaceOf(two);
        Assert.True(place.Y > preview.PlaceOf(preview.Document.Find("one")!).Y);
        Assert.Same(two, preview.At(place.X + 1, place.Y + 1));
        Assert.Null(preview.At(1, 1));
    }

    [Theory]
    [InlineData(ShellKind.Dock)]
    [InlineData(ShellKind.Taskbar)]
    public void A_status_items_panel_is_open_at_the_bar(ShellKind shell)
    {
        var preview = Preview("""<Interface><StatusItem name="lamp" title="Lamp" width="200" height="80"/><Button name="one" text="One" x="10" y="10" width="80"/></Interface>""", shell);

        Assert.True(preview.IsOnScreen);
        Assert.False(preview.StatusPlace.IsEmpty);
        Assert.False(preview.Area.IsEmpty);
        Assert.Equal(shell == ShellKind.Dock, preview.Area.Y >= preview.StatusPlace.Bottom);
        Assert.False(preview.PlaceOf(preview.Document.Find("one")!).IsEmpty);
    }

    [Theory]
    [InlineData("left")]
    [InlineData("right")]
    public void A_drawer_is_all_the_way_out(string edge)
    {
        var preview = Preview($"""<Interface><Drawer width="260" height="400" edge="{edge}"/></Interface>""");

        Assert.Equal(edge == "left" ? 0 : 1024 - 260, preview.Area.X);
    }

    [Fact]
    public void A_panel_has_blank_items_where_code_would_put_some()
    {
        var preview = Preview("""<Interface><Panel/><Shelf name="shelf"/></Interface>""");

        Assert.Equal(5, preview.ShelfPlaces.Count);
        Assert.All(preview.ShelfPlaces, place => Assert.False(place.IsEmpty));
    }

    [Fact]
    public void Only_code_can_fill_a_list_with_nothing_in_it()
    {
        var preview = Preview("""
            <Interface><Window width="200" height="100"/>
            <List name="empty" x="0" y="0" width="90" height="90"/>
            <List name="full" x="100" y="0" width="90" height="90"><Item text="One"/></List></Interface>
            """);

        Assert.Equal("empty", Assert.Single(preview.Unfilled).Element.Name);
    }

    [Fact]
    public void Whats_on_another_tab_can_be_turned_to()
    {
        var preview = Preview("""
            <Interface><Window width="300" height="200"/><Tabs name="tabs" x="10" y="10" width="280" height="180">
            <Tab name="first" text="One"><Button name="one" text="One" x="10" y="10" width="80"/></Tab><Tab name="second" text="Two"><Button name="two" text="Two" x="10" y="10" width="80"/></Tab></Tabs></Interface>
            """);
        var two = preview.Document.Find("two")!;

        Assert.True(preview.PlaceOf(two).IsEmpty);
        preview.Reveal(two);
        Assert.False(preview.PlaceOf(two).IsEmpty);
        Assert.True(preview.PlaceOf(preview.Document.Find("one")!).IsEmpty);
    }

    [Fact]
    public void Two_previews_dont_share_anything()
    {
        const string Text = """
            <Interface><Window width="300" height="200"/><Tabs name="tabs" x="10" y="10" width="280" height="180">
            <Tab name="first" text="One"><Button name="one" text="One" x="10" y="10" width="80"/></Tab><Tab name="second" text="Two"><Button name="two" text="Two" x="10" y="10" width="80"/></Tab></Tabs></Interface>
            """;
        var (first, second) = (Preview(Text), Preview(Text, ShellKind.Taskbar));
        first.Reveal(first.Document.Find("two")!);

        Assert.True(second.PlaceOf(second.Document.Find("two")!).IsEmpty);
    }

    [Fact]
    public void An_element_knows_where_its_written()
    {
        var document = InterfaceReader.Parse($"""<Interface><Window width="200" height="100"/><Style name="big" textSize="title"/>{Buttons}</Interface>""");

        // The window, the style, the stack, and then the buttons in it.
        Assert.Equal(3, document.SourceOf(document.Find("one")!));
        Assert.Equal(4, document.SourceOf(document.Find("two")!));
    }

    private static InterfacePreview Preview(string text, ShellKind shell = ShellKind.Dock)
    {
        PreviewStage stage = new(1024, 768, shell, new Appearance());
        InterfacePreview preview = new(InterfaceReader.Parse(text), new PreviewOwner("Test"), stage, new FakeTypeface(), TestDialogs.Text());
        RecordingPainter painter = new();
        preview.Draw(painter, new Color(1, 2, 3));
        Assert.NotEmpty(painter.Fills);
        return preview;
    }
}
