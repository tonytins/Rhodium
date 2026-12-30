using CSTNet;
using Rhodium.Interface.Strings;

namespace Rhodium.Desktop;

/// <summary>The desktop's own words, by their keys in table 101. One that's missing shows its key, and is reported once.</summary>
public sealed class DesktopText(StringTables tables, Action<string> log)
{
    private const int Table = 101;

    private readonly StringTables tables = tables ?? throw new ArgumentNullException(nameof(tables));
    private readonly Action<string> log = log ?? throw new ArgumentNullException(nameof(log));
    private readonly HashSet<string> missing = new(StringComparer.Ordinal);

    /// <summary>The words for a key.</summary>
    public string this[string key]
    {
        get
        {
            if (tables.Find(Table, key) is { } text)
                return text;
            if (missing.Add(key))
                log($"The desktop's text has no {key} in table {Table}.");
            return $"{Table}:{key}";
        }
    }

    /// <summary>The words for a key, with something filled in, such as an app's name.</summary>
    public string With(string key, params string[] values) => CST.Format(this[key], [.. values]);
}
