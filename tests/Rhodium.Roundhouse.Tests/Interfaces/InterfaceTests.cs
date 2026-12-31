using System.Xml.Linq;
using Rhodium.Desktop.Shells;
using Rhodium.Roundhouse.Interfaces;

namespace Rhodium.Tests.Interfaces;

public sealed class InterfaceTests : IDisposable
{
    private const string Small = """
        <Interface version="1">
          <Window width="200" height="120"/>
          <!-- Two of them. -->
          <Style name="big" textSize="title"/>
          <VStack x="10" y="10" width="180" spacing="8">
            <Text text="Hello" style="big"/>
            <Button name="go" text="Go"/>
          </VStack>
        </Interface>
        """;

    private readonly Folder folder = new();

    public static TheoryData<string> Interfaces { get; } = [.. FindInterfaces()];

    public void Dispose() => folder.Dispose();

    [Theory]
    [MemberData(nameof(Interfaces))]
    public void Every_interface_there_is_can_be_drawn_in_both_shells(string path)
    {
        var open = OpenInterface.Open(Path.Combine(Repository.Root, path), Repository.System);

        Assert.Null(open.Mistake);
        Assert.Empty(open.Reading!.Notes);
        foreach (var shell in Enum.GetValues<ShellKind>())
        {
            var (canvas, problem) = open.Draw(new CanvasOptions { Shell = shell, IsDark = shell == ShellKind.Taskbar });
            Assert.Null(problem);
            Assert.True(canvas!.Pixels.Distinct().Count() > 10);
            Assert.False(canvas.PlaceOf(open.Reading.KindElement).IsEmpty);
        }
    }

    [Fact]
    public void The_outline_has_every_element_inside_the_one_its_in()
    {
        var open = Repository.Open(folder, Small);

        Assert.Equal(
            [
                new OutlineRow(0, 0, "Window", ""),
                new OutlineRow(1, 0, "Style", "big"),
                new OutlineRow(2, 0, "Vertical Stack", ""),
                new OutlineRow(3, 1, "Text", "Hello"),
                new OutlineRow(4, 1, "Button", "go"),
            ],
            OutlineRow.For(open.Reading!));
        Assert.Equal(0, open.Chosen);
    }

    [Fact]
    public void An_element_is_the_same_one_in_the_text_and_on_the_canvas()
    {
        var open = Repository.Open(folder, Small);
        var canvas = open.Draw(new CanvasOptions()).Canvas!;
        open.ChooseAt(Small.IndexOf("\"go\"", StringComparison.Ordinal));

        Assert.Equal(4, open.Chosen);
        var place = canvas.PlaceOf(4);
        Assert.Equal(4, canvas.ElementAt(place.X + 5, place.Y + 5));
        Assert.Equal(canvas.PlaceOf(2), canvas.HolderOf(4));
        Assert.True(canvas.PlaceOf(1).IsEmpty);
        Assert.Null(canvas.ElementAt(0, 0));
        Assert.Equal(0, canvas.ElementAt(canvas.Area.X + 5, canvas.Area.Y + 5));
    }

    [Fact]
    public void A_mistake_keeps_the_last_reading_and_chooses_nothing_new()
    {
        var open = Repository.Open(folder, Small);
        open.Choose(4);
        var wrong = Small.Replace("<Button ", "<Buttn ", StringComparison.Ordinal);
        open.Type(wrong, 0, TimeSpan.Zero);

        Assert.Equal(7, open.Mistake!.Line);
        Assert.Equal(5, open.Reading!.Xml.Children.Count);
        open.Choose(2);
        Assert.Equal(4, open.Chosen);
        Assert.NotNull(open.Draw(new CanvasOptions()).Canvas);
        open.File.Undo();
        Assert.Null(open.Mistake);
        Assert.Equal(4, open.Chosen);
    }

    [Fact]
    public void A_file_that_starts_wrong_has_nothing_to_draw_until_its_right()
    {
        var open = Repository.Open(folder, "<Interface>");

        Assert.NotNull(open.Mistake);
        Assert.Equal((null, null), open.Draw(new CanvasOptions()));
        open.Type(Small, 0, TimeSpan.Zero);
        Assert.Null(open.Mistake);
        Assert.NotNull(open.Draw(new CanvasOptions()).Canvas);
    }

