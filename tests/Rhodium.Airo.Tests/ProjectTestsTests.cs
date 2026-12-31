using System.Text.RegularExpressions;

namespace Rhodium.Tests;

/// <summary>What a project's tests can do with its app, and what makes a case fail.</summary>
/// <remarks>It runs by itself, since one test looks at what this process left behind.</remarks>
[TestClass(DisableParallelization = true)]
public sealed partial class ProjectTestsTests : IDisposable
{
    private readonly SampleProject sample = new();

    public void Dispose() => sample.Dispose();

    [Theory]
    [InlineData("app:press('go') test.equal(app:text('said'), 'Went') test.expect(app:checked('go'))")]
    [InlineData("app:key('g') test.equal(app:text('said'), 'Went')")]
    [InlineData("app:key('Tab') app:key('Space') test.equal(app:text('said'), 'Went')")]
    [InlineData("app:key('Ctrl+W') test.equal(app:windows(), 0) test.expect(not app:has('go'))")]
    [InlineData("app:press('new') test.equal(app:windows(), 2) test.equal(app:title(), 'Another')")]
    [InlineData("app:press('deep') test.equal(app:text('said'), 'Deep')")]
    [InlineData("test.expect(app:disabled('off') and not app:disabled('go') and not app:disabled('deep'))")]
    [InlineData("test.expect(app:has('go') and app:has('deep') and not app:has('stop'))")]
    [InlineData("test.equal(app:title(), 'A Sample') test.equal(#app:printed(), 0)")]
    [InlineData("app:write('/mnt/user/notes/a.txt', 'Café') test.equal(app:read('/mnt/user/notes/a.txt'), 'Café')")]
    [InlineData("test.equal(app:read('/mnt/user/a.txt'), nil)")]
    [InlineData("app:write('/mnt/user/a.txt', 'milk') test.equal(app:command('cat a.txt')[1], 'milk')")]
    [InlineData("app:command('shutdown') test.equal(app:printed()[1], 'airo has no machine to stop.')")]
    public void ACasePasses(string body) => Assert.Null(sample.RunCase(body));

    [Theory]
    [InlineData("test.equal(app:text('said'), 'Went')", "expected \"Went\", got \"Nothing\"")]
    [InlineData("test.equal(1, 2, 'sum')", "sum: expected 2, got 1")]
    [InlineData("test.expect(nil)", "expected something true, got nil")]
    [InlineData("app:press('stop')", "app:press: there's nothing called \"stop\" in A Sample")]
    [InlineData("app:press('said')", "app:press: \"said\" isn't a button, a checkbox, or a menu item")]
    [InlineData("app:press('off')", "app:press: \"off\" is disabled")]
    [InlineData("app:press('extras')", "app:press: \"extras\" is a menu, not something in one")]
    [InlineData("app:press('under')", "app:press: \"under\" is behind \"over\"")]
    [InlineData("app:press('outside')", "app:press: \"outside\" is where it can't be clicked")]
    [InlineData("app:key('Ctrl+W') app:press('go')", "app:press: no window is open")]
    [InlineData("app:key('Ctrl+Nope')", "app:key: \"Ctrl+Nope\" isn't a key, such as 7, Enter, or Ctrl+W")]
    [InlineData("app:read('a.txt')", "app:read: \"a.txt\" isn't a full path, such as /mnt/user/notes.txt")]
    [InlineData("app.press('go')", "use app:press(...), with a colon")]
    public void ACaseFailsAtItsOwnLine(string body, string why) =>
        Assert.Equal($"Tests/a.lua:1: {why}", sample.RunCase(body));

    private static SampleProject WithControls()
    {
        SampleProject project = new("""
            local window = foundation.ui.open("main.uix")
            for _, name in ipairs({ "find", "field", "pages", "canvas" }) do
              window:on(name, function(event)
                window:setText("said", event.kind .. " " .. tostring(event.text or event.index or event.x))
              end)
            end
            """);
        project.Write("App/Resources/main.uix", """
            <Interface>
              <Window width="300" height="200"/>
              <Toolbar><TextField name="find"/></Toolbar>
              <Text name="said" x="10" y="180" width="280"/>
              <List name="pages" x="0" y="0" width="100" height="40"><Item text="One" pane="one"/><Item name="two" text="Second" pane="two"/><Item text="Last" pane="three"/></List>
              <Pane name="one"><TextField name="field" x="110" y="0" width="100"/><TextField name="fixed" x="110" y="40" width="100" text="Fixed" readOnly="true"/></Pane>
              <Pane name="two"><Slider name="slider" x="110" y="0" width="100" max="4" step="1"/><Region name="canvas" x="110" y="40" width="52" height="52"/></Pane>
              <Pane name="three"/>
            </Interface>
            """);
        return project;
    }

