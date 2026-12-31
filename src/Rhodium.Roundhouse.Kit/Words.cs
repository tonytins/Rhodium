using CSTNet;
using Rhodium.Interface.Strings;

namespace Rhodium.Roundhouse;

/// <summary>
/// Everything Roundhouse says, by its key in the tables beside it. A key that's missing shows as its table and key, and is reported once.
/// What Rhodium's own reader says about a document is Rhodium's, and isn't here.
/// </summary>
public static class Words
{
    private const int Window = 1;
    private const int Elements = 2;
    private const int Fields = 3;
    private const int Choices = 4;

    // The tables are read as they're asked for, which can be from more than one thread.
    private static readonly Lock Reading = new();
    private static readonly StringTables Tables = new(Path.Combine(AppContext.BaseDirectory, "strings"));
    private static readonly HashSet<string> Missing = new(StringComparer.Ordinal);

    /// <summary>Hears about words that aren't there.</summary>
    public static Action<string>? Report { get; set; }

    /// <summary>What the windows, the menus, and the status line say.</summary>
    public static string Of(string key) => Find(Window, key);

    /// <summary>The same, with something filled in, such as a file's name.</summary>
    public static string With(string key, params string[] values) => CST.Format(Of(key), [.. values]);

    /// <summary>What an element is called, such as <c>Text Field</c> for <c>TextField</c>.</summary>
    public static string ForElement(string name) => Find(Elements, name);

    /// <summary>What an attribute is called beside its field, or beside its box for one that's on or off.</summary>
    public static string ForField(string attribute) => Find(Fields, attribute);

    /// <summary>What a value is called where there are a few to choose from.</summary>
    public static string ForChoice(string value) => Find(Choices, value);

    private static string Find(int table, string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        lock (Reading)
        {
            if (Tables.Find(table, key) is { } text)
                return text;
            var place = $"{table}:{key}";
            if (Missing.Add(place))
                Report?.Invoke($"There are no words for {place}.");
            return place;
        }
    }
}
