using Rhodium.Bundles;
using Rhodium.Processes;
using Rhodium.Scripting;
using Rhodium.Shell;
using Rhodium.Tests.Shell;

namespace Rhodium.Tests.Scripting;

/// <summary>
/// <c>foundation.cst</c>: an app's text from its own tables and the shared ones, as written or
/// with its placeholders filled, and <c>nil</c> and why when there's none.
/// </summary>
public sealed class CstLibraryTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), $"rhodium-cst-{Guid.NewGuid():N}");
    private readonly RecordingOutput output = new();
    private readonly AppManager manager;

    public CstLibraryTests()
    {
        var system = Path.Combine(root, "system");
        Directory.CreateDirectory(Path.Combine(system, "strings"));
        File.WriteAllText(Path.Combine(system, "strings", "_100_common.cst"), "1 ^OK^\n");
        Directory.CreateDirectory(Path.Combine(root, "apps"));
        CommandRegistry registry = new();
        manager = new AppManager(
            Path.Combine(root, "apps"),
            new RuntimeCommands(registry.IsBuiltIn),
            new Supervisor(() => TimeSpan.Zero),
            new FakeSystemInfo(),
            stringsDirectory: Path.Combine(system, "strings"));
    }

    public void Dispose()
    {
        if (manager.IsOpen("dev.example.pad"))
            manager.CloseApp("Pad", new RecordingOutput());
        Directory.Delete(root, recursive: true);
    }

    [Fact]
    public void GetGivesTheTextAsWritten()
    {
        Open("""
            print(foundation.cst.get(1, 1))
            print(foundation.cst.get(1, 2))
            print(foundation.cst.get(1, "ok button"))
            print(foundation.cst.get(100, 1))
            """);

        Assert.Equal(["Notes", "%d notes by %s", "Accept", "OK"], output.Lines);
    }

    [Fact]
    public void FormatFillsThePlaceholdersInOrder()
    {
        Open("""
            print(foundation.cst.format(1, 2, 3, "Tony"))
            print(foundation.cst.format(1, 2, 2.5, "Tony"))
            print(foundation.cst.format(1, 2, 3))
            print(foundation.cst.format(1, 1))
            """);

        // A placeholder with no value left stays as written, so the mistake shows.
        Assert.Equal(["3 notes by Tony", "2.5 notes by Tony", "3 notes by %s", "Notes"], output.Lines);
    }

    [Fact]
    public void MissingTextIsNilAndWhy()
    {
        Open("""
            print(foundation.cst.get(1, 9))
            print(foundation.cst.format(7, 1, "x"))
            print(foundation.cst.get(1, 3))
            """);

        Assert.Equal("nil\tthere's no text for table 1, key 9", output.Lines[0]);
        Assert.Equal("nil\tthere's no text for table 7, key 1", output.Lines[1]);
        // What the tables found while looking is the reason, such as a reference to nothing.
        Assert.StartsWith("nil\tTable 1, key 3 refers to table 1, key 8, which isn't there", output.Lines[2], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("foundation.cst.format(1, 2, {})", "foundation.cst.format: argument 3 must be text or a number, not a table")]
    [InlineData("foundation.cst.format(1, 2, 3, nil)", "foundation.cst.format: argument 4 must be text or a number, not nil")]
    [InlineData("foundation.cst.get(1)", "foundation.cst.get needs a key")]
    [InlineData("foundation.cst.get(-1, 1)", "a table is numbered 0 or more")]
    public void MistakesInTheCodeAreErrors(string call, string message)
    {
        Open($"print(pcall(function() return {call} end))");

        Assert.StartsWith("false", output.Lines[0], StringComparison.Ordinal);
        Assert.Contains(message, output.Lines[0], StringComparison.Ordinal);
    }

    [Fact]
    public void OnlyAppsHaveIt()
    {
        RecordingOutput script = new();

        Assert.True(LuaRunner.Run(script, "/mnt", lua => lua.DoString("print(pcall(foundation.cst.get, 1, 1))"), new FakeSystemInfo()));
        Assert.Equal([$"false\t{CstLibrary.NotAppMessage}"], script.Lines);
    }

    private void Open(string main)
    {
        var contents = Path.Combine(root, "apps", "Pad.app", "Contents");
        Directory.CreateDirectory(Path.Combine(contents, "Lua"));
        Directory.CreateDirectory(Path.Combine(contents, "Resources"));
        File.WriteAllText(Path.Combine(contents, "Info.xml"), """<App version="1"><Info identifier="dev.example.pad" name="Pad"/></App>""");
        File.WriteAllText(Path.Combine(contents, "Lua", "main.lua"), main + "\n");
        File.WriteAllText(Path.Combine(contents, "Resources", "_1_pad.cst"),
            "1 ^Notes^\n2 ^%d notes by %s^\nok button ^Accept^\n3 ^\u0002<cst><cst_id>1</cst_id><string_id>8</string_id></cst>^\n");

        Assert.True(manager.OpenApp("Pad", root, output), string.Join('\n', output.Lines));
    }
}
