using Avalonia.Threading;
using Rhodium.Airo.Projects;
using Rhodium.Roundhouse.Logging;
using Rhodium.Roundhouse.Look;
using Rhodium.Roundhouse.Panes;
using Rhodium.Roundhouse.Projects;
using Rhodium.Roundhouse.Testing;

namespace Rhodium.Roundhouse;

/// <summary>Testing the project, and showing what came of it.</summary>
public sealed partial class MainWindow
{
    private TestRun? tests;
    private bool isTesting;

    // What was tested, and whether it has been changed since.
    private ProjectStamp? tested;
    private bool isTestedOld;

    internal ResultsPane Results { get; } = new();

    internal Avalonia.Controls.Button Test { get; }

    internal string TestSays => ((StrongText)Test.Content!).Text ?? "";

    /// <summary>Whether the app can be tested: there's a project, and nothing that's open has a mistake in it.</summary>
    private bool CanTest => project.Project is not null && project.Trouble is null;

    /// <summary>Runs the project's tests, or stops them.</summary>
    internal async Task TestAsync()
    {
        if (isTesting)
        {
            StopTesting();
            Refresh();
            return;
        }

        FinishFields();
        Save();
        if (!CanTest || project.Project is not { } app || project.Documents.Any(document => !document.File.IsSaved))
            return;
        (notice, refusal) = (null, null);
        if (!project.Files.Any(file => file.Folder == "Tests" && file.Name.EndsWith(".lua", StringComparison.OrdinalIgnoreCase)))
        {
            Refuse(Words.With("noTests", project.Name));
            return;
        }

        (isTesting, isTestedOld, tested) = (true, false, ProjectStamp.Of(app));
        var log = RoundhouseLog.For("Tests");
        var run = tests = TestRun.Start(app, Program.Version, line => log.Info("{Line}", line), () => Dispatcher.UIThread.Post(RefreshResults));
        Refresh();
        string? problem = null;
        try
        {
            await run.Finished;
        }
        catch (Exception exception) when (exception is ProjectException or IOException or UnauthorizedAccessException)
        {
            log.Warn(exception, "The tests couldn't be run.");
            problem = Words.With("testsNotRun", exception.Message.TrimEnd('.'));
        }
        catch (Exception exception)
        {
            // It's Rhodium's own code that runs here, and a fault in it mustn't leave Roundhouse testing for good.
            log.Error(exception, "The tests stopped.");
            problem = Words.With("wentWrong", exception.Message);
        }

        // Another may have been started, or another project opened.
        if (run != tests || run.IsStopped)
            return;
        isTesting = false;
        if (problem is not null)
        {
            tests = null;
            Refuse(problem);
        }

        Results.IsVisible = tests?.Summary.Failed > 0;
        Refresh();
    }

    private void StopTesting()
    {
        tests?.Stop();
        isTesting = false;
        Results.IsVisible = false;
    }

    private void ForgetTests()
    {
        StopTesting();
        (tests, tested) = (null, null);
    }

    private void CloseResults()
    {
        var hadKeyboard = Results.IsKeyboardFocusWithin;
        Results.IsVisible = false;
        if (hadKeyboard)
            Text.Editor.TextArea.Focus();
        RefreshResults();
    }

    // An agent may have changed a file that isn't open here.
    private bool LookAtTested()
    {
        if (tests is null || isTestedOld || project.Project is not { } app || ProjectStamp.Of(app) is not { } now || now.Equals(tested))
            return false;
        isTestedOld = true;
        return true;
    }

    /// <summary>Goes to where a line of the results is from. The list keeps the keyboard.</summary>
    private void ShowPlace(ResultLine line)
    {
        if (line.Place is not { } place || project.Project is not { } app)
            return;
        if (!TurnTo(Path.Combine(app.Root, place.File.Replace('/', Path.DirectorySeparatorChar))))
            return;
        var document = Text.Editor.Document;
        var offset = document.GetLineByNumber(Math.Clamp(place.Line, 1, document.LineCount)).Offset;
        if (Current.Mistake is null)
            Current.ChooseAt(offset);
        Text.GoTo(offset);
        Reveal();
    }

    private void RefreshResults()
    {
        Test.IsEnabled = isTesting || CanTest;
        Keys.Say(Test, isTesting ? Words.Of("stop") : Words.Of("test"));
        if (Results.IsVisible && tests is not null)
        {
            // While they run again, what failed the last time is still there to read.
            Results.Show(TestWords(), isTesting ? Results.Lines : tests.Summary.Failures);
        }

        Text.Flag(isTestedOld || isTesting || tests is null ? [] : tests.Summary.Failures.Select(failure => failure.Place).OfType<FilePlace>()
            .Where(place => project.CurrentFile?.Path == place.File).Select(place => place.Line));
        RefreshStatus();
        menu.Refresh();
    }

    // Nothing, while there's nothing to say.
    private string TestWords()
    {
        if (tests is null)
            return "";
        var summary = tests.Summary;
        if (isTesting)
            return summary.Passed == 0 ? Words.Of("testing") : Words.With("testingPassed", $"{summary.Passed}");
        if (tests.IsStopped)
            return Words.Of("testsStopped");
        var words = summary.Failed == 0 ? Words.With("testsPassed", $"{summary.Passed}") : Words.With("testsFailed", $"{summary.Passed}", $"{summary.Failed}");
        return isTestedOld ? Words.With("beforeChange", words) : words;
    }
}
