using System.Diagnostics;
using Rhodium.Interface.Documents;
using Rhodium.Scripting;
using Rhodium.Shell;
using Rhodium.Shell.Sessions;
using Rhodium.Tests.Scripting;

namespace Rhodium.Tests.Shell;

/// <summary>Shells that run a command a little at a time beside the desktop.</summary>
public sealed class ShellSessionTests : IDisposable
{
    private readonly string folder = $"{Path.GetTempPath().TrimEnd('/')}/rhodium-session-{Guid.NewGuid():N}";
    private readonly CommandRegistry commands = new();
    private readonly ShellSessions sessions;
    private readonly List<OutputPart> printed = [];
    private readonly List<string> events = [];

    public ShellSessionTests()
    {
        Directory.CreateDirectory(folder);
        sessions = new ShellSessions(new RecordingHost(), commands, () => null);
        commands.Register(new Doing("forever", context =>
            LuaRunner.Run(context.Output, "/", lua => lua.DoString("while true do end"), stop: context.Interruption)));
        commands.Register(new Doing("two", context =>
        {
            context.Output.WriteLine("one");
            context.Output.WriteWarning("two");
        }));
    }

    public void Dispose() => Directory.Delete(folder, recursive: true);

    [Fact]
    public void ALineRunsOnceItHasATurn()
    {
        var session = Open();

        Assert.Null(session.Run("two"));
        Assert.Equal("two", session.Running);
        Assert.Empty(printed);
        Finish();

        Assert.Null(session.Running);
        Assert.Equal([new("one\n"), new("two\n", ColorRole.Warning)], printed);
        Assert.Equal(["printed", "finished"], events);
        Assert.False(sessions.IsBusy);
    }

    [Fact]
    public void ACommandThatNeverEndsLeavesTimeForTheDesktopAndCanBeStopped()
    {
        var session = Open();
        session.Run("forever");

        var started = Stopwatch.StartNew();
        for (var turn = 0; turn < 5; turn++)
            Assert.True(sessions.Tick());
        Assert.True(started.Elapsed < TimeSpan.FromSeconds(5));
        Assert.Equal("a command is already running", session.Run("two"));

        session.Stop();
        Finish();

        Assert.Equal([new("Interrupted.\n", ColorRole.Warning)], printed);
        Assert.Equal(["printed", "stopped"], events);
        Assert.Null(session.Run("two"));
    }

    [Fact]
    public void OutputArrivesWhileTheCommandRuns()
    {
        commands.Register(new Doing("talk", context => LuaRunner.Run(
            context.Output, "/", lua => lua.DoString("print('first') while true do end"), stop: context.Interruption)));
        var session = Open();
        session.Run("talk");

        sessions.Tick();

        Assert.Equal([new("first\n")], printed);
        Assert.Equal("talk", session.Running);
        session.Close();
        Finish();
    }

    [Fact]
    public void WaitingForTheNetworkHoldsNothingUpAndCanBeLeft()
    {
        using ManualResetEventSlim answer = new();
        commands.Register(new Doing("wait", context =>
        {
            CommandThread.Current!.Apart(() => answer.Wait(TimeSpan.FromSeconds(20)));
            context.Output.WriteLine("too late");
        }));
        var session = Open();
        session.Run("wait");

        Assert.False(sessions.Tick());
        Assert.False(sessions.Tick());
        Assert.Equal("wait", session.Running);
        session.Stop();
        Assert.Null(session.Running);
        Assert.Equal(["printed", "stopped"], events);

        // Another line runs while the first is still waiting out of sight.
        session.Run("two");
        while (session.Running is not null)
            sessions.Tick();
        answer.Set();
        Finish();
        Assert.Equal(["Interrupted.\n", "one\n", "two\n"], printed.Select(part => part.Text));
    }

    [Fact]
    public void SessionsHaveFoldersOfTheirOwn()
    {
        Directory.CreateDirectory($"{folder}/in");
        commands.Register(new Doing("in", context => context.CurrentDirectory += "/in"));
        var (one, two) = (Open(), Open());

        one.Run("in");
        two.Run("two");
        Finish();

        Assert.Equal(($"{folder}/in", folder), (one.Directory, two.Directory));
    }

    [Fact]
    public void ClearingDropsWhatWasPrintedBefore()
    {
        commands.Register(new Doing("wipe", context =>
        {
            context.Output.WriteLine("before");
            context.Output.Clear();
            context.Output.WriteLine("after");
        }));

        Open().Run("wipe");
        Finish();

        Assert.Equal(["cleared", "printed", "finished"], events);
        Assert.Equal([new("after\n")], printed);
    }

    [Fact]
    public void ACommandThatBreaksSaysSo()
    {
        commands.Register(new Doing("broken", _ => throw new IOException("No disk.")));

        Open().Run("broken");
        Finish();

        Assert.Equal([new("Command failed (IOException): No disk.\n", ColorRole.Warning)], printed);
    }

