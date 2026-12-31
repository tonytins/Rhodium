using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Rhodium.Roundhouse;
using Rhodium.Roundhouse.Projects;
using static Rhodium.Tests.Bench;

namespace Rhodium.Tests;

/// <summary>Testing a project from the window. The tests are really run, by airo.</summary>
public sealed class TestingTests : IDisposable
{
    private const string Passes = "test.case(\"Opens\", function(app) test.equal(app:title(), \"Dice\") end)\n";
    private const string Fails = Passes + "test.case(\"Counts\", function(app)\n  test.equal(1, 2)\nend)\n";

    private readonly Folder folder = new();
    private string root = "";

    public void Dispose() => folder.Dispose();

    [Fact]
    public Task Passing_is_one_line_and_says_when_its_out_of_date() => With(async window =>
    {
        var testing = window.TestAsync();
        Assert.Equal("Testing", window.Status);
        Assert.Equal(("Stop", true), (window.TestSays, window.Test.IsEnabled));
        await Finish(testing);
        Assert.Equal(("1 passed", "Test", false), (window.Status, window.TestSays, window.Results.IsVisible));

        // Something else changes a file that isn't open.
        File.WriteAllText(PathOf("Tests/opening.lua"), Passes + "\n");
        window.LookOutside();
        Assert.Equal("1 passed, before the last change", window.Status);
    });

    [Fact]
    public Task Failing_lists_what_failed_and_goes_there() => With(async window =>
    {
        File.WriteAllText(PathOf("Tests/opening.lua"), Fails);
        await Finish(window.TestAsync());
        Assert.Equal((true, "1 passed, 1 failed", ""), (window.Results.IsVisible, window.Results.Heading, window.Status));
        Assert.Equal("main.uix", window.Current.File.Name);

        window.Results.TakeKeyboard();
        Press(window, Key.Down);
        Assert.Equal("opening.lua", window.Current.File.Name);
        Assert.Equal(3, window.Text.Editor.TextArea.Caret.Line);
        Assert.Equal([3], window.Text.Flagged);
        Assert.True(window.Results.IsKeyboardFocusWithin);

        Press(window, Key.Enter);
        Assert.True(window.Text.Editor.TextArea.IsKeyboardFocusWithin);
        Type(window, " ");
        Assert.Empty(window.Text.Flagged);
        Assert.Equal("1 passed, 1 failed, before the last change", window.Results.Heading);

        window.Results.TakeKeyboard();
        Press(window, Key.Escape);
        Assert.False(window.Results.IsVisible);
        Assert.True(window.Text.Editor.TextArea.IsKeyboardFocusWithin);
        Assert.Equal("1 passed, 1 failed, before the last change", window.Status);
    });

    [Fact]
    public Task A_line_far_down_a_file_that_wasnt_open_is_scrolled_to() => With(async window =>
    {
        File.WriteAllText(PathOf("Tests/opening.lua"), Passes + string.Concat(Enumerable.Repeat("-- more\n", 300)) + "test.case(\"Counts\", function() test.equal(1, 2) end)\n");
        await Finish(window.TestAsync());
        window.Results.TakeKeyboard();
        Press(window, Key.Down);
        var view = window.Text.Editor.TextArea.TextView;
        view.EnsureVisualLines();
        Assert.Contains(view.VisualLines, line => line.FirstDocumentLine.LineNumber == 302);
    });

    [Fact]
    public Task What_was_typed_is_saved_and_tested() => With(async window =>
    {
        window.TurnTo(PathOf("App/Lua/main.lua"));
        window.Text.Editor.TextArea.Focus();
        Type(window, "error(\"broken\") ");
        await Finish(window.TestAsync());
        var failure = Assert.Single(window.Results.Lines);
        Assert.Equal(("The app didn't open: broken", new FilePlace("App/Lua/main.lua", 1)), (failure.Words, failure.Place));
        Assert.Equal([1], window.Text.Flagged);

        Press(window, Key.Z, KeyModifiers.Control);
        await Finish(window.TestAsync());
        Assert.False(window.Results.IsVisible);
        Assert.Equal("1 passed", window.Status);
    });

    [Fact]
    public Task Stopping_ends_it() => With(async window =>
    {
        File.WriteAllText(PathOf("Tests/opening.lua"), string.Concat(Enumerable.Repeat(Passes, 200)));
        var testing = window.TestAsync();
        Assert.False(window.Commands.Find("Test").CanRun);
        window.Commands.Find("Stop").Run();
        Assert.Equal(("Tests stopped", "Test"), (window.Status, window.TestSays));
        await Finish(testing);
        Assert.Equal("Tests stopped", window.Status);
    });

    [Fact]
    public Task A_mistake_or_no_tests_leave_nothing_to_run() => With(async window =>
    {
        window.TurnTo(PathOf("App/Lua/main.lua"));
        window.Text.Editor.TextArea.Focus();
        Type(window, "if ");
        Assert.False(window.Test.IsEnabled);
        Press(window, Key.Z, KeyModifiers.Control);
        Assert.True(window.Test.IsEnabled);

        File.Delete(PathOf("Tests/opening.lua"));
        window.LookOutside();
        await Finish(window.TestAsync());
        Assert.Equal("Dice has no tests.", window.Status);
    });

    [Fact]
    public Task An_interface_by_itself_has_nothing_to_test() => OnWindows.Run(async () =>
    {
        Bench bench = new(folder);
        try
        {
            var window = await bench.OpenAsync(folder.Write("alone.uix", "<Interface><Window/></Interface>"));
            Assert.False(window.Test.IsEnabled);
        }
        finally
        {
            bench.Close();
        }
    });

    private string PathOf(string file) => Path.Combine(root, file);

    // What the run says goes through the window's own queue, which only moves when it's asked to here.
    private static async Task Finish(Task running)
    {
        await running;
        Dispatcher.UIThread.RunJobs();
    }

    private Task With(Func<MainWindow, Task> check) => OnWindows.Run(async () =>
    {
        root = new ProjectDraft("Dice", StartsWith.Window, "", folder.Path, ProjectDraft.FirstIdentifierStart).Make();
        File.WriteAllText(PathOf("Tests/opening.lua"), Passes);
        Bench bench = new(folder);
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
