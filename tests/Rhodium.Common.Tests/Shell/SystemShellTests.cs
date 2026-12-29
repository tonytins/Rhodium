using System.Diagnostics;
using Rhodium.Processes;
using Rhodium.Scripting;
using Rhodium.Shell;
using Rhodium.Tests.Scripting;

namespace Rhodium.Tests.Shell;

/// <summary>The shell as the kernel puts it together, on a disk of the test's own.</summary>
public sealed class SystemShellTests : IDisposable
{
    private readonly SystemPaths paths = new($"{Path.GetTempPath().TrimEnd('/')}/rhodium-shell-{Guid.NewGuid():N}");
    private readonly RecordingOutput output = new();
    private readonly RecordingOutput log = new();
    private readonly RecordingHost host = new();
    private readonly TestConsole console;
    private readonly Supervisor supervisor = new(() => Stopwatch.GetElapsedTime(0));
    private readonly SystemShell shell;

    public SystemShellTests()
    {
        Directory.CreateDirectory(paths.User);
        console = new TestConsole(output);
        shell = Create();
    }

    public void Dispose() => Directory.Delete(paths.Root, recursive: true);

    [Fact]
    public void NeedsProcesses() =>
        Assert.Throws<ArgumentException>(() =>
            new SystemShell(paths, new FakeSystemInfo(), console, log, host));

    [Fact]
    public void StartsInTheUsersFolder() => Assert.Equal($"{paths.User}> ", shell.Prompt);

    [Fact]
    public void BuiltInCommandsWorkWithoutTheSystemsFiles()
    {
        Assert.False(Directory.Exists(paths.System));

        shell.Execute("help");
        Assert.Contains("lua       Run a line of Lua, or open a Lua prompt.", output.Lines);

        shell.Execute("lua print(1 + 1)");
        Assert.Equal("2", output.Lines[^1]);
    }

    [Fact]
    public void NamesFoldersAsScriptsDoWhenItRunsInsideAnotherSystem()
    {
        SystemPaths inside = new($"{paths.Root}/mnt");
        Directory.CreateDirectory($"{inside.User}/notes");
        FakeSystemInfo system = new() { Processes = supervisor, Root = new FileRoot(paths.Root) };
        SystemShell rooted = new(inside, system, console, log, host);
        Assert.Equal("/mnt/user> ", rooted.Prompt);

        rooted.Execute("cd notes");
        Assert.Equal("/mnt/user/notes> ", rooted.Prompt);

        rooted.Execute("cd");
        Assert.Equal("/mnt/user> ", rooted.Prompt);

        rooted.Execute("cd nowhere");
        Assert.Equal(["cd: there's no folder at /mnt/user/nowhere."], output.Lines);
    }

    [Fact]
    public void RunsALuaCommandFromTheCurrentFolder()
    {
        Command("where", "print(foundation.files.resolve('.'))", needs: "files");
        Directory.CreateDirectory($"{paths.User}/notes");

        shell.Execute("cd notes");
        shell.Execute("where");

        Assert.Equal([$"{paths.User}/notes"], output.Lines);
    }

    [Fact]
    public void ACommandThatFailsReturns()
    {
        Command("broken", "error('no good')");

        shell.Execute("broken");
        shell.Execute("lua print('still here')");

        Assert.Contains("no good", output.Lines[0]);
        Assert.Equal("still here", output.Lines[^1]);
    }

    [Fact]
    public void AnExceptionIsLoggedAndTheShellGoesOn()
    {
        shell.Execute("echo");
        Assert.Equal(["\"echo\" isn't a command."], output.Lines);

        // The screen itself fails, so the command can't even report.
        var broken = new SystemShell(paths, System(), new TestConsole(new BrokenOutput()), log, host);
        broken.Execute("help");
        broken.Execute("halt");

        Assert.Equal(["Command failed (IOException): No screen."], log.Lines);
        Assert.Equal(1, host.HaltCount);
    }

    [Fact]
    public void HelpDescribesACommand()
    {
        Command("greet", "", needs: "network");

        shell.Execute("help greet");
        shell.Execute("help cd");
        shell.Execute("help nothing");

        Assert.Equal(
            [
                "A test command.", "Usage: greet [arguments]", "Needs: network",
                "Change the current folder.", "Usage: cd [folder]",
                "\"nothing\" isn't a command.",
            ],
            output.Lines);
    }

    [Theory]
    [InlineData("", 10, 1)] // Every built-in command.
    [InlineData("q", 4, 1)]
    [InlineData(null, 4, 1)]
    public void HelpWaitsAtAFullScreen(string? answer, int listed, int waits)
    {
        console.Size = new ScreenSize(80, listed == 10 ? 9 : 5);
        if (answer is not null)
            console.Typed.Enqueue(answer);

        shell.Execute("help");

        Assert.Equal(listed, output.Lines.Count);
        Assert.Equal(waits, console.Prompts.Count);
    }

