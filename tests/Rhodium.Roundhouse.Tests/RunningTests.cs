using Avalonia.Input;
using Avalonia.Threading;
using Rhodium.Roundhouse;
using Rhodium.Roundhouse.Projects;
using Rhodium.Tests.Running;
using static Rhodium.Tests.Bench;

namespace Rhodium.Tests;

/// <summary>Running a project from the window, with Rhodium's own side of vdb at the other end.</summary>
public sealed class RunningTests : IDisposable
{
    private const string Dice = "dev.example.dice";

    private readonly Folder folder = new();
    private readonly ListeningRhodium rhodium = new();
    private string root = "";

    public void Dispose()
    {
        rhodium.Dispose();
        folder.Dispose();
    }

    [Fact]
    public Task The_first_run_asks_about_the_code_and_goes_on_by_itself() => With(async window =>
    {
        rhodium.Trusts = null;
        var running = window.RunAsync();
        Assert.Equal(("Stop", true, false), (Says(window.Run), window.Run.IsEnabled, window.Test.IsEnabled));
        await Until(() => window.Pairing is not null && rhodium.Access.Pairing is not null);
        var code = rhodium.Access.Pairing!.Code;
        Assert.Equal($"Does Rhodium show {code}? If it shows another code, something may be in between.", window.Pairing!.Says);
        Assert.True(window.Pairing.Keep.IsFocused);

        Click(window.Pairing.Pair);
        Assert.Equal($"Waiting for Trust on Rhodium This computer's code is {code}.", window.Pairing.Says);
        rhodium.Trusts = true;
        await Until(() => running.IsCompleted);
        Assert.Null(window.Pairing);
        Assert.Equal(("Dice opened on Rhodium", "Run", false), (window.Status, Says(window.Run), window.Results.IsVisible));

        // An agent changes a file that isn't open.
        File.AppendAllText(Path.Combine(root, "App", "Lua", "main.lua"), "\n");
        window.LookOutside();
        Assert.Equal("Dice opened on Rhodium, before the last change", window.Status);
    });

    [Theory]
    [InlineData(Key.Enter)]
    [InlineData(Key.Escape)]
    public Task Not_looking_at_the_code_doesnt_pair(Key key) => With(async window =>
    {
        rhodium.Trusts = null;
        var running = window.RunAsync();
        await Until(() => window.Pairing is not null);
        Press(window.Pairing!, key);
        await Until(() => running.IsCompleted);
        Assert.Equal(("Dice wasn't sent.", "Run"), (window.Status, Says(window.Run)));
        Assert.Empty(rhodium.Launched);
        Assert.Empty(rhodium.Access.Computers);
    });

    [Fact]
    public Task Cancelling_while_waiting_for_Trust_ends_it() => With(async window =>
    {
        rhodium.Trusts = null;
        var running = window.RunAsync();
        await Until(() => window.Pairing is not null);
        Click(window.Pairing!.Pair);
        Press(window.Pairing, Key.Escape);
        await Until(() => running.IsCompleted);
        Assert.Equal("Dice wasn't sent.", window.Status);
        Assert.Empty(rhodium.Access.Computers);
    });

    [Fact]
    public Task What_it_prints_opens_under_the_file_and_stays_closed_once_closed() => With(async window =>
    {
        await RunNow(window);
        Assert.False(window.Results.IsVisible);
        rhodium.Print("six", Dice);
        await Until(() => window.Results.IsVisible);
        Assert.Equal(("Dice opened on Rhodium", "", "six"), (window.Results.Heading, window.Status, window.Results.Lines[0].Words));

        window.Results.TakeKeyboard();
        Press(window, Key.Escape);
        rhodium.Print("nine", Dice);
        await Until(() => window.Results.Lines.Count == 2);
        Assert.False(window.Results.IsVisible);
        Assert.Equal("Dice opened on Rhodium", window.Status);

        rhodium.Opens = _ =>
        {
            rhodium.PrintNow("twelve", Dice);
            return null;
        };
        await RunNow(window);
        Assert.True(window.Results.IsVisible);
        Assert.Equal(["twelve"], window.Results.Lines.Select(line => line.Words));
    });

