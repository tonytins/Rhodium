using Rhodium.Interface.Xml;

namespace Rhodium.Roundhouse.Designing;

/// <summary>Something the palette adds.</summary>
/// <param name="Element">The element, such as <c>Button</c>.</param>
/// <param name="Written">
/// How it's written, with enough in it for Rhodium to read. <c>{name}</c> is a name nothing else has, and <c>{place}</c> is where it goes, or nothing in a stack.
/// </param>
public sealed record PaletteItem(string Element, string Written)
{
    /// <summary>Where something with a place of its own starts, to be placed from there.</summary>
    private const int Corner = 16;

    // How far one is set off from another that's already there.
    private const int Step = 8;

    public static IReadOnlyList<PaletteItem> Controls { get; } =
    [
        new("Text", """<Text{place} text="{text}"/>"""),
        new("FormattedText", """<FormattedText name="{name}"{place} text="{text}"/>"""),
        new("Button", """<Button name="{name}"{place} text="{text}"/>"""),
        new("Checkbox", """<Checkbox name="{name}"{place} text="{text}"/>"""),
        new("TextField", """<TextField name="{name}"{place}/>"""),
        new("TextArea", """<TextArea name="{name}"{place}/>"""),
        new("Popup", """
            <Popup name="{name}"{place}>
              <Item name="one" text="{one}"/>
              <Item name="two" text="{two}"/>
            </Popup>
            """),
        new("Swatches", """
            <Swatches name="{name}"{place}>
              <Item name="blue" text="{blue}" color="#1D63D1"/>
              <Item name="green" text="{green}" color="good"/>
            </Swatches>
            """),
        new("List", """
            <List name="{name}"{place}>
              <Item name="one" text="{one}"/>
              <Item name="two" text="{two}"/>
            </List>
            """),
        new("Grid", """
            <Grid name="{name}"{place}>
              <Item name="one" text="{one}"/>
              <Item name="two" text="{two}"/>
            </Grid>
            """),
        new("Slider", """<Slider name="{name}"{place}/>"""),
        new("ProgressBar", """<ProgressBar name="{name}"{place} value="0.5"/>"""),
        new("Region", """<Region name="{name}"{place} height="60"/>"""),
    ];

    public static IReadOnlyList<PaletteItem> Layout { get; } =
    [
        new("HStack", "<HStack{place}/>"),
        new("VStack", "<VStack{place}/>"),
        new("Box", "<Box{place}/>"),
        new("Form", """
            <Form{place}>
              <Row text="{row}">
                <TextField name="{name}"/>
              </Row>
            </Form>
            """),
        new("Scroll", """
            <Scroll{place} height="80">
              <Text text="{one}"/>
            </Scroll>
            """),
        new("Tabs", """
            <Tabs name="{name}"{place} height="90">
              <Tab name="one" text="{one}"/>
              <Tab name="two" text="{two}"/>
            </Tabs>
            """),
    ];

    /// <summary>It as it would be written in a document.</summary>
    /// <param name="beside">What it goes beside, when it has a place of its own, and <see langword="null"/> when a stack places it.</param>
    internal string For(FlatXmlDocument xml, IReadOnlyList<FlatXmlElement>? beside)
    {
        // A form's name is for the field in it.
        var named = Element == "Form" ? "TextField" : Element;
        return Written.ReplaceLineEndings("\n")
            .Replace("{name}", FreeName(xml, char.ToLowerInvariant(named[0]) + named[1..]), StringComparison.Ordinal)
            .Replace("{place}", beside is null ? "" : FreePlace(beside), StringComparison.Ordinal)
            .Replace("{text}", Word(Words.ForElement(Element)), StringComparison.Ordinal)
            .Replace("{row}", Word(Words.Of("newRow")), StringComparison.Ordinal)
            .Replace("{one}", Word(Words.Of("newOne")), StringComparison.Ordinal)
            .Replace("{two}", Word(Words.Of("newTwo")), StringComparison.Ordinal)
            .Replace("{blue}", Word(Words.Of("newBlue")), StringComparison.Ordinal)
            .Replace("{green}", Word(Words.Of("newGreen")), StringComparison.Ordinal);
    }

    private static string Word(string words) => FlatXml.EncodeValue(words, '"');

    private static string FreeName(FlatXmlDocument xml, string name)
    {
        var taken = xml.Children.Select(child => child["name"]).ToHashSet(StringComparer.Ordinal);
        if (!taken.Contains(name))
            return name;
        var number = 2;
        while (taken.Contains($"{name}{number}"))
            number++;
        return $"{name}{number}";
    }

    private static string FreePlace(IReadOnlyList<FlatXmlElement> beside)
    {
        var at = Corner;
        while (beside.Any(other => other["x"] == $"{at}" && other["y"] == $"{at}"))
            at += Step;
        return $""" x="{at}" y="{at}" width="160" """.TrimEnd();
    }
}