    [Fact]
    public void HelpCountsTheRowsALongLineWraps()
    {
        // The first two, apps and cd, are 44 and 36 characters, so they take three rows and two.
        console.Size = new ScreenSize(20, 6);

        shell.Execute("help");

        Assert.Equal(2, output.Lines.Count);
    }

    [Fact]
    public void HelpDoesntWaitInAnAppsShell()
    {
        console.Size = new ScreenSize(80, 3);
        Terminal("help");

        Assert.Contains("shutdown  Turn the machine off.", string.Join('\n', log.Lines));
        Assert.Empty(console.Prompts);
    }

    [Fact]
    public void AnAppsShellHasAFolderAndReportsToTheApp()
    {
        Directory.CreateDirectory($"{paths.User}/notes");
        Terminal("cd notes");

        Assert.Equal(["done\tfalse\t" + $"{paths.User}/notes\tnil"], log.Lines);
        Assert.Equal($"{paths.User}> ", shell.Prompt);
    }

    [Fact]
    public void ACommandInitMadeRunsLinesInTheShellItWasRunFrom()
    {
        Init("""
            -- Needs: shell
            foundation.command { name = "up", run = function() foundation.shell("cd /") end }
            """);
        shell.RunInitScript();

        Terminal("up");

        Assert.Equal(["done\tfalse\t/\tnil"], log.Lines);
        Assert.Equal($"{paths.User}> ", shell.Prompt);
    }

    [Fact]
    public void AnAppCanBeClosedFromItsOwnShell()
    {
        Terminal("close Term");

        Assert.Empty(shell.Apps.Running);
        Assert.Empty(log.Lines);
    }

    [Fact]
    public void NothingWaitsForTheKeyboardInAnAppsShell()
    {
        Command("ask", "print(io.read())");
        Terminal("ask");

        Assert.Equal("nil", log.Lines[0]);
        log.Lines.Clear();
        shell.Execute("close Term");
        Terminal("lua");
        Assert.Equal("lua: the interactive prompt needs the text console.", log.Lines[0]);
    }

    [Theory]
    [InlineData("foundation.openShell('ls')", "foundation.openShell's options are a table")]
    [InlineData("foundation.openShell { onDone = 1 }", "foundation.openShell needs onDone to be a function")]
    [InlineData("foundation.openShell().run('ls')", "use shell:run(...), with a colon")]
    [InlineData("foundation.openShell():run()", "shell:run needs text")]
    public void AMistakeWithAShellIsAnError(string code, string expected)
    {
        App(paths.Apps, "Wrong", code);
        shell.Execute("open wrong");

        Assert.Contains(expected, string.Join('\n', output.Lines));
    }

    // Opens an app that runs a line in a shell of its own, and lets it finish.
    private void Terminal(string line)
    {
        App(paths.Apps, "Term", $$"""
            local shell
            shell = foundation.openShell {
              onOutput = function(parts) for _, part in ipairs(parts) do io.write(part.text) end end,
              onDone = function(stopped) print("done", stopped, shell:folder(), shell:running()) end,
            }
            assert(shell:run("{{line}}"))
            """);
        shell.Sessions.Output = log;
        shell.Execute("open term");
        while (shell.Sessions.IsBusy)
            shell.Sessions.Tick();
    }

    [Fact]
    public void CdGoesHomeAndRefusesWhatIsntAFolder()
    {
        File.WriteAllText($"{paths.User}/note.txt", "");

        shell.Execute("cd /");
        Assert.Equal("/> ", shell.Prompt);
        shell.Execute("cd");
        shell.Execute("cd note.txt");
        shell.Execute("cd missing");

        Assert.Equal($"{paths.User}> ", shell.Prompt);
        Assert.Equal(
            [$"cd: {paths.User}/note.txt is a file.", $"cd: there's no folder at {paths.User}/missing."],
            output.Lines);
    }

    [Fact]
    public void PowerCommandsReachTheHost()
    {
        shell.Execute("clear");
        shell.Execute("halt");
        shell.Execute("reboot");
        shell.Execute("shutdown");

        Assert.Equal((1, 1, 1, 1), (output.ClearCount, host.HaltCount, host.RebootCount, host.ShutdownCount));
    }

    [Fact]
    public void TheLuaPromptReadsLinesAndRunsShellCommands()
    {
        foreach (var line in new[] { "x = 20", "x + 1", "!cd /", "exit" })
            console.Typed.Enqueue(line);

        shell.Execute("lua");

        Assert.Equal("21", output.Lines[^1]);
        Assert.Equal(["lua> ", "lua> ", "lua> ", "lua> "], console.Prompts);
        Assert.Equal("/> ", shell.Prompt);
    }

    [Fact]
    public void AnInterruptionStopsACommand()
    {
        Command("forever", "while true do end");
        console.Interrupted = "Interrupted.";

        shell.Execute("forever");

        Assert.Equal(["Interrupted."], output.Lines);
    }

