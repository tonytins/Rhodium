using Rhodium.Interface.Documents;
using Rhodium.Roundhouse.Designing;
using Rhodium.Roundhouse.Interfaces;

namespace Rhodium.Tests.Designing;

public sealed class InterfaceEditTests : IDisposable
{
    private const string Small = """
        <Interface version="1">
          <Window width="300" height="200"/>
          <Style name="big" fontSize="title"/>
          <!-- Two of them. -->
          <VStack x="10" y="10" width="180">
            <Text text="Hello" style="big"/>
            <Button name="go" text="Go"/>
          </VStack>
          <Slider name="level" x="20" right="30" y="150"/>
        </Interface>
        """;

    private static readonly IReadOnlyList<PaletteItem> Palette = [.. PaletteItem.Controls, .. PaletteItem.Layout];

    private readonly Folder folder = new();

    public static TheoryData<string> Interfaces { get; } = [.. Repository.FindInterfaces()];

    public void Dispose() => folder.Dispose();

    [Theory]
    [InlineData("""<Window width="300" height="200"/>""")]
    [InlineData("<Shell/>")]
    [InlineData("""<Drawer width="260"/>""")]
    [InlineData("""<StatusItem name="lamp" title="Lamp"/>""")]
    public void The_whole_palette_can_go_on_every_kind_that_holds_controls(string kind)
    {
        var text = $"<Interface version=\"1\">\n  {kind}\n</Interface>\n";
        var open = Repository.Open(folder, text);
        foreach (var item in Palette)
            Assert.True(open.Make(InterfaceEdit.Add(open.Reading!, open.Reading!.KindElement, item)), item.Element);

        Assert.Null(open.Mistake);
        Assert.Empty(open.Reading!.Notes);
        Assert.NotNull(open.Draw(new CanvasOptions()).Canvas);
        foreach (var _ in Palette)
            open.File.Undo();
        Assert.Equal(text, open.File.Text);
    }

    [Theory]
    [MemberData(nameof(Interfaces))]
    public void Moving_there_and_back_changes_nothing(string path)
    {
        var open = Repository.OpenBuiltIn(path);
        var count = open.Reading!.Xml.Children.Count;
        for (var element = 0; element < count; element++)
        {
            var before = open.Reading.Xml.Children[element];
            if (InterfaceEdit.Move(open.Reading, element, 1) is not { Refusal: null } later)
                continue;
            open.Make(later);
            var moved = open.Reading.Xml.Children[open.Chosen!.Value];
            Assert.Equal((before.Name, before["name"], before["text"]), (moved.Name, moved["name"], moved["text"]));
            Assert.Equal(element, InterfaceEdit.Move(open.Reading, open.Chosen.Value, -1)!.Chosen);
            open.File.Undo();
        }
    }

