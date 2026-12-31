using Rhodium.Interface.Xml;

namespace Rhodium.Roundhouse.Documents;

/// <summary>
/// A Lua file's words: which have a colour of their own, and the functions and tests they name. It only tells one word from another. Whether
/// they make sense is Lua's to say, in <see cref="LuaCheck"/>.
/// </summary>
internal sealed class CodeReading
{
    private static readonly HashSet<string> Keywords = new(StringComparer.Ordinal)
    {
        "and", "break", "do", "else", "elseif", "end", "false", "for", "function", "goto", "if", "in",
        "local", "nil", "not", "or", "repeat", "return", "then", "true", "until", "while",
    };

    private readonly string text;
    private readonly List<Word> words = [];
    private readonly List<TextPiece> pieces = [];
    private readonly List<OutlineRow> outline = [];
    private readonly List<int> places = [];

    private CodeReading(string text)
    {
        this.text = text;
        for (var at = 0; at < text.Length;)
            at = ReadWord(at);
        for (var index = 0; index < words.Count; index++)
            ReadPart(index);
    }

    private enum WordKind
    {
        Name,
        Keyword,
        Text,
        Number,
        Mark,
    }

    public IReadOnlyList<TextPiece> Pieces => pieces;

    public IReadOnlyList<OutlineRow> Outline => outline;

    /// <summary>Where each row of the outline is written.</summary>
    public IReadOnlyList<int> Places => places;

    public static CodeReading Of(string text) => new(text);

    /// <returns>Where the next one starts.</returns>
    private int ReadWord(int start)
    {
        var first = text[start];
        if (char.IsWhiteSpace(first))
            return start + 1;

        if (IsAt(start, "--"))
        {
            var end = LongEnd(start + 2) ?? LineEnd(start);
            pieces.Add(new TextPiece(TextPieceKind.Comment, new FlatXmlSpan(start, end - start)));
            return end;
        }

        if (first is '"' or '\'')
            return Add(WordKind.Text, start, QuoteEnd(start));
        if (first == '[' && LongEnd(start) is { } longEnd)
            return Add(WordKind.Text, start, longEnd);
        if (char.IsAsciiDigit(first) || (first == '.' && start + 1 < text.Length && char.IsAsciiDigit(text[start + 1])))
            return Add(WordKind.Number, start, NumberEnd(start));
        if (!IsLetter(first))
            return Add(WordKind.Mark, start, start + 1);

        var after = start + 1;
        while (after < text.Length && (IsLetter(text[after]) || char.IsAsciiDigit(text[after])))
            after++;
        return Add(Keywords.Contains(text[start..after]) ? WordKind.Keyword : WordKind.Name, start, after);
    }

    private int Add(WordKind kind, int start, int end)
    {
        words.Add(new Word(kind, start, end));
        if (kind is WordKind.Keyword)
            pieces.Add(new TextPiece(TextPieceKind.Element, new FlatXmlSpan(start, end - start)));
        else if (kind is WordKind.Text or WordKind.Number)
            pieces.Add(new TextPiece(TextPieceKind.Value, new FlatXmlSpan(start, end - start)));
        return end;
    }

    // Either function name.of:it, or test.case("Name".
    private void ReadPart(int index)
    {
        if (Says(index, "function") && KindOf(index + 1) == WordKind.Name)
        {
            var end = index + 1;
            while ((Says(end + 1, ".") || Says(end + 1, ":")) && KindOf(end + 2) == WordKind.Name)
                end += 2;
            AddPart(text[words[index + 1].Start..words[end].End], words[index].Start);
        }
        else if (Says(index, "test") && Says(index + 1, ".") && Says(index + 2, "case") && Says(index + 3, "(") && KindOf(index + 4) == WordKind.Text)
        {
            AddPart(NameIn(text[words[index + 4].Start..words[index + 4].End]), words[index].Start);
        }
    }

    // What a quoted name says, near enough to know it by.
    private static string NameIn(string written)
    {
        if (written[0] == '[')
            return written.Trim('[', ']', '=');
        var inside = written.Length > 1 && written[^1] == written[0] ? written[1..^1] : written[1..];
        return inside.Replace($"\\{written[0]}", $"{written[0]}", StringComparison.Ordinal);
    }

    private void AddPart(string name, int place)
    {
        outline.Add(new OutlineRow(outline.Count, 0, name, ""));
        places.Add(place);
    }

    private WordKind? KindOf(int index) => index < words.Count ? words[index].Kind : null;

    private bool Says(int index, string word) =>
        KindOf(index) is not (null or WordKind.Text) && text.AsSpan(words[index].Start, words[index].End - words[index].Start).SequenceEqual(word);

    private bool IsAt(int start, string mark) => string.CompareOrdinal(text, start, mark, 0, mark.Length) == 0;

    private static bool IsLetter(char one) => char.IsAsciiLetter(one) || one == '_';

    private int LineEnd(int start) => text.IndexOf('\n', start) is >= 0 and var end ? end : text.Length;

    // One that's never closed ends with its line, so the colour doesn't spill over what's below while it's being typed.
    private int QuoteEnd(int start)
    {
        for (var at = start + 1; at < text.Length; at++)
        {
            if (text[at] == '\\')
                at++;
            else if (text[at] == text[start])
                return at + 1;
            else if (text[at] == '\n')
                return at;
        }

        return text.Length;
    }

    /// <returns>The end of what begins with [[ or [=[ here, or <see langword="null"/> when nothing does.</returns>
    private int? LongEnd(int start)
    {
        if (start >= text.Length || text[start] != '[')
            return null;
        var level = 0;
        while (start + 1 + level < text.Length && text[start + 1 + level] == '=')
            level++;
        if (start + 1 + level >= text.Length || text[start + 1 + level] != '[')
            return null;
        var close = $"]{new string('=', level)}]";
        return text.IndexOf(close, start + 2 + level, StringComparison.Ordinal) is >= 0 and var end ? end + close.Length : text.Length;
    }

    private int NumberEnd(int start)
    {
        var at = start + 1;
        while (at < text.Length && (char.IsAsciiLetterOrDigit(text[at]) || (text[at] == '.' && !IsAt(at, ".."))
            || (text[at] is '+' or '-' && text[at - 1] is 'e' or 'E' or 'p' or 'P')))
            at++;
        return at;
    }

    private readonly record struct Word(WordKind Kind, int Start, int End);
}
