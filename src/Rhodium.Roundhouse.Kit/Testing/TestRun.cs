using Rhodium.Airo;
using Rhodium.Airo.Projects;
using Rhodium.Airo.Testing;
using Rhodium.Desktop.Shells;
using Rhodium.Shell;

namespace Rhodium.Roundhouse.Testing;

/// <summary>
/// Runs a project's tests in both shells at once, on threads of their own. They run on a copy, so the files can be worked on meanwhile.
/// </summary>
public sealed class TestRun
{
    private readonly object gate = new();
    private readonly AppProject project;
    private readonly SystemVersion version;
    private readonly Action<string> print;
    private readonly Action changed;
    private readonly List<CaseResult> dock = [];
    private readonly List<CaseResult> taskbar = [];
    private volatile bool isStopped;

    private TestRun(AppProject project, SystemVersion version, Action<string> print, Action changed)
    {
        (this.project, this.version, this.print, this.changed) = (project, version, print, changed);
        Finished = Task.Run(RunAsync);
    }

    /// <summary>Ends when every test has run, or once it's been stopped. What went wrong with the computer, such as a full disk, comes out of it.</summary>
    public Task Finished { get; }

    /// <summary>Whether someone stopped it, so not every test has run.</summary>
    public bool IsStopped => isStopped;

    /// <summary>What there is to say so far.</summary>
    public TestSummary Summary { get; private set; } = TestSummary.None;

    /// <summary>Starts running them.</summary>
    /// <param name="print">Hears what the tests print. It's called on any thread.</param>
    /// <param name="changed">Hears that <see cref="Summary"/> has more in it. It's called on any thread.</param>
    public static TestRun Start(AppProject project, SystemVersion version, Action<string> print, Action changed)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(print);
        ArgumentNullException.ThrowIfNull(changed);
        return new TestRun(project, version, print, changed);
    }

    /// <summary>Ends it after the tests it's on.</summary>
    public void Stop() => isStopped = true;

    private async Task RunAsync()
    {
        using ScratchFolder scratch = new();
        var copy = project.CopyTo(scratch.Path);

        // Both have to end before the copy goes, whatever happens to either.
        await Task.WhenAll(Task.Run(() => Run(copy, ShellKind.Dock, dock)), Task.Run(() => Run(copy, ShellKind.Taskbar, taskbar)));
        Update(() => { }, isFinished: true);
    }

    private void Run(AppProject copy, ShellKind shell, List<CaseResult> results)
    {
        ProjectTests tests = new(copy, version, new Printed(print)) { Shell = shell };
        foreach (var result in tests.Run())
        {
            if (isStopped)
                return;
            Update(() => results.Add(result), isFinished: false);
        }
    }

    private void Update(Action change, bool isFinished)
    {
        lock (gate)
        {
            change();
            Summary = TestSummary.Of(dock, taskbar, isFinished && !isStopped);
        }

        changed();
    }

    private sealed class Printed(Action<string> print) : IShellOutput
    {
        public void WriteLine(string text) => print(text);

        public void Clear()
        {
        }
    }
}