    [Fact]
    public void The_pieces_are_what_the_reader_read()
    {
        var pieces = TextPiece.In(Repository.Open(folder, Small).Reading!);
        string Words(TextPiece piece) => Small.Substring(piece.Span.Start, piece.Span.Length);

        Assert.Equal(["<!-- Two of them. -->"], pieces.Where(piece => piece.Kind == TextPieceKind.Comment).Select(Words));
        Assert.Equal(
            ["Interface", "Window", "Style", "VStack", "Text", "Button", "VStack", "Interface"],
            pieces.Where(piece => piece.Kind == TextPieceKind.Element).Select(Words));
        Assert.Contains("\"go\"", pieces.Where(piece => piece.Kind == TextPieceKind.Value).Select(Words));
        Assert.Contains("spacing", pieces.Where(piece => piece.Kind == TextPieceKind.Attribute).Select(Words));
        for (var index = 1; index < pieces.Count; index++)
            Assert.True(pieces[index - 1].Span.End <= pieces[index].Span.Start);
    }

    [Fact]
    public void Choosing_something_on_another_pane_turns_to_it()
    {
        var open = OpenInterface.Open(Path.Combine(Repository.Root, "apps/Settings.rproj/App/Resources/main.uix"), Repository.System);
        var hidden = Enumerable.Range(0, open.Reading!.Xml.Children.Count)
            .First(index => open.Reading.Xml.Children[index].Name is "Checkbox" or "Slider" && open.Draw(new CanvasOptions()).Canvas!.PlaceOf(index).IsEmpty);
        open.Choose(hidden);

        Assert.False(open.Draw(new CanvasOptions()).Canvas!.PlaceOf(hidden).IsEmpty);
    }

    [Fact]
    public void What_code_fills_is_named()
    {
        var open = Repository.Open(folder, """
            <Interface version="1"><Window width="200" height="120"/><List name="things" x="10" y="10" width="100" height="80"/></Interface>
            """);

        Assert.Equal("things", Assert.Single(open.Draw(new CanvasOptions()).Canvas!.Unfilled).Name);
    }

    [Fact]
    public void An_interface_in_a_project_has_its_words_and_hears_when_they_change()
    {
        folder.Write("Test.rproj/App/Info.xml", """<Package><Info name="My App"/></Package>""");
        folder.Write("Test.rproj/App/Resources/words.uix", Small);
        var open = OpenInterface.Open(Path.Combine(folder.Path, "Test.rproj/App/Resources/words.uix"), Repository.System);

        Assert.Equal("My App", open.Home.Owner.Name);
        Assert.False(open.Home.HasChanged());
        folder.Write("Test.rproj/App/Info.xml", """<Package><Info name="Another"/></Package>""");
        Assert.True(open.Home.HasChanged());
        Assert.False(open.Home.HasChanged());
        Assert.Equal("Another", open.Home.Owner.Name);
        folder.Write("Test.rproj/App/Resources/new.png", "");
        Assert.True(open.Home.HasChanged());
        Directory.Delete(Path.Combine(folder.Path, "Test.rproj"), recursive: true);
        Assert.True(open.Home.HasChanged());
        Assert.Equal("Test", open.Home.Owner.Name);
    }

    [Fact]
    public void The_canvas_has_the_kernels_letters()
    {
        // Both projects read fonts and pictures with Cosmos' code, and a different version could draw them differently.
        string VersionIn(string project) => (string?)XDocument.Load(Path.Combine(Repository.Root, project)).Descendants("PackageReference")
            .Single(package => (string?)package.Attribute("Include") == "Cosmos.Kernel.System").Attribute("Version") ?? "";

        var kernel = XDocument.Load(Path.Combine(Repository.Root, "src/Rhodium.Kernel/Rhodium.Kernel.csproj"));
        Assert.Contains(VersionIn("src/Rhodium.Roundhouse.Kit/Rhodium.Roundhouse.Kit.csproj"), kernel.ToString(), StringComparison.Ordinal);
    }

    private static IEnumerable<string> FindInterfaces() =>
        new[] { "apps", "samples", "rootfs/system" }
            .SelectMany(part => Directory.GetFiles(Path.Combine(Repository.Root, part), "*.uix", SearchOption.AllDirectories))
            .Where(path => !path.Split('/', '\\').Any(part => part is "bin" or "obj" || part.EndsWith(".app", StringComparison.Ordinal)))
            .Select(path => Path.GetRelativePath(Repository.Root, path)).Order(StringComparer.Ordinal);
}
