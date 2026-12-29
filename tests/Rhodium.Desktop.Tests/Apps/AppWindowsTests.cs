using Rhodium.Bundles;
using Rhodium.Desktop;
using Rhodium.Desktop.Apps;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Windows;
using Rhodium.Interface.Documents;
using Rhodium.Processes;
using Rhodium.Scripting;
using Rhodium.Shell;

namespace Rhodium.Tests.Apps;

/// <summary>A small app of the tests' own, opened as any app is.</summary>
public sealed class AppWindowsTests : IDisposable
{
    private const string Counter = """
        <Interface>
          <Window width="200" height="100"/>
          <Text name="count" x="0" y="0" width="50" text="0"/>
          <Button name="add" x="0" y="20" width="50" text="Add" default="true"/>
          <Button name="other" x="60" y="20" width="50" keys="o"/>
        </Interface>
        """;

    private readonly string root = Path.Combine(Path.GetTempPath(), $"rhodium-desktop-{Guid.NewGuid():N}");
    private readonly Lines output = new();
    private readonly HeldOutput held = new();
    private readonly List<string> log = [];
    private readonly WindowManager windows = new();
    private readonly Supervisor supervisor = new(() => TimeSpan.Zero);
    private readonly AppWindows appWindows;
    private readonly AppManager apps;
    private readonly DesktopSession session;

    public AppWindowsTests()
    {
        Directory.CreateDirectory(root);
        appWindows = new AppWindows(windows, new FakeTypeface(), held, log.Add);
        apps = new AppManager(root, new RuntimeCommands(_ => false), supervisor, addToApp: appWindows.AddTo);
        session = new DesktopSession(1000, 800, windows, new DesktopLook(new Appearance()));
    }

    public void Dispose()
    {
        foreach (var app in apps.Running.ToList())
            apps.CloseApp(app.Bundle.Identifier, output);
        Directory.Delete(root, recursive: true);
    }

    private bool Open(string script, string document = Counter)
    {
        var contents = Path.Combine(root, "Counter.app", "Contents");
        Directory.CreateDirectory(Path.Combine(contents, "Lua"));
        Directory.CreateDirectory(Path.Combine(contents, "Resources"));
        File.WriteAllText(Path.Combine(contents, "Info.xml"),
            """<App version="1"><Info identifier="dev.example.counter" name="Counter"/></App>""");
        File.WriteAllText(Path.Combine(contents, "Lua", "main.lua"), script);
        File.WriteAllText(Path.Combine(contents, "Resources", "main.uix"), document);
        return apps.OpenApp("Counter", root, output);
    }

    private void Press(DesktopKey key, char character = '\0')
    {
        session.Update(new DesktopInput(0, 0, false, [new KeyPress(key, character)], TimeSpan.Zero));
        appWindows.Tick(supervisor);
    }

    private string Written()
    {
        Lines lines = new();
        held.PassTo(lines);
        return string.Join('\n', lines.All);
    }

    private string Count() => windows.Front!.View.TextOf((LabelledElement)windows.Front.View.Document.Find("count")!);

    [Fact]
    public void AnAppAnswersItsButtons()
    {
        Assert.True(Open("""
            local window = foundation.ui.open("main.uix", { title = "Sheep" })
            local count = 0
            window:on("add", function(event)
              count = count + 1
              window:setText("count", count)
              window:setChecked("other", count == 1)
              window:setDisabled("other", true)
              print(event.name .. " made it " .. window:text("count"))
            end)
            """));

        Press(DesktopKey.Enter);

        Assert.Equal("Sheep", windows.Front!.Title);
        Assert.Equal("1", Count());
        var view = windows.Front.View;
        var other = (ButtonElement)view.Document.Find("other")!;
        Assert.Equal((true, true), (view.IsChecked(other), view.IsDisabled(other)));
        Assert.Equal("add made it 1", Written());
        Assert.Empty(output.All);
    }

    [Fact]
    public void ABrokenDocumentStopsTheAppAndSaysWhere()
    {
        Assert.False(Open("""foundation.ui.open("main.uix")""", "<Interface>\n<Window width=\"200\" height=\"100\"/>\n<Slyder/>\n</Interface>"));

        Assert.Contains(output.All, line => line.Contains("main.uix, line 3: <Slyder> isn't something this can read.", StringComparison.Ordinal));
        Assert.Empty(windows.Windows);
        Assert.Empty(apps.Running);
    }