    [Theory]
    [InlineData("app:fill('field', 'Ada') app:fill('field', 'Bo') test.equal(app:text('field'), 'Bo') app:type('b') test.equal(app:text('field'), 'Bob')")]
    [InlineData("app:fill('find', 'x') app:key('Enter') test.equal(app:text('said'), 'submitted x')")]
    [InlineData("app:choose('pages', 'two') test.equal(app:text('said'), 'chosen 2') test.equal(app:chosen('pages'), 'Second') test.expect(app:has('slider') and not app:has('field'))")]
    [InlineData("app:choose('pages', 'One') app:choose('pages', 'One') test.equal(app:text('said'), '')")]
    [InlineData("app:open('pages', 'Last') test.equal(app:text('said'), 'opened 3')")]
    [InlineData("test.equal(table.concat(app:items('pages'), ' '), 'One Second Last')")]
    [InlineData("app:choose('pages', 'two') app:slide('slider', 3) test.equal(app:value('slider'), 3.0) app:slide('slider', 0) test.equal(app:value('slider'), 0.0)")]
    [InlineData("app:choose('pages', 'two') app:click('canvas', 0, 49) test.equal(app:text('said'), 'released 0')")]
    public void ACaseUsesControls(string body)
    {
        using var project = WithControls();
        Assert.Null(project.RunCase(body));
    }

    [Theory]
    [InlineData("app:fill('fixed', 'x')", "app:fill: \"fixed\" can only be read")]
    [InlineData("app:fill('field', 'a\\nb')", "app:fill: \"field\" has one line")]
    [InlineData("app:fill('said', 'x')", "app:fill: \"said\" isn't a field or an area")]
    [InlineData("app:slide('slider', 1)", "app:slide: \"slider\" isn't in the pane or the tab that's shown")]
    [InlineData("app:choose('pages', 'two') app:slide('slider', 5)", "app:slide: 5 isn't between 0 and 4, which \"slider\" goes from and to")]
    [InlineData("app:choose('pages', 'Third')", "app:choose: there's no \"Third\" in \"pages\"")]
    [InlineData("app:choose('pages', 'two') app:click('canvas', 50, 0)", "app:click: 50, 0 is outside \"canvas\", which is 50 by 50")]
    [InlineData("app:chosen('field')", "app:chosen: \"field\" isn't a list, a grid, a popup, swatches, or tabs")]
    public void AControlRefusesWhatAPersonCouldntDo(string body, string why)
    {
        using var project = WithControls();
        Assert.Equal($"Tests/a.lua:1: {why}", project.RunCase(body));
    }

    [Fact]
    public void AnItemInADisabledMenuCannotBeChosen()
    {
        using SampleProject project = new("""
            local window = foundation.ui.open("main.uix")
            window:setDisabled("extras", true)
            """);

        Assert.Equal("Tests/a.lua:1: app:press: \"deep\" is disabled", project.RunCase("test.expect(app:disabled('deep')) app:press('deep')"));
    }

    [Fact]
    public void AnAlertsButtonsGoByWhatTheySay()
    {
        using SampleProject project = new("""
            local window = foundation.ui.open("main.uix")
            window:on("go", function()
              foundation.ui.alert({ title = "Sure?", text = "Really?", buttons = { "No", "Yes" }, cancel = 1 },
                function(button) window:setText("said", tostring(button)) end)
            end)
            """);

        Assert.Null(project.RunCase("""
            app:press("go")
            test.equal(app:text("heading"), "Sure?")
            test.equal(app:text("message"), "Really?")
            app:press("Yes")
            test.equal(app:text("said"), "2")
            """));
        Assert.EndsWith(
            "there's nothing called \"over\" in the alert that's open, \"Sure?\"",
            project.RunCase("""app:press("go") app:press("over")"""));
    }

