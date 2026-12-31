using Rhodium.Roundhouse.Documents;

namespace Rhodium.Tests.Documents;

public sealed class OpenCodeTests : IDisposable
{
    private readonly Folder folder = new();

    public static TheoryData<string> Scripts { get; } =
        [.. new[] { "apps", "samples", "rootfs/system" }.SelectMany(part => Directory.GetFiles(Path.Combine(Repository.Root, part), "*.lua", SearchOption.AllDirectories))
            .Select(path => Path.GetRelativePath(Repository.Root, path)).Order(StringComparer.Ordinal)];

    public void Dispose() => folder.Dispose();

    [Theory]
    [MemberData(nameof(Scripts))]
    public void Every_script_there_is_reads_with_no_mistake_and_its_pieces_in_order(string path)
    {
        var text = File.ReadAllText(Path.Combine(Repository.Root, path));
        Assert.Null(LuaCheck.WhatsWrong(text));
        var end = 0;
        foreach (var piece in CodeReading.Of(text).Pieces)
        {
            Assert.InRange(piece.Span.Start, end, text.Length);
            Assert.InRange(piece.Span.End, piece.Span.Start + 1, text.Length);
            end = piece.Span.End;
        }
    }

    [Fact]
    public void Words_are_told_apart()
    {
        const string text = """
            local a, _end = 1.5e-3 .. 2, [==[ "end" ]] ]==] -- it's "fine"
            --[[ local
            function not_one() ]] print('it\'s', 0xFF, a.b.._end)
            """;
        var pieces = CodeReading.Of(text).Pieces.Select(piece => (piece.Kind, piece.Span.Of(text)));

        Assert.Equal(
            [
                (TextPieceKind.Element, "local"), (TextPieceKind.Value, "1.5e-3"), (TextPieceKind.Value, "2"), (TextPieceKind.Value, "[==[ \"end\" ]] ]==]"),
                (TextPieceKind.Comment, "-- it's \"fine\""), (TextPieceKind.Comment, "--[[ local\nfunction not_one() ]]"), (TextPieceKind.Value, "'it\\'s'"), (TextPieceKind.Value, "0xFF"),
            ], pieces);
    }

    [Theory]
    [InlineData("")]
    [InlineData("\"")]
    [InlineData("'\\")]
    [InlineData("--[==[")]
    [InlineData("--")]
    [InlineData("[=")]
    [InlineData("1e")]
    [InlineData("function a.")]
    [InlineData("test.case(")]
    [InlineData("function é()")]
    public void Half_typed_text_is_read_to_its_end(string text) => Assert.All(CodeReading.Of(text).Pieces, piece => Assert.InRange(piece.Span.End, 1, text.Length));

    [Fact]
    public void The_outline_is_its_functions_and_its_tests()
    {
        const string text = "local function one() end\nfunction two.three:four() end\nlocal x = function() end\ntest.case(\"Five \\\"5\\\"\", function(app) end)\n-- function six() end\n";
        var open = OpenCode.Open(folder.Write("a.lua", text));

        Assert.Equal(["one", "two.three:four", "Five \"5\""], open.Outline.Select(row => row.Kind));
        open.ChooseAt(open.PlaceOf(1) + 12);
        Assert.Equal(1, open.Chosen);
        open.ChooseAt(0);
        Assert.Null(open.Chosen);
    }

    [Fact]
    public void A_mistake_is_Luas_own_and_goes_once_its_put_right()
    {
        var open = OpenCode.Open(folder.Write("a.lua", "local a = 1\nlocal function b()\n  return a\n"));
        Assert.Equal(new TextMistake("'end' expected (to close 'function' at line 2) near <eof>", 4), open.Mistake);
        Assert.Single(open.Outline);

        open.Type(open.File.Text + "end\n", 0, TimeSpan.Zero);
        Assert.Null(open.Mistake);
        open.File.Undo();
        Assert.NotNull(open.Mistake);
    }
}