    [Fact]
    public void AppsAreListedOpenedAndClosed()
    {
        shell.Execute("apps");
        App(paths.Apps, "Notes", "foundation.command { name = 'note', run = function() print('noted') end }");
        App(paths.UserApps, "Pad", "");
        Directory.CreateDirectory($"{paths.UserApps}/Torn.app");

        shell.Execute("open notes");
        shell.Execute("note");
        shell.Execute("apps");
        shell.Execute("close Notes");
        shell.Execute("note");

        Assert.Equal(
            [
                $"There are no apps in {paths.Apps} or {paths.UserApps}.",
                "noted",
                "Notes            system  open",
                "Pad              user",
            ],
            output.Lines[..4]);
        Assert.StartsWith("Torn.app: ", output.Lines[4]);
        Assert.Equal("\"note\" isn't a command.", output.Lines[^1]);
    }

    [Theory]
    [InlineData("open", "Usage: open <app>")]
    [InlineData("open \"\"", "Usage: open <app>")]
    [InlineData("close \"\"", "Usage: close <app>")]
    public void OpenAndCloseNeedAName(string line, string expected)
    {
        shell.Execute(line);

        Assert.Equal([expected], output.Lines);
        Assert.Empty(log.Lines);
    }

    [Fact]
    public void AnAppOpenedByItsPathIsListed()
    {
        var path = App(paths.User, "Loose", "");

        shell.Execute("open Loose.app");
        shell.Execute("apps");

        Assert.Equal($"Loose (from {path})  open", output.Lines[^1]);
    }

    [Fact]
    public void InitSetsUpCommandsThatLast()
    {
        Init("""
            -- Needs: shell
            print("hello")
            foundation.command { name = "greet", run = function() print("hi") end }
            """);

        Assert.Null(shell.RunInitScript());
        shell.Execute("greet");

        Assert.Equal(["hello"], log.Lines);
        Assert.Equal(["hi"], output.Lines);
    }

    [Fact]
    public void AnInitThatFailsLeavesNothingBehind()
    {
        Init("""
            -- Needs: shell
            foundation.command { name = "greet", run = function() print("hi") end }
            error("no good")
            """);

        Assert.Equal($"{paths.InitScript} didn't finish.", shell.RunInitScript());
        shell.Execute("greet");

        Assert.Contains("no good", log.Lines[0]);
        Assert.Equal(["\"greet\" isn't a command."], output.Lines);
    }

    [Fact]
    public void AnInitThatNeverEndsIsStopped()
    {
        Init("while true do end");
        var impatient = Create(TimeSpan.FromMilliseconds(50));

        Assert.Equal($"{paths.InitScript} didn't finish.", impatient.RunInitScript());
        Assert.Equal(["Stopped after 0.05 seconds."], log.Lines);
    }

    [Fact]
    public void AnInitThatCantRunSaysWhy()
    {
        Assert.Equal($"{paths.InitScript} is missing.", shell.RunInitScript());

        Init("-- Needs: everything\n");
        Assert.StartsWith($"{paths.InitScript} can't run. Its -- Needs: line: ", shell.RunInitScript());
        Assert.Empty(log.Lines);
    }

    private SystemShell Create(TimeSpan? startupLimit = null) =>
        new(paths, System(), console, log, host)
        {
            StartupLimit = startupLimit ?? TimeSpan.FromSeconds(10),
        };

    private FakeSystemInfo System() => new() { Processes = supervisor, SystemDirectory = paths.System };

    private void Command(string name, string code, string? needs = null)
    {
        Directory.CreateDirectory(paths.Commands);
        File.WriteAllText($"{paths.Commands}/{name}.lua",
            $"-- A test command.\n{(needs is null ? "" : $"-- Needs: {needs}\n")}{code}\n");
    }

    private void Init(string code)
    {
        Directory.CreateDirectory(paths.System);
        File.WriteAllText(paths.InitScript, code);
    }

    private static string App(string folder, string name, string code)
    {
        var path = $"{folder}/{name}.app";
        Directory.CreateDirectory($"{path}/Contents/Lua");
        File.WriteAllText($"{path}/Contents/Info.xml",
            $"""<App version="1"><Info identifier="test.{name}" name="{name}" needs="shell"/></App>""");
        File.WriteAllText($"{path}/Contents/Lua/main.lua", code);
        return path;
    }

    /// <summary>A console with lines waiting to be typed, and nothing after them.</summary>
    private sealed class TestConsole(IShellOutput output) : IShellConsole
    {
        public Queue<string> Typed { get; } = new();

        public List<string> Prompts { get; } = [];

        public string? Interrupted { get; set; }

        public ScreenSize Size { get; set; } = new(80, 100);

        public void WriteLine(string text) => output.WriteLine(text);

        public void Clear() => output.Clear();

        public string? ReadLine(string prompt)
        {
            Prompts.Add(prompt);
            return Typed.TryDequeue(out var line) ? line : null;
        }

        public string? Interruption() => Interrupted;
    }

    private sealed class BrokenOutput : IShellOutput
    {
        public void WriteLine(string text) => throw new IOException("No screen.");

        public void Clear() => throw new IOException("No screen.");
    }
}