    [Fact]
    public void AnAlertsFieldIsFilledInAndItsWordsArentBroken()
    {
        var words = string.Join(' ', Enumerable.Repeat("words", 40));
        using SampleProject project = new($$"""
            local window = foundation.ui.open("main.uix")
            window:on("go", function()
              foundation.ui.alert({ title = "Name", text = "{{words}}", field = "old" }, function(_, text) window:setText("said", text) end)
            end)
            """);

        Assert.Null(project.RunCase($"""
            app:press("go")
            test.equal(app:text("message"), "{words}")
            test.equal(app:text("field"), "old")
            app:fill("field", "new")
            app:press("OK")
            test.equal(app:text("said"), "new")
            """));
    }

    [Fact]
    public void AnAppThatFailsFailsTheCaseThatNeverLooked()
    {
        using SampleProject project = new("""
            local window = foundation.ui.open("main.uix")
            window:on("go", function() error("broken") end)
            """);

        var failure = project.RunCase("app:press('go')");

        Assert.Equal("the app failed: Lua error: App/Lua/main.lua:2: broken", failure);
    }

    [Fact]
    public void AnAppThatCannotOpenSaysWhy()
    {
        using SampleProject project = new("""foundation.ui.open("missing.uix")""");

        var failure = project.RunCase("");

        Assert.StartsWith("the app didn't open: Lua error: ", failure);
        Assert.Contains("missing.uix", failure);
        Assert.Contains("App/Lua/main.lua:1:", failure);
    }

    [Fact]
    public void EachCaseHasASystemOfItsOwn()
    {
        var results = sample.Run("""
            for index = 1, 2 do
              test.case("Case " .. index, function(app)
                test.equal(app:read("/mnt/user/a.txt"), nil)
                app:write("/mnt/user/a.txt", "x")
                app:press("go")
              end)
            end
            """);

        Assert.Equal(["pass Tests/a.lua: Case 1", "pass Tests/a.lua: Case 2"], results.Select(result => result.ToString()));
        Assert.Empty(Directory.GetDirectories(Path.GetTempPath(), $"rhodium-airo-{Environment.ProcessId}-*"));
    }

    [Fact]
    public void AFileThatCannotRunDoesNotStopTheOthers()
    {
        sample.Write("Tests/b.lua", "test.case(");
        sample.Write("Tests/c.lua", "print('hello')");
        var results = sample.Run("test.case('Works', function() end)");

        Assert.Equal(3, results.Length);
        Assert.True(results[0].HasPassed);
        Assert.StartsWith("fail Tests/b.lua: Tests/b.lua:1:", results[1].ToString());
        Assert.Equal("fail Tests/c.lua: there's no test.case in it", results[2].ToString());
        Assert.Equal(["hello"], sample.Printed);
    }

    [Fact]
    public void ACaseThatNeverEndsIsStoppedAndTheNextOneRuns()
    {
        var results = sample.Run(
            "test.case('Stuck', function() while true do end end) test.case('Fine', function() end)", TimeSpan.FromSeconds(0.5));

        Assert.Equal("Stopped after 0.5 seconds.", results[0].Failure);
        Assert.True(results[1].HasPassed);
    }

    [Fact]
    public void WhatTheSystemNoticedIsSaidOnce()
    {
        sample.Write("App/Resources/main.uix", """
            <Interface><Window width="100" height="100"/><Button name="go" x="0" y="0" width="80" text="Go" colour="red"/></Interface>
            """);
        sample.Write("App/Lua/main.lua", """foundation.ui.open("main.uix")""");

        sample.Run("for index = 1, 2 do test.case('Case', function() end) end");

        Assert.Contains("<Button> has no colour", Assert.Single(sample.Printed));
    }

    [Fact]
    public void TheGuidesExampleWorks()
    {
        var guide = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "testing.md"));
        var files = Example().Matches(guide);
        Assert.Equal(3, files.Count);
        foreach (Match file in files)
            sample.Write(file.Groups["file"].Value, file.Groups["text"].Value);

        var results = sample.RunAll();

        Assert.Equal(2, results.Length);
        Assert.All(results, result => Assert.Null(result.Failure));
    }

    [GeneratedRegex(@"`Counter\.rproj/(?<file>[^`]+)`:\n\n```\w+\n(?<text>.*?)```", RegexOptions.Singleline)]
    private static partial Regex Example();
}