    [Theory]
    [InlineData("""foundation.ui.open("missing.uix")""", "missing.uix couldn't be read")]
    [InlineData("""foundation.ui.open("../Info.xml")""", "needs a file in Contents/Resources")]
    [InlineData("""foundation.ui.open("main.uix", "Title")""", "options are a table")]
    [InlineData("""foundation.ui.open("main.uix"):setText("cuont", "1")""", "there's nothing called \"cuont\" in main.uix")]
    [InlineData("""foundation.ui.open("main.uix"):on("count", print)""", "\"count\" in main.uix isn't a button")]
    [InlineData("""foundation.ui.open("main.uix"):on("add")""", "needs a function for \"add\"")]
    [InlineData("""foundation.ui.open("main.uix"):setChecked("add", 1)""", "needs true or false")]
    [InlineData("""foundation.ui.open("main.uix").text("count")""", "with a colon")]
    [InlineData("""local w = foundation.ui.open("main.uix") w:close() w:close() w:text("count")""", "the window is closed")]
    public void AMistakeSaysWhatItIsAndLeavesNothingOpen(string script, string expected)
    {
        Assert.False(Open(script));

        Assert.Contains(output.All, line => line.Contains(expected, StringComparison.Ordinal));
        Assert.Empty(windows.Windows);
    }

    [Fact]
    public void ClosingTheLastWindowEndsTheApp()
    {
        Open("""
            local first = foundation.ui.open("main.uix")
            local second = foundation.ui.open("main.uix")
            second:on("add", function() second:close() end)
            """);

        Press(DesktopKey.Enter);
        Assert.Single(windows.Windows);
        Assert.Single(apps.Running);

        windows.Close(windows.Front!);
        appWindows.Tick(supervisor);
        Assert.Empty(apps.Running);
    }

    [Fact]
    public void AnAppWithNoWindowsYetIsLeftRunning()
    {
        Open("local waiting = true");

        appWindows.Tick(supervisor);

        Assert.Single(apps.Running);
    }

    [Fact]
    public void ClosingAnAppClosesItsWindows()
    {
        Open("""foundation.ui.open("main.uix") foundation.ui.open("main.uix")""");
        Assert.Equal(2, windows.Windows.Count);

        Assert.True(apps.CloseApp("Counter", output));

        Assert.Empty(windows.Windows);
    }

    [Fact]
    public void AnAppThatKeepsFailingIsClosedAndTheDesktopGoesOn()
    {
        Open("""
            local window = foundation.ui.open("main.uix")
            window:on("add", function() error("broken") end)
            """);

        for (var count = 1; count < Supervisor.FaultsToCrash; count++)
        {
            Press(DesktopKey.Enter);
            Assert.Single(windows.Windows);
        }

        Press(DesktopKey.Enter);

        Assert.Empty(windows.Windows);
        Assert.Empty(apps.Running);
        var written = Written();
        Assert.Contains("broken", written, StringComparison.Ordinal);
        Assert.EndsWith("Counter crashed: its code failed 3 times within a minute.", written, StringComparison.Ordinal);
    }

    [Fact]
    public void AnAttributeThatWasSkippedIsLogged()
    {
        Open("""foundation.ui.open("main.uix")""", """<Interface><Window width="9" height="9" depth="9"/></Interface>""");

        Assert.Equal(["Counter: main.uix, line 1: <Window> has no depth, so it was skipped."], log);
    }

    [Fact]
    public void HeldOutputKeepsOnlyTheLatest()
    {
        for (var line = 0; line < HeldOutput.Capacity + 3; line++)
            held.WriteLine($"{line}");

        var written = Written().Split('\n');

        Assert.Equal("(3 earlier lines aren't shown.)", written[0]);
        Assert.Equal("3", written[1]);
        Assert.Equal(HeldOutput.Capacity + 1, written.Length);
        Assert.Equal("", Written());
    }

    private sealed class Lines : IShellOutput
    {
        public List<string> All { get; } = [];

        public void WriteLine(string text) => All.Add(text);

        public void Clear() => All.Clear();
    }
}
