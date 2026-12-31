using Rhodium.Interface.Xml;
using Rhodium.Roundhouse.Xml;

namespace Rhodium.Tests.Xml;

/// <summary>Editing a document in place, which leaves the rest of it as it was written.</summary>
public sealed class FlatXmlEditorTests
{
    private const string Text = """
        <Interface>
          <Window width="1" height="1"/>
          <Menu name="file">
            <MenuItem name="open"/>
            <!-- Recent files. -->
            <Menu name="recent">
              <MenuItem name="one"/>
            </Menu>
            <MenuSeparator/>
          </Menu>
          <Button name="ok"/>
        </Interface>
        """;

    private static FlatXmlDocument Read(string text) => FlatXml.Parse(text, allowNesting: true);

    private static readonly FlatXmlDocument Document = Read(Text);

    [Fact]
    public void Attributes_of_a_nested_element_change_in_place()
    {
        var edited = FlatXmlEditor.SetAttribute(Text, Document, 4, "name", "two");

        Assert.Equal(Text.Replace("\"one\"", "\"two\"", StringComparison.Ordinal), edited);
    }

    [Fact]
    public void An_element_added_at_the_end_of_a_parent_follows_its_last_child_indented_as_it_is()
    {
        var edited = FlatXmlEditor.InsertElement(Text, Document, Document.End(1), "<MenuItem name=\"quit\"/>", parent: 1);

        Assert.Equal(Text.Replace("""
                <MenuSeparator/>
            """, """
                <MenuSeparator/>
                <MenuItem name="quit"/>
            """, StringComparison.Ordinal), edited);
        Assert.Equal(1, Read(edited).Children[6].Parent);
    }

    [Fact]
    public void An_element_added_before_a_sibling_goes_before_its_comment()
    {
        var edited = FlatXmlEditor.InsertElement(Text, Document, 3, "<MenuItem name=\"save\"/>", parent: 1);

        Assert.Equal(Text.Replace("""
                <MenuItem name="open"/>
            """, """
                <MenuItem name="open"/>
                <MenuItem name="save"/>
            """, StringComparison.Ordinal), edited);
    }

    [Fact]
    public void An_element_written_empty_is_opened_up_to_hold_one()
    {
        const string text = "<Interface>\n  <Menu name=\"m\" />\n</Interface>";

        var edited = FlatXmlEditor.InsertElement(text, Read(text), 1, "<MenuItem name=\"a\"/>", parent: 0);

        Assert.Equal("<Interface>\n  <Menu name=\"m\">\n    <MenuItem name=\"a\"/>\n  </Menu>\n</Interface>", edited);
    }

    [Theory]
    [InlineData("<Interface>\n  <Menu name=\"m\"></Menu>\n</Interface>")]
    [InlineData("<Interface>\n  <Menu name=\"m\">\n  </Menu>\n</Interface>")]
    public void An_empty_parent_gets_its_child_on_a_line_of_its_own(string text)
    {
        var edited = FlatXmlEditor.InsertElement(text, Read(text), 1, "<MenuItem name=\"a\"/>", parent: 0);

        Assert.Equal("<Interface>\n  <Menu name=\"m\">\n    <MenuItem name=\"a\"/>\n  </Menu>\n</Interface>", edited);
    }

    [Fact]
    public void An_element_added_to_the_root_still_goes_after_nested_ones()
    {
        var edited = FlatXmlEditor.InsertElement(Text, Document, 6, "<Text name=\"t\"/>");

        Assert.Equal(Text.Replace("""
              </Menu>
              <Button
            """, """
              </Menu>
              <Text name="t"/>
              <Button
            """, StringComparison.Ordinal), edited);
    }

