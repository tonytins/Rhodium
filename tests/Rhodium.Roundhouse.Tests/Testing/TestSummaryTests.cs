using Rhodium.Airo.Testing;
using Rhodium.Roundhouse.Projects;
using Rhodium.Roundhouse.Testing;

namespace Rhodium.Tests.Testing;

public sealed class TestSummaryTests
{
    private const string Check = "Tests/rolls.lua:12: expected \"2\", got \"1\"";

    [Theory]
    [InlineData(Check, "Expected \"2\", got \"1\"", "Tests/rolls.lua", 12)]
    [InlineData("the app failed: Lua error: App/Lua/main.lua:118: broken", "The app failed: broken", "App/Lua/main.lua", 118)]
    [InlineData("the app didn't open: Lua error: App/Lua/my rolls.lua:1: no stack traceback: \tApp/Lua/main.lua:3: in main chunk open: Dice didn't open.",
        "The app didn't open: no", "App/Lua/my rolls.lua", 1)]
    [InlineData("the app didn't open: Lua error: main.uix, line 5: It's wrong. stack traceback: \t[C]: in field 'open' \tApp/Lua/main.lua:3: in main chunk",
        "The app didn't open: It's wrong.", "App/Resources/main.uix", 5)]
    [InlineData("the app didn't open: Lua error: there's no a.uix. stack traceback: \t[C]: in field 'open' \tApp/Lua/main.lua:3: in main chunk",
        "The app didn't open: there's no a.uix.", "App/Lua/main.lua", 3)]
    [InlineData("Tests/rolls.lua:4: app:text: there's nothing called \"x\"", "app:text: there's nothing called \"x\"", "Tests/rolls.lua", 4)]
    [InlineData("it took longer than 30 seconds", "It took longer than 30 seconds", "Tests/rolls.lua", 1)]
    public void A_failure_says_why_and_where(string failure, string words, string file, int line)
    {
        CaseResult[] results = [Pass("Rolls"), new("Tests/rolls.lua", "Counts", failure)];
        Assert.Equal([new ResultLine("Counts", words, new FilePlace(file, line))], TestSummary.Of(results, results, isFinished: true).Failures);
    }

    [Fact]
    public void A_test_counts_once_and_a_failure_in_one_shell_says_which()
    {
        var summary = TestSummary.Of([Pass("One"), Fail("Two"), Pass("Three")], [Pass("One"), Fail("Two"), Fail("Three")], isFinished: true);

        Assert.Equal((1, 2), (summary.Passed, summary.Failed));
        Assert.Equal(["Two", "Three, in Taskbar"], summary.Failures.Select(failure => failure.Heading));
    }

    [Fact]
    public void A_test_that_fails_differently_is_said_for_each_shell()
    {
        var summary = TestSummary.Of([Pass("One"), Fail("Two")], [Pass("One"), new("Tests/rolls.lua", "Two", "something else")], isFinished: true);

        Assert.Equal(1, summary.Failed);
        Assert.Equal(["Two, in Dock", "Two, in Taskbar"], summary.Failures.Select(failure => failure.Heading));
    }

    [Fact]
    public void What_every_test_shares_is_said_once()
    {
        CaseResult[] all = [Fail("One"), Fail("Two"), Fail("Three")];
        var summary = TestSummary.Of(all, all, isFinished: true);

        Assert.Equal((0, 3), (summary.Passed, summary.Failed));
        Assert.Equal("All 3 tests", Assert.Single(summary.Failures).Heading);
        Assert.Equal("One", Assert.Single(TestSummary.Of([Fail("One")], [Fail("One")], isFinished: true).Failures).Heading);
        Assert.Equal(2, TestSummary.Of([.. all[..2], Pass("Three")], [.. all[..2], Pass("Three")], isFinished: true).Failures.Count);
    }

    [Fact]
    public void Until_its_finished_only_what_both_have_got_to_counts()
    {
        CaseResult[] ahead = [Pass("One"), Pass("Two")];
        Assert.Equal(1, TestSummary.Of(ahead, [Pass("One")], isFinished: false).Passed);
        Assert.Equal(2, TestSummary.Of(ahead, [Pass("One")], isFinished: true).Passed);
    }

    [Fact]
    public void Tests_with_the_same_name_are_still_two()
    {
        CaseResult[] results = [Pass("Same"), Fail("Same")];
        var summary = TestSummary.Of(results, results, isFinished: true);
        Assert.Equal((1, 1), (summary.Passed, summary.Failed));
    }

    [Fact]
    public void A_file_that_couldnt_run_goes_by_its_name()
    {
        CaseResult[] results = [Pass("One"), new("Tests/odd.lua", null, "there's no test.case in it")];
        Assert.Equal(new ResultLine("odd.lua", "There's no test.case in it", new FilePlace("Tests/odd.lua", 1)),
            Assert.Single(TestSummary.Of(results, results, isFinished: true).Failures));
    }

    private static CaseResult Pass(string name) => new("Tests/rolls.lua", name, null);

    private static CaseResult Fail(string name) => new("Tests/rolls.lua", name, Check);
}
