using Rhodium.Scripting;
using Rhodium.Tests.Shell;

namespace Rhodium.Tests.Scripting;

public sealed class ScriptFileTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), $"rhodium-script-{Guid.NewGuid():N}").Replace('\\', '/');

    public ScriptFileTests() => Directory.CreateDirectory(folder);

    public void Dispose() => Directory.Delete(folder, recursive: true);

    [Theory]
    [InlineData("/mnt/user/apps/Notes.app/Contents/Lua/main.lua", "Notes.app/Contents/Lua/main.lua")]
    [InlineData("/work/Old.app/Contents/Notes.app/Contents/Lua/a/b.lua", "Notes.app/Contents/Lua/a/b.lua")]
    [InlineData("/mnt/system/lib/foundation/args.lua", "/mnt/system/lib/foundation/args.lua")]
    public void AnAppsFileIsNamedFromItsBundle(string path, string name) => Assert.Equal(name, ScriptFile.NameOf(path));

    [Fact]
    public void ErrorsInAnAppSayWhichFileAndLine()
    {
        var main = Write("Lua/main.lua", "local rolls = require('rolls')\nrolls.fail()");
        Write("Lua/rolls.lua", "return {\n  fail = function() error('broken') end,\n}");

        Assert.Equal("Lua error: Dice.app/Contents/Lua/rolls.lua:2: broken", Run(main)[0]);
    }

    [Fact]
    public void AMistakeInAModuleSaysWhereItIs()
    {
        var main = Write("Lua/main.lua", "require('rolls')");
        Write("Lua/rolls.lua", "local a = 1\nlocal = 2");

        Assert.StartsWith("Lua error: Dice.app/Contents/Lua/rolls.lua:2: ", Run(main)[0]);
    }

    [Fact]
    public void AMistakeInTheMainScriptSaysWhereItIs() =>
        Assert.StartsWith("Lua error: Dice.app/Contents/Lua/main.lua:2: ", Run(Write("Lua/main.lua", "\nlocal = 2"))[0]);

    [Fact]
    public void AMissingScriptIsReported() =>
        Assert.StartsWith("Lua error: cannot read Dice.app/Contents/Lua/none.lua: ", Run(Write("Lua/main.lua", "").Replace("main", "none"))[0]);

    [Fact]
    public void AFirstLineForAUnixShellIsSkippedAndCounted() =>
        Assert.Equal(["2"], Run(Write("Lua/main.lua", "\uFEFF#!/usr/bin/lua\nprint(debug.getinfo(1, 'l').currentline)")));

    [Fact]
    public void BytesThatAreNotTextStayAsTheyWere()
    {
        var main = Write("Lua/main.lua", "");
        File.WriteAllBytes(main, [.. "print(#'"u8, 0xFF, 0xE9, .. "', #'é')"u8]);

        Assert.Equal(["2\t2"], Run(main));
    }

    [Fact]
    public void NothingUsedToLoadScriptsIsLeftForThem() =>
        Assert.Equal(["nil\tnil"], Run(Write("Lua/main.lua", "print(__foundation_main, __foundation_load)")));

    private List<string> Run(string main)
    {
        List<string> lines = [];
        LuaRunner.Run(new FakeOutput(lines), folder, lua => ScriptFile.Run(lua, main), new FakeSystemInfo(), libraryDirectory: Path.GetDirectoryName(main)!.Replace('\\', '/'));
        return lines;
    }

    private string Write(string file, string code)
    {
        var path = $"{folder}/Dice.app/Contents/{file}";
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, code);
        return path;
    }

    private sealed class FakeOutput(List<string> lines) : Rhodium.Shell.IShellOutput
    {
        public void WriteLine(string text) => lines.Add(text);

        public void Clear() => lines.Clear();
    }
}