    [Fact]
    public void OnlyTheLastOfTooManyLinesWait()
    {
        commands.Register(new Doing("flood", context =>
        {
            for (var line = 0; line <= ShellRun.MostWaiting; line++)
                context.Output.WriteLine($"{line}");
        }));

        Open().Run("flood");
        Finish();

        var lines = printed.Single().Text.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal((ShellRun.MostWaiting, "1"), (lines.Length, lines[0]));
    }

    [Fact]
    public void AClosedSessionStopsAndSaysNothing()
    {
        var session = Open();
        session.Run("forever");
        sessions.Tick();

        session.Close();
        Finish();

        Assert.Empty(events);
        Assert.Equal("the shell is closed", session.Run("two"));
    }

    [Fact]
    public void OnlySoManyRunAtOnce()
    {
        var open = Enumerable.Range(0, ShellSessions.MostRunning).Select(_ => Open()).ToArray();
        foreach (var session in open)
            Assert.Null(session.Run("forever"));

        Assert.Equal("8 commands are already running", Open().Run("two"));

        foreach (var session in open)
            session.Stop();
        Finish();
    }

    [Fact]
    public void WhatACommandLeavesBehindWritesToTheSessionsOutput()
    {
        IShellOutput? kept = null;
        commands.Register(new Doing("keep", context => kept = context.Output));
        RecordingOutput after = new();
        sessions.Output = after;

        Open().Run("keep");
        Finish();
        kept!.WriteLine("later");

        Assert.Equal(["later"], after.Lines);
        Assert.Empty(printed);
    }

    [Fact]
    public void HistoryGoesBackAndReturnsToWhatWasTyped()
    {
        var session = Open();
        Assert.Null(session.Older("dra"));
        foreach (var line in new[] { "two", "two", "  ", "two x" })
        {
            session.Run(line);
            Finish();
        }

        Assert.Equal("two x", session.Older("draft"));
        Assert.Equal("two", session.Older("two x"));
        Assert.Null(session.Older("two"));
        Assert.Equal("two x", session.Newer());
        Assert.Equal("draft", session.Newer());
        Assert.Null(session.Newer());
    }

    [Theory]
    [InlineData("tw", "two ")]
    [InlineData("TW", "two ")]
    [InlineData("nothing", "nothing")]
    [InlineData("two no", "two notes.txt ")]
    [InlineData("two my", "two \"my folder/")]
    [InlineData("two \"my folder/pl", "two \"my folder/plan.txt\" ")]
    [InlineData("two my\\ folder/pl", "two \"my folder/plan.txt\" ")]
    [InlineData("two s", "two sam")]
    [InlineData("two ./no", "two ./notes.txt ")]
    [InlineData("two missing/no", "two missing/no")]
    public void TabFinishesAWord(string typed, string expected)
    {
        MakeFiles();

        var (line, choices) = Open().Complete(typed);

        Assert.Equal(expected, line);
        Assert.Empty(choices);
    }

    [Fact]
    public void TabListsWhatAWordCouldBe()
    {
        MakeFiles();

        var (line, choices) = Open().Complete("two sam");

        Assert.Equal("two sam", line);
        Assert.Equal([new("same/", ColorRole.Folder), new("sample.txt")], choices);
        Assert.Equal(["forever", "two"], Open().Complete("").Choices.Select(choice => choice.Text));
    }

    [Fact]
    public void RolesReachAColouredOutputAndOthersGetPlainText()
    {
        commands.Register(new Doing("paint", context => LuaRunner.Run(context.Output, "/", lua => lua.DoString("""
            io.write("a ")
            foundation.write("b", "good")
            foundation.write(" c\n")
            print(pcall(foundation.write, "d", "loud"))
            """), new FakeSystemInfo())));

        Open().Run("paint");
        Finish();
        RecordingOutput plain = new();
        plain.WriteParts(new OutputPart("a "), new OutputPart("b", ColorRole.Good));

        Assert.Equal([new("a "), new("b", ColorRole.Good), new(" c\nfalse\tfoundation.write doesn't know the role \"loud\"\n")], printed);
        Assert.Equal(["a b"], plain.Lines);
    }

    private void MakeFiles()
    {
        foreach (var name in new[] { "my folder", "same" })
            Directory.CreateDirectory($"{folder}/{name}");
        foreach (var name in new[] { "notes.txt", "sample.txt", "my folder/plan.txt" })
            File.WriteAllText($"{folder}/{name}", "");
    }

    private ShellSession Open() => new(sessions, folder)
    {
        Printed = parts =>
        {
            events.Add("printed");
            printed.AddRange(parts);
        },
        Cleared = () => events.Add("cleared"),
        Finished = stopped => events.Add(stopped ? "stopped" : "finished"),
    };

    private void Finish()
    {
        var started = Stopwatch.StartNew();
        while (sessions.IsBusy)
        {
            sessions.Tick();
            Assert.True(started.Elapsed < TimeSpan.FromSeconds(20), "It never finished.");
        }
    }

    private sealed class Doing(string name, Action<ShellContext> action) : IShellCommand
    {
        public string Name => name;
        public string Summary => "Does what a test says.";
        public string Usage => name;
        public int MinArguments => 0;
        public int MaxArguments => 9;

        public void Execute(ShellContext context, IReadOnlyList<string> arguments) => action(context);
    }
}
