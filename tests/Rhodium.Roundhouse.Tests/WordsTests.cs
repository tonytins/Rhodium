using System.Text.RegularExpressions;
using CSTNet;
using Rhodium.Roundhouse;
using Rhodium.Roundhouse.Designing;

namespace Rhodium.Tests;

public sealed partial class WordsTests
{
    private static readonly string Tables = Path.Combine(Repository.Root, "src/Rhodium.Roundhouse.Kit/Strings");

    [Fact]
    public void Every_table_can_be_read()
    {
        foreach (var table in Directory.GetFiles(Tables))
            Assert.Empty(CSTTable.Parse(File.ReadAllText(table)).Problems);
    }

    [Fact]
    public void The_window_has_the_words_it_asks_for_and_no_others()
    {
        var asked = Directory.EnumerateFiles(Path.Combine(Repository.Root, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(file => file.Contains("Rhodium.Roundhouse", StringComparison.Ordinal) && !file.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .SelectMany(file => Asked().Matches(File.ReadAllText(file)))
            .Select(match => match.Groups[1].Value)
            .Distinct();

        Assert.Equal(KeysOf("_1_roundhouse.cst"), asked.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Every_element_field_and_choice_has_words()
    {
        Assert.Equal(KeysOf("_2_elements.cst"), ElementFields.Elements.Order(StringComparer.Ordinal));
        Assert.Equal(KeysOf("_3_fields.cst"), ElementFields.Attributes.Concat(["x", "y", "right", "bottom"]).Distinct().Order(StringComparer.Ordinal));
        Assert.Equal(KeysOf("_4_choices.cst"), ElementFields.Values.Distinct().Order(StringComparer.Ordinal));
    }

    [Fact]
    public void Missing_words_show_where_they_should_be()
    {
        Assert.Equal("1:nothing", Words.Of("nothing"));
        Assert.Equal("a.uix is a folder.", Words.With("isFolder", "a.uix"));
    }

    [GeneratedRegex("Words\\.(?:Of|With)\\(\"(\\w+)\"")]
    private static partial Regex Asked();

    private static IEnumerable<string> KeysOf(string table) =>
        CSTTable.Parse(File.ReadAllText(Path.Combine(Tables, table))).Entries.Select(entry => entry.Key!).Where(key => key is not null).Order(StringComparer.Ordinal);
}
