using System.Net;
using System.Net.Sockets;
using Rhodium.Airo.Projects;
using Rhodium.Roundhouse.Projects;
using Rhodium.Roundhouse.Running;
using Rhodium.Roundhouse.Testing;

namespace Rhodium.Tests.Running;

/// <summary>Running an app with Rhodium's own side of vdb at the other end of a socket.</summary>
public sealed class AppRunnerTests : IDisposable
{
    private const string Dice = "org.example.dice";

    private readonly Folder folder = new();
    private readonly ListeningRhodium rhodium = new();
    private readonly AppProject project;
    private readonly RhodiumKeys keys;
    private readonly AppRunner runner;
    private readonly List<string> codes = [];

    public AppRunnerTests()
    {
        project = AppProject.Open(new ProjectDraft("Dice", StartsWith.Window, "", folder.Path, "org.example").Make());
        keys = new RhodiumKeys(Path.Combine(folder.Path, "vdb"));
        runner = new AppRunner(new RhodiumPlace("127.0.0.1", rhodium.Port, keys));
    }

    private static CancellationToken Stop => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        runner.Dispose();
        rhodium.Dispose();
        folder.Dispose();
    }

    private Task<bool> Agree(string code)
    {
        codes.Add(code);
        return Task.FromResult(true);
    }

    private Task<string?> Run() => runner.RunAsync(project, Agree, Stop);

    private async Task<IReadOnlyList<ResultLine>> Printed(int count)
    {
        for (var tries = 0; tries < 500 && runner.Output!.Lines.Count < count; tries++)
        {
            runner.Output.TakeIn();
            await Task.Delay(5, Stop);
        }

        return runner.Output!.Lines;
    }

    [Fact]
    public async Task The_first_run_pairs_and_the_next_uses_the_same_connection()
    {
        Assert.Null(await Run());
        Assert.Equal(6, Assert.Single(codes).Length);
        Assert.Equal(["Dice.app"], rhodium.Launched);
        Assert.Equal(File.ReadAllText(Path.Combine(project.AppFolder, "Lua", "main.lua")), File.ReadAllText($"{rhodium.AppsFolder}/Dice.app/Contents/Lua/main.lua"));

        File.WriteAllText(Path.Combine(project.AppFolder, "Lua", "main.lua"), "print('again')");
        Assert.Null(await Run());
        Assert.Equal("print('again')", File.ReadAllText($"{rhodium.AppsFolder}/Dice.app/Contents/Lua/main.lua"));
        Assert.Single(codes);
        Assert.Single(rhodium.Access.Connected);
    }

    [Fact]
    public async Task What_it_paired_with_is_kept_for_the_next_time_and_only_the_owner_can_read_the_key()
    {
        await Run();
        runner.Close();
        using AppRunner later = new(new RhodiumPlace("127.0.0.1", rhodium.Port, new RhodiumKeys(Path.Combine(folder.Path, "vdb"))));
        Assert.Null(await later.RunAsync(project, Agree, Stop));
        Assert.Single(codes);

        Assert.Matches($"^127\\.0\\.0\\.1:{rhodium.Port} [0-9a-f]{{64}}\n$", File.ReadAllText(Path.Combine(folder.Path, "vdb", "paired")));
        if (!OperatingSystem.IsWindows())
            Assert.Equal(UnixFileMode.UserRead | UnixFileMode.UserWrite, File.GetUnixFileMode(Path.Combine(folder.Path, "vdb", "key")));
    }

    [Fact]
    public async Task Saying_the_codes_differ_sends_nothing()
    {
        rhodium.Trusts = null;
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => runner.RunAsync(project, _ => Task.FromResult(false), Stop));
        Assert.Empty(rhodium.Launched);
        Assert.False(File.Exists(Path.Combine(folder.Path, "vdb", "paired")));
    }

    [Fact]
    public async Task Refusing_on_Rhodium_ends_it_while_someone_here_is_still_looking()
    {
        rhodium.Trusts = false;
        TaskCompletionSource<bool> never = new();
        var problem = await Assert.ThrowsAsync<RhodiumException>(() => runner.RunAsync(project, _ => never.Task, Stop));
        Assert.Equal("Rhodium ended the connection: they didn't trust this computer.", problem.Message);
        Assert.False(File.Exists(Path.Combine(folder.Path, "vdb", "paired")));
    }

    [Fact]
    public async Task Only_this_apps_lines_are_kept()
    {
        await Run();
        rhodium.Print("six", Dice);
        rhodium.Print("nine", "org.example.cards");
        rhodium.Print("Cards crashed: its code failed 3 times within a minute.", null);
        rhodium.Print("Dice crashed: its code failed 3 times within a minute.", null);
        var lines = await Printed(2);
        Assert.Equal([("six", ResultKind.Printed), ("Dice crashed: its code failed 3 times within a minute.", ResultKind.Error)], lines.Select(line => (line.Words, line.Kind)));
    }

    [Fact]
    public async Task An_error_names_the_projects_file_and_takes_its_place_from_the_traceback_when_it_has_none()
    {
        rhodium.Opens = _ =>
        {
            rhodium.PrintNow("Lua error: Dice.app/Contents/Lua/main.lua:3: no luck", Dice);
            rhodium.PrintNow("stack traceback:\n\t[C]: in function 'error'\n\tDice.app/Contents/Lua/main.lua:3: in main chunk", Dice);
            rhodium.PrintNow("Lua error: out of luck", Dice);
            rhodium.PrintNow("stack traceback:\n\t[C]: in ?\n\tDice.app/Contents/Lua/roll.lua:8: in upvalue 'roll'", Dice);
            return "Lua error: Dice.app/Contents/Lua/main.lua:3: no luck";
        };
        Assert.Equal("Lua error: Dice.app/Contents/Lua/main.lua:3: no luck", await Run());
        var lines = await Printed(2);
        Assert.Equal([("Lua error: no luck", new FilePlace("App/Lua/main.lua", 3)), ("Lua error: out of luck", new FilePlace("App/Lua/roll.lua", 8))],
            lines.Select(line => (line.Words, line.Place!)));
    }

    [Fact]
    public async Task Printing_without_end_keeps_the_last_of_it()
    {
        await Run();
        for (var line = 1; line <= 1500; line++)
        {
            rhodium.Print($"line {line}", Dice);
            if (line % 100 == 0)
                await Task.Delay(5, Stop);
        }

        for (var tries = 0; tries < 500 && runner.Output!.Lines is not [.., { Words: "line 1500" }]; tries++)
        {
            runner.Output.TakeIn();
            await Task.Delay(5, Stop);
        }

        Assert.Equal((RunOutput.Most, "line 1500"), (runner.Output!.Lines.Count, runner.Output.Lines[^1].Words));
    }

    [Fact]
    public async Task A_locked_screen_refuses_and_the_connection_carries_on()
    {
        await Run();
        rhodium.Refusal = "the screen is locked";
        var problem = await Assert.ThrowsAsync<RhodiumException>(Run);
        Assert.Equal("Rhodium refused: the screen is locked.", problem.Message);
        rhodium.Refusal = null;
        Assert.Null(await Run());
        Assert.Single(codes);
    }

    [Fact]
    public async Task A_connection_that_breaks_is_said_once_and_the_next_run_makes_another()
    {
        await Run();
        TaskCompletionSource<string> ended = new();
        runner.Ended += ended.SetResult;
        rhodium.Drop();
        Assert.Equal("The connection to Rhodium ended.", await ended.Task.WaitAsync(TimeSpan.FromSeconds(5), Stop));
        Assert.Null(await Run());
        Assert.Single(codes);
    }

    [Fact]
    public async Task One_that_restarted_is_paired_with_again()
    {
        await Run();
        runner.Close();
        rhodium.Access.Forget(rhodium.Access.Computers[0]);
        Assert.Null(await Run());
        Assert.Equal(2, codes.Count);
    }

    [Theory]
    [InlineData("SSH-2.0-OpenSSH_9.9\n", "What answered at this computer, port {0}, isn't a Rhodium that Roundhouse knows.")]
    [InlineData("error closing two are connected\n", "Rhodium ended the connection: two are connected.")]
    [InlineData("", "Rhodium didn't answer at this computer, port {0}. Its desktop has to be showing, with vdb on.")]
    public async Task Whatever_else_answers_is_said(string answer, string said)
    {
        using TcpListener other = new(IPAddress.Loopback, 0);
        other.Start();
        var port = ((IPEndPoint)other.LocalEndpoint).Port;
        using AppRunner elsewhere = new(new RhodiumPlace("127.0.0.1", port, keys));
        var running = elsewhere.RunAsync(project, Agree, Stop);
        using (var client = await other.AcceptTcpClientAsync(Stop))
        {
            var stream = client.GetStream();
            _ = await stream.ReadAsync(new byte[512], Stop);
            await stream.WriteAsync(System.Text.Encoding.UTF8.GetBytes(answer), Stop);
        }

        Assert.Equal(string.Format(null, said, port), (await Assert.ThrowsAsync<RhodiumException>(() => running)).Message);
    }

    [Fact]
    public async Task A_key_that_is_damaged_is_left_as_it_is()
    {
        var file = folder.Write("vdb/key", "nonsense\n");
        var problem = await Assert.ThrowsAsync<RhodiumException>(Run);
        Assert.Equal($"{file} doesn't hold a key.", problem.Message);
        Assert.Equal("nonsense\n", File.ReadAllText(file));
    }

    [Fact]
    public async Task Stopping_part_way_leaves_what_was_there()
    {
        await Run();
        File.WriteAllBytes(Path.Combine(project.AppFolder, "Resources", "big.bin"), new byte[8 * 1024 * 1024]);
        using CancellationTokenSource stop = new();
        runner.Changed += () =>
        {
            if (runner.Step == RunStep.Sending)
                stop.Cancel();
        };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => runner.RunAsync(project, Agree, stop.Token));
        Assert.False(File.Exists($"{rhodium.AppsFolder}/Dice.app/Contents/Resources/big.bin"));
        Assert.True(File.Exists($"{rhodium.AppsFolder}/Dice.app/Contents/Info.xml"));
    }
}