    [Fact]
    public Task An_error_goes_to_its_line_until_something_changes() => With(async window =>
    {
        File.WriteAllText(Path.Combine(root, "App", "Lua", "main.lua"), "local six = 6\nerror('no luck')\n");
        window.LookOutside();
        rhodium.Opens = _ =>
        {
            rhodium.PrintNow("Lua error: Dice.app/Contents/Lua/main.lua:2: no luck", Dice);
            return "Lua error: Dice.app/Contents/Lua/main.lua:2: no luck";
        };
        await RunNow(window);
        Assert.Equal(("Dice didn't open on Rhodium", "Lua error: no luck"), (window.Results.Heading, Assert.Single(window.Results.Lines).Words));
        window.Results.TakeKeyboard();
        Press(window, Key.Down);
        Assert.Equal(("main.lua", 2), (window.Current.File.Name, window.Text.Editor.TextArea.Caret.Line));
        Assert.Equal([2], window.Text.Flagged);

        window.Text.Editor.TextArea.Focus();
        Type(window, " ");
        Assert.Empty(window.Text.Flagged);
        Assert.Equal("Dice didn't open on Rhodium, before the last change", window.Results.Heading);
    });

    [Fact]
    public Task Whichever_of_testing_and_running_was_last_has_the_results() => With(async window =>
    {
        File.WriteAllText(Path.Combine(root, "Tests", "opening.lua"), "test.case(\"Counts\", function() test.equal(1, 2) end)\n");
        rhodium.Opens = _ =>
        {
            rhodium.PrintNow("six", Dice);
            return null;
        };
        await RunNow(window);
        await window.TestAsync();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("0 passed, 1 failed", window.Results.Heading);
        rhodium.Print("nine", Dice);
        await Task.Delay(50, TestContext.Current.CancellationToken);
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("0 passed, 1 failed", window.Results.Heading);

        await RunNow(window);
        Assert.Equal("Dice opened on Rhodium", window.Results.Heading);
        Assert.Empty(window.Text.Flagged);
    });

    [Fact]
    public Task Closing_the_project_lets_Rhodium_go() => With(async window =>
    {
        await RunNow(window);
        Assert.Single(rhodium.Access.Connected);
        window.Close();
        await Until(() => rhodium.Access.Connected.Count == 0);
    });

    [Fact]
    public Task Nothing_listening_is_said_and_can_be_tried_again() => OnWindows.Run(async () =>
    {
        root = new ProjectDraft("Dice", StartsWith.Window, "", folder.Path, ProjectDraft.FirstIdentifierStart).Make();
        Bench bench = new(folder);
        try
        {
            var window = await bench.OpenAsync(root);
            await RunNow(window);
            Assert.Equal("Rhodium didn't answer at this computer, port 1. Its desktop has to be showing, with vdb on.", window.Status);
            Assert.True(window.Run.IsEnabled);
        }
        finally
        {
            bench.Close();
        }
    });

    private static string Says(Avalonia.Controls.Button key) => ((Avalonia.Controls.TextBlock)key.Content!).Text ?? "";

    private static async Task RunNow(MainWindow window)
    {
        var running = window.RunAsync();
        await Until(() => running.IsCompleted || window.Pairing is not null);
        if (window.Pairing is { } asks)
            Click(asks.Pair);
        await Until(() => running.IsCompleted);
    }

    // What comes from the connection goes through the window's own queue, which only moves when it's asked to here.
    private static async Task Until(Func<bool> isSo)
    {
        for (var tries = 0; tries < 1000; tries++)
        {
            Dispatcher.UIThread.RunJobs();
            if (isSo())
                return;
            await Task.Delay(5, TestContext.Current.CancellationToken);
        }

        Assert.Fail("It never came.");
    }

    private Task With(Func<MainWindow, Task> check) => OnWindows.Run(async () =>
    {
        root = new ProjectDraft("Dice", StartsWith.Window, "", folder.Path, ProjectDraft.FirstIdentifierStart).Make();
        Bench bench = new(folder, port: rhodium.Port);
        try
        {
            await check(await bench.OpenAsync(root));
        }
        finally
        {
            bench.Close();
        }
    });
}