    [Fact]
    public void Something_goes_into_a_stack_or_after_whats_in_one_or_near_the_corner()
    {
        var open = Repository.Open(folder, Small);
        var button = Palette.Single(item => item.Element == "Button");

        Assert.Contains("""
                <Text text="Hello" style="big"/>
                <Button name="button" text="Button"/>
                <Button name="go" text="Go"/>
            """, InterfaceEdit.Add(open.Reading!, 3, button).Text, StringComparison.Ordinal);
        Assert.Contains("""
                <Button name="go" text="Go"/>
                <Button name="button" text="Button"/>
              </VStack>
            """, InterfaceEdit.Add(open.Reading!, 2, button).Text, StringComparison.Ordinal);

        open.Make(InterfaceEdit.Add(open.Reading!, 5, button));
        Assert.Contains("""  <Button name="button" x="16" y="16" width="160" text="Button"/>""", open.File.Text, StringComparison.Ordinal);
        open.Make(InterfaceEdit.Add(open.Reading!, open.Chosen!.Value, button));
        Assert.Contains("""  <Button name="button2" x="24" y="24" width="160" text="Button"/>""", open.File.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Removing_chooses_what_it_was_in()
    {
        var open = Repository.Open(folder, Small);
        open.Make(InterfaceEdit.Remove(open.Reading!, 4));
        Assert.Equal(2, open.Chosen);
        open.Make(InterfaceEdit.Remove(open.Reading!, 2));
        Assert.Equal(open.Reading!.KindElement, open.Chosen);
        Assert.DoesNotContain("Two of them", open.File.Text, StringComparison.Ordinal);

        // Nothing would say what it is without this one.
        var edit = InterfaceEdit.Remove(open.Reading, open.Reading.KindElement);
        Assert.NotNull(edit.Refusal);
        Assert.False(open.Make(edit));
    }

    [Fact]
    public void A_status_item_has_a_size_while_it_opens_controls()
    {
        const string text = """<Interface><Style name="a"/><StatusItem name="lamp" title="Lamp"/></Interface>""";
        var open = Repository.Open(folder, text);
        Assert.True(open.Make(InterfaceEdit.Add(open.Reading!, 0, PaletteItem.Controls[0])));
        Assert.Equal((260, 120), (open.Reading!.Document.Window.Width, open.Reading.Document.Window.Height));
        Assert.Equal("Text", open.Reading.Xml.Children[open.Chosen!.Value].Name);

        Assert.True(open.Make(InterfaceEdit.Remove(open.Reading, open.Chosen.Value)));
        Assert.Equal("StatusItem", open.Reading.Xml.Children[open.Chosen!.Value].Name);
        Assert.Equal(0, open.Reading.Document.Window.Width);
    }

    [Fact]
    public void What_goes_by_a_name_follows_it_to_a_new_one()
    {
        var open = Repository.Open(folder, Small);
        Assert.NotNull(InterfaceEdit.Set(open.Reading!, 1, "name", null).Refusal);
        Assert.True(open.Make(InterfaceEdit.Set(open.Reading!, 1, "name", "huge")));
        Assert.Contains("style=\"huge\"", open.File.Text, StringComparison.Ordinal);
        open.File.Undo();
        Assert.Equal(Small, open.File.Text);
    }

    [Fact]
    public void Words_are_written_or_from_a_table_and_never_both()
    {
        var open = Repository.Open(folder, """
            <Interface>
              <Window width="300" height="200"/>
              <String name="save" table="100" key="save"/>
              <Button name="go" text="Go" x="0" y="0" width="80"/>
            </Interface>
            """);
        Assert.True(open.Make(InterfaceEdit.Set(open.Reading!, 2, "string", "save")));
        Assert.Null(open.Reading!.Xml.Children[2]["text"]);
        Assert.Equal("Save", ElementFields.For(open.Reading, 2).Single(field => field.Attribute == "text").Otherwise);

        Assert.True(open.Make(InterfaceEdit.Set(open.Reading, 2, "text", "Keep")));
        Assert.Null(open.Reading.Xml.Children[2]["string"]);
    }

    [Fact]
    public void An_edit_Rhodium_wouldnt_read_isnt_made()
    {
        var open = Repository.Open(folder, Small);
        var edit = InterfaceEdit.Set(open.Reading!, 0, "width", "wide");

        Assert.Equal("width=\"wide\" isn't a whole number.", edit.Refusal);
        Assert.False(open.Make(edit));
        Assert.Equal(Small, open.File.Text);
        Assert.False(open.File.CanUndo);
    }

    [Theory]
    [MemberData(nameof(Interfaces))]
    public void Every_attribute_anything_has_is_in_the_inspector(string path)
    {
        var reading = Repository.OpenBuiltIn(path).Reading!;
        for (var element = 0; element < reading.Xml.Children.Count; element++)
        {
            var fields = ElementFields.For(reading, element).Select(field => field.Attribute);
            string[] edges = reading.HasPlace(element) ? ["x", "y", "right", "bottom", "width", "height"] : [];
            Assert.Subset(fields.Concat(edges).ToHashSet(), reading.Xml.Children[element].Attributes.Select(attribute => attribute.Key).ToHashSet());
        }
    }

    [Fact]
    public void Every_field_is_one_Rhodium_reads()
    {
        // The one that holds everything, and what isn't in it.
        const string more = """
            <Interface><StatusItem title="Lamp"/><Menu title="Shapes"><MenuItem name="square" title="Square"/><MenuSeparator/></Menu></Interface>
            """;
        string[] texts =
        [
            File.ReadAllText(Path.Combine(Repository.Root, "samples/Sampler.rproj/App/Resources/main.uix")), more,
            """<Interface><Panel/><Shelf name="shelf"/></Interface>""", """<Interface><Drawer width="100"/><Swatches name="ink" x="0" y="0" width="90"/><Grid name="icons" x="0" y="0" width="90"/><Box x="0" y="0" width="90"/></Interface>""", "<Interface><Shell/></Interface>",
            File.ReadAllText(Path.Combine(Repository.Root, "samples/Sampler.rproj/App/Resources/shapes.uix")),
        ];
        HashSet<string> seen = [];
        foreach (var text in texts)
        {
            var reading = Repository.Open(folder, text).Reading!;
            for (var element = 0; element < reading.Xml.Children.Count; element++)
            {
                var name = reading.Xml.Children[element].Name;
                if (!seen.Add(name))
                    continue;

                // One it doesn't know is skipped, whatever it says. One it does is read, or refused by its name.
                foreach (var field in ElementFields.For(reading, element))
                {
                    var edit = InterfaceEdit.Set(reading, element, field.Attribute, field.Value ?? "?");
                    if (edit.Refusal is null)
                        Assert.DoesNotContain(InterfaceReader.Parse(edit.Text).Skipped, skipped => skipped.Attribute == field.Attribute);
                }
            }
        }

        Assert.Equal(ElementFields.Elements.Order(), seen.Order());
    }
}
