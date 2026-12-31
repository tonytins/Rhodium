using Rhodium.Airo.Testing;

namespace Rhodium.Roundhouse.Testing;

/// <summary>What both shells made of a project's tests. A test counts once, and passes when it passes in both.</summary>
/// <param name="Failures">What failed, said as few times as it can be.</param>
public sealed record TestSummary(int Passed, int Failed, IReadOnlyList<ResultLine> Failures)
{
    public static TestSummary None { get; } = new(0, 0, []);

    /// <param name="isFinished">Whether there's no more to come. Until then, a test only one of them has got to doesn't count.</param>
    public static TestSummary Of(IReadOnlyList<CaseResult> dock, IReadOnlyList<CaseResult> taskbar, bool isFinished)
    {
        ArgumentNullException.ThrowIfNull(dock);
        ArgumentNullException.ThrowIfNull(taskbar);
        var inDock = Numbered(dock);
        var inTaskbar = Numbered(taskbar);
        var (passed, failed) = (0, 0);
        List<ResultLine> failures = [];
        foreach (var test in inDock.Keys.Concat(inTaskbar.Keys.Where(key => !inDock.ContainsKey(key))))
        {
            var (one, other) = (inDock.GetValueOrDefault(test), inTaskbar.GetValueOrDefault(test));
            if (!isFinished && (one is null || other is null))
                continue;
            if (one?.Failure is null && other?.Failure is null)
            {
                passed++;
                continue;
            }

            failed++;
            var name = test.Name ?? test.File[(test.File.LastIndexOf('/') + 1)..];
            if (one?.Failure == other?.Failure)
            {
                failures.Add(ResultLine.Of(name, test.File, one!.Failure!));
                continue;
            }

            if (one?.Failure is { } first)
                failures.Add(ResultLine.Of(Words.With("inDock", name), test.File, first));
            if (other?.Failure is { } second)
                failures.Add(ResultLine.Of(Words.With("inTaskbar", name), test.File, second));
        }

        return new TestSummary(passed, failed, IsOneReason(passed, failures) ? [failures[0] with { Heading = Words.With("allTests", $"{failures.Count}") }] : failures);
    }

    // The same place as well, so two tests that check the same thing are still two.
    private static bool IsOneReason(int passed, List<ResultLine> failures) =>
        passed == 0 && failures.Count > 1 && failures.TrueForAll(failure => (failure.Words, failure.Place) == (failures[0].Words, failures[0].Place));

    // Two tests in a file can have the same name.
    private static Dictionary<(string File, string? Name, int Nth), CaseResult> Numbered(IReadOnlyList<CaseResult> results)
    {
        Dictionary<(string, string?, int), CaseResult> numbered = [];
        foreach (var result in results)
        {
            var nth = 0;
            while (!numbered.TryAdd((result.File, result.Name, nth), result))
                nth++;
        }

        return numbered;
    }
}
