using Rhodium.Bundles;
using Rhodium.Processes;
using Rhodium.Scripting;
using Rhodium.Shell;
using Rhodium.Tests.Shell;

namespace Rhodium.Tests.Scripting;

/// <summary>
/// Scripts where Rhodium runs inside another system, as in Roundhouse: their files are the root's, and nothing
/// they can call reaches the host's files or programs.
/// </summary>
public sealed class RootedScriptTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), $"rhodium-rooted-{Guid.NewGuid():N}");
    private readonly string root;
    private readonly string outside;
    private readonly FakeSystemInfo system;

    public RootedScriptTests()
    {
        root = Path.Combine(folder, "root");
        outside = Path.Combine(folder, "outside");
        Directory.CreateDirectory(Path.Combine(root, "mnt", "user"));
        Directory.CreateDirectory(Path.Combine(root, "mnt", "system", "lib", "foundation"));
        Directory.CreateDirectory(outside);
        File.WriteAllText(Path.Combine(outside, "secret.txt"), "the host's");
        File.WriteAllText(Path.Combine(outside, "evil.lua"), "return 'the host ran this'");
        File.WriteAllText(Path.Combine(root, "mnt", "system", "lib", "foundation", "greet.lua"), "return 'hello from the library'");
        system = new FakeSystemInfo { Root = new FileRoot(root), SystemDirectory = "/mnt/system" };
    }

    public void Dispose() => Directory.Delete(folder, recursive: true);

    [Fact]
    public void AScriptsFilesAreTheRoots()
    {
        var lines = Run("""
            assert(foundation.files.write("/mnt/user/note.txt", "kept"))
            print(foundation.files.read("note.txt"))
            local names = {}
            for _, entry in ipairs(foundation.files.list("/")) do names[#names + 1] = entry.name end
            print(table.concat(names, ","))
            """);

        Assert.Equal(["kept", "mnt"], lines);
        Assert.Equal("kept", File.ReadAllText(Path.Combine(root, "mnt", "user", "note.txt")));
    }

    [Fact]
    public void DotDotAndTheHostsOwnPathsStayInside()
    {
        var secret = Path.Combine(outside, "secret.txt").Replace('\\', '/');
        var lines = Run($$"""
            print(foundation.files.read("/../../outside/secret.txt"))
            print(foundation.files.read("{{secret}}"))
            print(foundation.files.write("/../../escaped.txt", "out"))
            """);

        Assert.DoesNotContain(lines, line => line.Contains("the host's"));
        Assert.False(File.Exists(Path.Combine(folder, "escaped.txt")));
        Assert.True(File.Exists(Path.Combine(root, "escaped.txt")));
    }

    [Fact]
    public void ALinkPlantedTowardTheHostLeadsNowhere()
    {
        Directory.CreateSymbolicLink(Path.Combine(root, "mnt", "user", "out"), outside);

        var lines = Run("""
            print(foundation.files.read("/mnt/user/out/secret.txt"))
            print(foundation.files.write("/mnt/user/out/planted.txt", "x"))
            print(foundation.files.remove("/mnt/user/out/secret.txt"))
            """);

        Assert.All(lines, line => Assert.Contains("leads outside Rhodium's files", line));
        Assert.True(File.Exists(Path.Combine(outside, "secret.txt")));
        Assert.False(File.Exists(Path.Combine(outside, "planted.txt")));
    }

    [Theory]
    [InlineData("io.open('/etc/passwd')", "io.open")]
    [InlineData("io.lines('/etc/passwd')", "io.lines")]
    [InlineData("io.popen('ls')", "io.popen")]
    [InlineData("os.execute('echo hi')", "os.execute")]
    [InlineData("os.remove('/tmp/x')", "os.remove")]
    [InlineData("os.rename('/tmp/x', '/tmp/y')", "os.rename")]
    [InlineData("os.getenv('HOME')", "os.getenv")]
    [InlineData("dofile('/etc/passwd')", "dofile")]
    [InlineData("loadfile('/etc/passwd')", "loadfile")]
    public void LuasOwnWaysToTheHostAreRefusedWithAReason(string call, string name)
    {
        var lines = Run($"print(pcall(function() return {call} end))");

        Assert.Contains($"{name} isn't available while Rhodium runs inside another system", lines[0]);
    }

    [Fact]
    public void DebugAndNativeLibrariesAreGone()
    {
        var lines = Run("print(debug, package.loadlib, package.searchpath, package.cpath)");

        Assert.Equal("nil\tnil\tnil\t", lines[0]);
    }

    [Fact]
    public void WriteAndLoadingTextStillWork()
    {
        var lines = Run("""
            io.write("written\n")
            print(load("return 1 + 1")())
            print(os.time() > 0)
            """);

        Assert.Equal(["written", "2", "true"], lines);
    }

    [Fact]
    public void RequireLoadsFromItsOwnFoldersOnlyEvenIfAScriptChangesThePath()
    {
        var evil = Path.Combine(outside, "?.lua").Replace('\\', '/');
        var lines = Run($$"""
            print(require("foundation.greet"))
            print(select(2, require("foundation.greet")))
            package.path = "{{evil}}"
            print(pcall(require, "evil"))
            """);

        // Where it was found isn't the host's path, which would say where Rhodium's files are.
        Assert.Equal("hello from the library\tfoundation.greet", lines[0]);
        Assert.StartsWith("false", lines[2]);
        Assert.DoesNotContain("the host ran this", lines[2]);
    }

    [Fact]
    public void WithoutARootLuasOwnLibrariesAreAsTheKernelHasThem()
    {
        RecordingOutput output = new();

        LuaRunner.Run(output, "/", lua => lua.DoString("print(type(io.open), type(os.execute), type(debug))"), new FakeSystemInfo());

        Assert.Equal(["function\tfunction\ttable"], output.Lines);
    }

    [Fact]
    public void AnAppSeesItsOwnPathAsRhodiumNamesIt()
    {
        var apps = Path.Combine(root, "mnt", "user", "apps");
        var bundle = Path.Combine(apps, "Probe.app");
        Directory.CreateDirectory(Path.Combine(bundle, "Contents", "Lua"));
        File.WriteAllText(Path.Combine(bundle, "Contents", "Info.xml"),
            "<App version='1'><Info identifier='dev.example.probe' name='Probe' version='1.0' needs=''/></App>");
        File.WriteAllText(Path.Combine(bundle, "Contents", "Lua", "main.lua"), "print(foundation.app.path)");
        RecordingOutput output = new();
        AppManager manager = new(apps, new RuntimeCommands(_ => false), new Supervisor(() => TimeSpan.Zero), system);

        Assert.True(manager.OpenApp("/mnt/user/apps/Probe.app", "/mnt/user", output));
        Assert.Equal(["/mnt/user/apps/Probe.app"], output.Lines);
        Assert.False(manager.OpenApp("/../outside", "/mnt/user", output));
        manager.CloseApp("Probe", output);
    }

    private List<string> Run(string code)
    {
        RecordingOutput output = new();
        LuaRunner.Run(output, "/mnt/user", lua => lua.DoString(code), system, scopes: ScriptScopes.All,
            libraryDirectory: Path.Combine(root, "mnt", "system", "lib"));
        return output.Lines;
    }
}
