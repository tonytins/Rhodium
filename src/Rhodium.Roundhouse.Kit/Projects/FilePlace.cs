using System.Globalization;
using System.Text.RegularExpressions;

namespace Rhodium.Roundhouse.Projects;

/// <summary>A line of one of a project's files.</summary>
/// <param name="File">From the project's folder, such as <c>App/Lua/main.lua</c>.</param>
/// <param name="Line">Counting from 1.</param>
public sealed partial record FilePlace(string File, int Line)
{
    /// <summary>The file's own name.</summary>
    public string Name => File[(File.LastIndexOf('/') + 1)..];

    /// <summary>The first place that's named in what airo or Rhodium said, and the words that name it.</summary>
    /// <returns>The place, or <see langword="null"/> when there's none.</returns>
    public static (FilePlace Place, string Words)? FindIn(string said)
    {
        ArgumentNullException.ThrowIfNull(said);

        // An interface is named as the app's code names it, from its resources. It comes before the code that opened it.
        return Of(InInterface.Match(said), "App/Resources/") ?? Of(InCode.Match(said), "");
    }

    private static (FilePlace, string)? Of(Match found, string folder) =>
        found.Success && int.TryParse(found.Groups["line"].ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture, out var line) && line > 0
            ? (new FilePlace(folder + found.Groups["file"].Value, line), found.Value)
            : null;

    [GeneratedRegex("""(?<file>(App|Tests)/[^:"'\t\r\n]+?\.lua):(?<line>\d+)(: )?""")]
    private static partial Regex InCode { get; }

    [GeneratedRegex("""(?<file>[^\s:"'/\\]+(/[^\s:"'/\\]+)*\.uix), line (?<line>\d+): """)]
    private static partial Regex InInterface { get; }
}
