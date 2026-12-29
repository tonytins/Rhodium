using System.Text;
using Rhodium.Scripting;
using Rhodium.Tests.Shell;

namespace Rhodium.Tests.Scripting;

public sealed class FilesLibraryTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), $"rhodium-files-{Guid.NewGuid():N}");
    private readonly string system;
    private readonly RecordingOutput output = new();

    public FilesLibraryTests()
    {
        system = Path.Combine(root, "system");
        Directory.CreateDirectory(system);
        File.WriteAllText(Path.Combine(system, "init.lua"), "-- init");
        Directory.CreateDirectory(Path.Combine(root, "notes"));
        File.WriteAllText(Path.Combine(root, "notes", "b.txt"), "bee");
        File.WriteAllText(Path.Combine(root, "A.txt"), "hello");
    }

    public void Dispose() => Directory.Delete(root, recursive: true);

    [Fact]
    public void ListsAFolderSortedByName()
    {
        Run("for _, e in ipairs(foundation.files.list()) do print(e.name, e.type, e.size) end");

        Assert.Equal(["A.txt\tfile\t5", "notes\tfolder\t0", "system\tfolder\t0"], output.Lines);
    }

    [Fact]
    public void ResolvesPathsFromTheCurrentFolder()
    {
        Run("""
            print(foundation.files.resolve())
            print(foundation.files.resolve("notes/../A.txt"))
            print(#foundation.files.list("notes"))
            """);

        Assert.Equal([root, $"{root}/A.txt", "1"], output.Lines);
    }

    [Fact]
    public void DescribesOneEntry()
    {
        Run("local i = foundation.files.info('A.txt') print(i.name, i.path, i.type, i.size)");

        Assert.Equal([$"A.txt\t{root}/A.txt\tfile\t5"], output.Lines);
    }

    [Fact]
    public void ReadsAndWritesBytesExactly()
    {
        Run("""
            local data = "\0\255\r\n\195\169 end"
            assert(foundation.files.write("data.bin", data))
            assert(foundation.files.write("data.bin", "!", true))
            local back = foundation.files.read("data.bin")
            print(#back, back == data .. "!")
            """);

        Assert.Equal(["11\ttrue"], output.Lines);
        Assert.Equal([0, 255, 13, 10, 0xC3, 0xA9, 32, (byte)'e', (byte)'n', (byte)'d', (byte)'!'],
            File.ReadAllBytes(Path.Combine(root, "data.bin"))[..11]);
    }

    [Fact]
    public void KeepsTextAsUtf8()
    {
        Run("assert(foundation.files.write('café.txt', 'naïve')) print(foundation.files.read('café.txt'))");

        Assert.Equal(["naïve"], output.Lines);
        Assert.Equal("naïve", File.ReadAllText(Path.Combine(root, "café.txt"), Encoding.UTF8));
    }

    [Fact]
    public void MakesFoldersAndParents()
    {
        Run("""
            print(foundation.files.mkdir("one"))
            print(foundation.files.mkdir("one"))
            print(foundation.files.mkdir("two/three"))
            print(foundation.files.mkdir("two/three", true))
            print(foundation.files.mkdir("two/three", true))
            """);

        Assert.Equal("true", output.Lines[0]);
        Assert.Equal($"nil\t{root}/one already exists", output.Lines[1]);
        Assert.Equal($"nil\tthere's no folder at {root}/two", output.Lines[2]);
        Assert.Equal(["true", "true"], output.Lines[3..]);
        Assert.True(Directory.Exists(Path.Combine(root, "two", "three")));
    }

    [Fact]
    public void RemovesFilesEmptyFoldersAndWithRecursiveEverything()
    {
        Directory.CreateDirectory(Path.Combine(root, "empty"));

        Run("""
            print(foundation.files.remove("A.txt"))
            print(foundation.files.remove("empty"))
            print(foundation.files.remove("notes"))
            print(foundation.files.remove("notes", true))
            print(foundation.files.remove("nothing"))
            """);

        Assert.Equal(
            [
                "true",
                "true",
                $"nil\t{root}/notes is a folder with things in it",
                "true",
                $"nil\tthere's no file or folder at {root}/nothing",
            ],
            output.Lines);
        Assert.False(Directory.Exists(Path.Combine(root, "notes")));
    }

    [Fact]
    public void MovesFilesAndFoldersWithWhatsInThem()
    {
        Run("""
            print(foundation.files.move("A.txt", "notes/c.txt"))
            print(foundation.files.move("notes", "words"))
            print(foundation.files.read("words/c.txt"), foundation.files.read("words/b.txt"))
            print(foundation.files.info("notes"))
            """);

        Assert.Equal(["true", "true", "hello\tbee", $"nil\tthere's no file or folder at {root}/notes"], output.Lines);
    }

    [Fact]
    public void ANamesCapitalsCanChange()
    {
        Run("print(foundation.files.move('A.txt', 'a.txt'), foundation.files.move('notes', 'Notes'))");

        Assert.Equal(["true\ttrue"], output.Lines);
        Assert.Equal(["Notes", "a.txt", "system"], Directory.GetFileSystemEntries(root).Select(Path.GetFileName).Order(StringComparer.Ordinal));
    }

    [Theory]
    [InlineData("foundation.files.write('system/x.txt', 'x')")]
    [InlineData("foundation.files.move('system/init.lua', 'init.lua')")]
    [InlineData("foundation.files.move('A.txt', 'system/x.txt')")]
    [InlineData("foundation.files.write('SYSTEM/init.lua', 'x')")]
    [InlineData("foundation.files.mkdir('system/new')")]
    [InlineData("foundation.files.remove('system/init.lua')")]
    [InlineData("foundation.files.remove('system', true)")]
    public void RefusesToChangeTheSystemFolder(string call)
    {
        Run($"print(select(2, {call}))");

        Assert.Contains("is the system's own folder", Assert.Single(output.Lines));
        Assert.True(File.Exists(Path.Combine(system, "init.lua")));
        Assert.False(File.Exists(Path.Combine(system, "x.txt")));
    }

    [Fact]
    public void RefusesToRemoveAFolderHoldingTheSystemFolder()
    {
        Run("print(select(2, foundation.files.remove('.', true)))");

        Assert.Contains("holds the system's own folder", Assert.Single(output.Lines));
        Assert.True(Directory.Exists(system));
    }

    [Fact]
    public void ReadsTheSystemFolder()
    {
        Run("print(foundation.files.read('system/init.lua'))");

        Assert.Equal(["-- init"], output.Lines);
    }

    [Theory]
    [InlineData("foundation.files.list('A.txt')", "is a file, not a folder")]
    [InlineData("foundation.files.list('nowhere')", "there's no folder at")]
    [InlineData("foundation.files.info('nowhere')", "there's no file or folder at")]
    [InlineData("foundation.files.read('notes')", "is a folder, not a file")]
    [InlineData("foundation.files.read('nowhere')", "there's no file at")]
    [InlineData("foundation.files.write('notes', 'x')", "is a folder, not a file")]
    [InlineData("foundation.files.write('nowhere/x', 'x')", "there's no folder at")]
    [InlineData("foundation.files.mkdir('A.txt')", "is a file")]
    [InlineData("foundation.files.move('nowhere', 'x')", "there's no file or folder at")]
    [InlineData("foundation.files.move('A.txt', 'notes')", "already exists")]
    [InlineData("foundation.files.move('A.txt', 'nowhere/x')", "there's no folder at")]
    [InlineData("foundation.files.move('notes', 'notes/in')", "can't be moved into itself")]
    [InlineData("foundation.files.move('/', 'x')", "/ can't be moved")]
    public void ExplainsExpectedFailures(string call, string message)
    {
        Run($"local value, problem = {call} print(value, problem)");

        var line = Assert.Single(output.Lines);
        Assert.StartsWith("nil\t", line);
        Assert.Contains(message, line);
    }

    [Fact]
    public void ReportsSpace()
    {
        Run("local s = foundation.files.space() print(s.free, s.total)");

        Assert.Equal([$"{30 * 1024 * 1024}\t{32 * 1024 * 1024}"], output.Lines);
    }

    [Fact]
    public void ReportsUnknownSpace()
    {
        Run("print(foundation.files.space())", new FakeSystemInfo { SystemDirectory = system, DiskSpace = null });

        Assert.Equal([$"nil\tthe space at {root} is unknown"], output.Lines);
    }

    [Fact]
    public void RaisesForAWrongArgumentType()
    {
        Run("print((pcall(foundation.files.read, {})))");

        Assert.Equal(["false"], output.Lines);
    }

    [Fact]
    public void NeedsTheFilesScope()
    {
        Run("print(pcall(foundation.files.list))", scopes: ScriptScopes.System);

        Assert.Contains(FoundationLibrary.UndeclaredMessage("files.list", ScriptScopes.Files), Assert.Single(output.Lines));
    }

    private void Run(string code, FakeSystemInfo? info = null, ScriptScopes scopes = ScriptScopes.All)
    {
        var finished = LuaRunner.Run(
            output, root, lua => lua.DoString(code), info ?? new FakeSystemInfo { SystemDirectory = system }, scopes: scopes);

        Assert.True(finished, string.Join('\n', output.Lines));
    }
}
