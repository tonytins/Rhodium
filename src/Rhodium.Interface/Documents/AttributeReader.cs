using System.Globalization;
using Rhodium.Interface.Xml;

namespace Rhodium.Interface.Documents;

/// <summary>Reads one element's attributes, and remembers which were asked for, so the rest can be reported.</summary>
internal sealed class AttributeReader(FlatXmlElement element, List<SkippedAttribute> skipped)
{
    private static readonly Dictionary<string, ColorRole> ColorRoles = new(StringComparer.Ordinal)
    {
        ["text"] = ColorRole.Text,
        ["secondaryText"] = ColorRole.SecondaryText,
        ["disabledText"] = ColorRole.DisabledText,
        ["highlightedText"] = ColorRole.HighlightedText,
        ["accent"] = ColorRole.Accent,
        ["panel"] = ColorRole.Panel,
        ["inputBackground"] = ColorRole.InputBackground,
        ["border"] = ColorRole.Border,
        ["selection"] = ColorRole.Selection,
        ["good"] = ColorRole.Good,
        ["warning"] = ColorRole.Warning,
    };

    private static readonly Dictionary<string, SizeRole> SizeRoles = new(StringComparer.Ordinal)
    {
        ["caption"] = SizeRole.Caption,
        ["body"] = SizeRole.Body,
        ["title"] = SizeRole.Title,
        ["largeTitle"] = SizeRole.LargeTitle,
    };

    private const int LargestText = 200;

    private readonly HashSet<string> known = new(StringComparer.Ordinal);

    public int Line => element.Line;

    public InterfaceException Problem(string reason) => new(reason, element.Line);

    /// <summary>Notes the attributes nothing asked for.</summary>
    public void Finish()
    {
        foreach (var (name, _) in element.Attributes)
        {
            if (!known.Contains(name))
                skipped.Add(new SkippedAttribute(element.Name, name, element.Line));
        }
    }

    public string? Text(string name)
    {
        known.Add(name);
        return element[name];
    }

    public string? Name() => Text("name") switch
    {
        null => null,
        { } name when string.IsNullOrWhiteSpace(name) => throw Problem("Its name is empty."),
        { } name => name,
    };

    public int? Number(string name, int minimum)
    {
        if (Text(name) is not { } text)
            return null;
        if (!int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var number))
            throw Problem($"{name}=\"{text}\" isn't a whole number.");
        if (number < minimum || number > InterfaceReader.LargestNumber)
            throw Problem($"{name}=\"{text}\" has to be from {minimum} to {InterfaceReader.LargestNumber}.");
        return number;
    }

    public int RequiredNumber(string name, int minimum) =>
        Number(name, minimum) ?? throw Problem($"<{element.Name}> needs a {name}.");

    public T Choice<T>(string name, T otherwise, params ReadOnlySpan<(string Word, T Value)> choices)
    {
        if (Text(name) is not { } text)
            return otherwise;
        foreach (var (word, value) in choices)
        {
            if (word == text)
                return value;
        }

        List<string> words = [];
        foreach (var (word, _) in choices)
            words.Add(word);
        throw Problem($"{name}=\"{text}\" has to be {string.Join(" or ", words)}.");
    }

    public ColorValue? Color(string name)
    {
        if (Text(name) is not { } text)
            return null;
        if (ColorRoles.TryGetValue(text, out var role))
            return role;
        if (Interface.Color.TryParse(text, out var color))
            return color;
        throw Problem($"{name}=\"{text}\" isn't a colour, such as secondaryText or #203020.");
    }

    public SizeValue? Size(string name)
    {
        if (Text(name) is not { } text)
            return null;
        if (SizeRoles.TryGetValue(text, out var role))
            return role;
        if (int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var pixels) && pixels is > 0 and <= LargestText)
            return pixels;
        throw Problem($"{name}=\"{text}\" isn't a size, such as title or a number from 1 to {LargestText}.");
    }

    /// <summary>Keys joined with <c>+</c>, such as <c>Ctrl+Shift+S</c>: Ctrl or Alt, Shift if it's wanted, then a letter or digit.</summary>
    public Shortcut? Shortcut(string name)
    {
        if (Text(name) is not { } text)
            return null;

        var words = text.Split('+');
        HashSet<string> held = new(words[..^1], StringComparer.Ordinal);
        var isKnown = held.Count == words.Length - 1 && held.IsSubsetOf(["Ctrl", "Alt", "Shift"]);
        if (!isKnown || !(held.Contains("Ctrl") || held.Contains("Alt")) || words[^1] is not [var key] || !char.IsAsciiLetterOrDigit(key))
            throw Problem($"{name}=\"{text}\" isn't a shortcut, such as Ctrl+N or Ctrl+Shift+S.");
        return new Shortcut(char.ToLowerInvariant(key), held.Contains("Ctrl"), held.Contains("Shift"), held.Contains("Alt"));
    }

    /// <summary>Keys with spaces between them: characters, or the names of keys that type nothing.</summary>
    public IReadOnlyList<ButtonKey> Keys(string name)
    {
        List<ButtonKey> keys = [];
        foreach (var word in (Text(name) ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            ButtonKey key = word switch
            {
                "Escape" => new(NamedKey.Escape),
                "Backspace" => new(NamedKey.Backspace),
                "Delete" => new(NamedKey.Delete),
                { Length: 1 } => new(word[0]),
                _ => throw Problem($"{name}: \"{word}\" isn't a character, or Escape, Backspace, or Delete."),
            };
            if (keys.Contains(key))
                throw Problem($"{name}: {key} is there twice.");
            keys.Add(key);
        }

        return keys;
    }
}