    [Theory]
    [InlineData(4, 1)] // Inside the submenu, not the menu.
    [InlineData(2, -1)] // Inside the menu, not the root.
    [InlineData(8, -1)] // Past the end.
    public void A_place_that_isnt_inside_the_parent_is_refused(int index, int parent) =>
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            FlatXmlEditor.InsertElement(Text, Document, index, "<MenuItem/>", parent));

    [Fact]
    public void Removing_an_element_takes_everything_inside_it_and_its_comment()
    {
        var edited = FlatXmlEditor.RemoveElement(Text, Document, 3);

        Assert.Equal("""
            <Interface>
              <Window width="1" height="1"/>
              <Menu name="file">
                <MenuItem name="open"/>
                <MenuSeparator/>
              </Menu>
              <Button name="ok"/>
            </Interface>
            """, edited);
    }

    [Fact]
    public void Removing_the_only_child_leaves_the_parent_open()
    {
        var edited = FlatXmlEditor.RemoveElement(Text, Document, 4);

        Assert.Contains("""
                <Menu name="recent">
                </Menu>
            """, edited, StringComparison.Ordinal);
    }

    [Fact]
    public void Moving_an_element_carries_everything_inside_it_among_its_siblings()
    {
        var back = FlatXmlEditor.MoveElement(Text, Document, 3, 2);

        Assert.Equal("""
            <Interface>
              <Window width="1" height="1"/>
              <Menu name="file">
                <!-- Recent files. -->
                <Menu name="recent">
                  <MenuItem name="one"/>
                </Menu>
                <MenuItem name="open"/>
                <MenuSeparator/>
              </Menu>
              <Button name="ok"/>
            </Interface>
            """, back);

        // And forward again, past its old place, puts it after the separator.
        var moved = Read(back);
        var forward = FlatXmlEditor.MoveElement(back, moved, 2, moved.ChildrenOf(1)[^1]);
        Assert.Equal(["MenuItem", "MenuSeparator", "Menu"], Read(forward).ChildrenOf(1).Select(index => Read(forward).Children[index].Name));
    }

    [Fact]
    public void A_menu_moved_among_the_roots_elements_keeps_its_inside()
    {
        var edited = FlatXmlEditor.MoveElement(Text, Document, 1, 6);
        var moved = Read(edited);

        Assert.Equal(["Window", "Button", "Menu"], moved.ChildrenOf(FlatXmlDocument.RootIndex).Select(index => moved.Children[index].Name));
        Assert.Equal(7, moved.Children.Count);
        Assert.Contains("<!-- Recent files. -->", edited, StringComparison.Ordinal);
    }

    [Fact]
    public void Elements_in_different_parents_cant_swap_places() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => FlatXmlEditor.MoveElement(Text, Document, 4, 2));

    [Fact]
    public void Every_element_added_anywhere_and_removed_leaves_the_text_as_it_was()
    {
        for (var parent = -1; parent < Document.Children.Count; parent++)
        {
            foreach (var index in (int[])[.. Document.ChildrenOf(parent), Document.End(parent)])
            {
                var added = FlatXmlEditor.InsertElement(Text, Document, index, "<Probe/>", parent);
                var read = Read(added);
                Assert.Equal("Probe", read.Children[index].Name);
                Assert.Equal(parent, read.Children[index].Parent);

                // Opening up an empty element can't be undone by removing, so only the others must round-trip.
                if (parent < 0 || Document.Children[parent].Source!.CloseStart is not null)
                    Assert.Equal(Text, FlatXmlEditor.RemoveElement(added, read, index));
            }
        }
    }

    [Fact]
    public void What_an_added_element_holds_is_indented_with_it()
    {
        var text = Text.Replace("\n", "\r\n", StringComparison.Ordinal);
        var edited = FlatXmlEditor.InsertElement(text, Read(text), 2, "<Menu name=\"m\">\n  <MenuItem name=\"a\"/>\n</Menu>", parent: 1);

        Assert.Contains("\r\n    <Menu name=\"m\">\r\n      <MenuItem name=\"a\"/>\r\n    </Menu>\r\n    <MenuItem name=\"open\"/>", edited, StringComparison.Ordinal);
    }

    [Fact]
    public void An_attribute_goes_where_the_others_are()
    {
        const string text = "<Interface>\n  <Button name='ok'\n          text='A &amp; B'/>\n</Interface>";
        var added = FlatXmlEditor.SetAttribute(text, Read(text), 0, "keys", "'");

        Assert.Equal(text.Replace("B'/>", "B'\n          keys='&apos;'/>", StringComparison.Ordinal), added);
        Assert.Equal(text, FlatXmlEditor.RemoveAttribute(added, Read(added), 0, "keys"));
        Assert.Same(text, FlatXmlEditor.SetAttribute(text, Read(text), 0, "text", "A & B"));
        Assert.Same(text, FlatXmlEditor.RemoveAttribute(text, Read(text), 0, "style"));
    }
}
