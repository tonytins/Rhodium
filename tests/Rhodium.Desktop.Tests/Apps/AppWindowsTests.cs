using Rhodium.Bundles;
using Rhodium.Desktop;
using Rhodium.Desktop.Apps;
using Rhodium.Desktop.Editing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Views.Controls;
using Rhodium.Desktop.Windows;
using Rhodium.Interface.Documents;
using Rhodium.Processes;
using Rhodium.Scripting;
using Rhodium.Shell;
using Rhodium.Vdb;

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
    private readonly VdbAccess vdb = new(bytes => bytes.Fill(7));
    private DateTime now = new(2026, 12, 30, 9, 0, 0);
    private readonly Dialogs dialogs;
    private readonly AppManager apps;
    private readonly DesktopSession session;

    public AppWindowsTests()
    {
        Directory.CreateDirectory(root);
        dialogs = TestDialogs.For(windows);
        appWindows = new AppWindows(windows, dialogs, held, log.Add) { Vdb = (vdb, () => "10.0.2.15"), Notifications = new(() => now) };
        apps = new AppManager(root, new RuntimeCommands(_ => false), supervisor, addToApp: appWindows.AddTo);
        appWindows.Opener = apps;
        session = new DesktopSession(1000, 800, windows, new DesktopLook(new Appearance()), dialogs, new Clipboard());
    }

    public void Dispose()
    {
        foreach (var app in apps.Running.ToList())
            apps.CloseApp(app.Bundle.Identifier, output);
        Directory.Delete(root, recursive: true);
    }

    private bool Open(string script, string document = Counter, string needs = "")
    {
        Write("Counter", script, document, needs);
        return apps.OpenApp("Counter", root, output);
    }

    private void Write(string name, string script, string document = Counter, string needs = "", string more = "", string? folder = null)
    {
        var contents = Path.Combine(folder ?? root, $"{name}.app", "Contents");
        Directory.CreateDirectory(Path.Combine(contents, "Lua"));
        Directory.CreateDirectory(Path.Combine(contents, "Resources"));
        File.WriteAllText(Path.Combine(contents, "Info.xml"),
            $"""<App version="1"><Info identifier="dev.example.{name.ToLowerInvariant()}" name="{name}" needs="{needs}" {more}/></App>""");
        File.WriteAllText(Path.Combine(contents, "Lua", "main.lua"), script);
        File.WriteAllText(Path.Combine(contents, "Resources", "main.uix"), document);
    }

    private void Press(DesktopKey key, char character = '\0')
    {
        session.Update(new DesktopInput(0, 0, false, [new KeyPress(key, character)], TimeSpan.Zero));
        appWindows.Tick();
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
    [InlineData("""foundation.ui.open("main.uix"):setText("cuont", "1")""", "window:setText found nothing called \"cuont\" in main.uix")]
    [InlineData("""foundation.ui.open("main.uix"):on("count", print)""", "window:on never hears from \"count\" in main.uix")]
    [InlineData("""foundation.ui.open("main.uix"):on("add")""", "needs a function for \"add\"")]
    [InlineData("""foundation.ui.open("main.uix"):setChecked("add", 1)""", "needs true or false")]
    [InlineData("""foundation.ui.open("main.uix").text("count")""", "with a colon")]
    [InlineData("""foundation.ui.alert("Hello")""", "needs a table")]
    [InlineData("""foundation.ui.alert({})""", "needs a title")]
    [InlineData("""foundation.ui.alert({ title = {} })""", "title has to be text")]
    [InlineData("""foundation.ui.alert({ title = "A", buttons = "B" })""", "buttons are a table")]
    [InlineData("""foundation.ui.alert({ title = "A", buttons = { "B", 3 } })""", "buttons have to be text")]
    [InlineData("""foundation.ui.alert({ title = "A", buttons = { "B", "C", "D", "E" }, cancel = 1 })""", "can have 3 buttons")]
    [InlineData("""foundation.ui.alert({ title = "A", buttons = { "B", "C" } })""", "needs cancel")]
    [InlineData("""foundation.ui.alert({ title = "A", buttons = { "B", "C" }, cancel = 3 })""", "needs cancel")]
    [InlineData("""foundation.ui.alert({ title = "A", field = true })""", "field has to be text")]
    [InlineData("""foundation.desktop.open("Other")""", "foundation.desktop.open needs the system scope")]
    [InlineData("""foundation.ui.alert({ title = "A" }, "B")""", "second argument is the function")]
    [InlineData("""while true do foundation.ui.open("main.uix") end""", "100 windows are open")]
    [InlineData("""while true do foundation.ui.alert({ title = "A" }) end""", "100 alerts are open")]
    [InlineData("""local w = foundation.ui.open("main.uix") w:close() w:close() w:text("count")""", "the window is closed")]
    public void AMistakeSaysWhatItIsAndLeavesNothingOpen(string script, string expected)
    {
        Assert.False(Open(script));

        Assert.Contains(output.All, line => line.Contains(expected, StringComparison.Ordinal));
        Assert.Empty(windows.Windows);
    }

    [Fact]
    public void AShellScreenKeepsItsAppOpenUntilItCloses()
    {
        Assert.True(Open("foundation.ui.open(\"main.uix\")", "<Interface><Shell/></Interface>"));
        appWindows.Tick();
        Assert.Single(apps.Running);

        windows.Close(windows.Front!);
        appWindows.Tick();
        Assert.Empty(apps.Running);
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
        appWindows.Tick();
        Assert.Empty(apps.Running);
    }

    [Fact]
    public void AnAppWithNoWindowsYetIsLeftRunning()
    {
        Open("local waiting = true");

        appWindows.Tick();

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

        Assert.True(Assert.Single(windows.Windows) is { IsAlert: true, App: null });
        Assert.Empty(apps.Running);
        var written = Written();
        Assert.Contains("broken", written, StringComparison.Ordinal);
        Assert.EndsWith("Counter crashed: its code failed 3 times within a minute.", written, StringComparison.Ordinal);
    }

    [Fact]
    public void AskingForOneWindowTooManyLosesNothing()
    {
        Open("""
            local function open()
              local window = foundation.ui.open("main.uix")
              window:on("add", open)
            end
            for _ = 1, 100 do open() end
            """);

        for (var count = 0; count <= Supervisor.FaultsToCrash; count++)
            Press(DesktopKey.Enter);

        Assert.Equal(AppWindows.MostWindows, windows.Windows.Count);
        Assert.Single(apps.Running);
        Assert.Contains("100 windows are open", Assert.Single(appWindows.Notifications.Kept).Text, StringComparison.Ordinal);
    }

    [Fact]
    public void AnAppWithEveryWindowItCanHaveCanStillAsk()
    {
        Assert.True(Open("""
            for _ = 1, 100 do foundation.ui.open("main.uix") end
            foundation.ui.alert({ title = "Sure?" })
            """));
        Assert.True(windows.Front!.IsAlert);
    }

    private const string Ask = """
        local window = foundation.ui.open("main.uix")
        window:on("add", function()
          foundation.ui.alert({ title = "Sure?", buttons = { "Delete", "Cancel", "Keep" }, cancel = 2 }, function(button)
            window:setText("count", button)
          end)
        end)
        """;

    [Theory]
    [InlineData(DesktopKey.Enter, "3")]
    [InlineData(DesktopKey.Escape, "2")]
    public void AnAlertAnswersWithItsButton(DesktopKey key, string expected)
    {
        Open(Ask);
        Press(DesktopKey.Enter);
        Assert.True(windows.Front!.IsAlert);

        Press(key);

        Assert.Equal(expected, Count());
        Assert.Single(apps.Running);
    }

    [Fact]
    public void AnAlertsFieldIsAnsweredToo()
    {
        Open("""
            local window = foundation.ui.open("main.uix")
            window:on("add", function()
              foundation.ui.alert({ title = "Rename", field = "old", buttons = { "Cancel", "Rename" }, cancel = 1 }, function(button, text)
                window:setText("count", button .. " " .. text)
              end)
            end)
            """);
        Press(DesktopKey.Enter);
        Press(DesktopKey.Character, 'n');
        Assert.True(windows.Front!.IsAlert);

        Press(DesktopKey.Enter);
        Assert.Equal("2 n", Count());

        // Escape puts back what it said first, then cancels.
        Press(DesktopKey.Enter);
        Press(DesktopKey.Character, 'n');
        Press(DesktopKey.Escape);
        Assert.True(windows.Front!.IsAlert);
        Press(DesktopKey.Escape);
        Assert.Equal("1 old", Count());
    }

    private const string Opener = """
        local window = foundation.ui.open("main.uix")
        window:on("add", function() foundation.desktop.open("Other.app") window:setText("count", "asked") end)
        """;

    [Fact]
    public void AnAppOpensAnotherOrBringsItForward()
    {
        Write("Other", """foundation.ui.open("main.uix")""");
        Open(Opener, needs: "system");
        var first = windows.Front!;

        Press(DesktopKey.Enter);
        Assert.Equal(2, apps.Running.Count);
        Assert.Equal("Other", windows.Front!.Title);

        windows.Raise(first);
        Press(DesktopKey.Enter);
        Assert.Equal(("Other", 2), (windows.Front!.Title, windows.Windows.Count));
    }

    [Fact]
    public void AnAppThatCantBeOpenedIsSaidSo()
    {
        Write("Other", "error('broken')");
        Open(Opener, needs: "system");

        Press(DesktopKey.Enter);

        Assert.True(windows.Front is { IsAlert: true, App: null });
        Assert.Equal("Other didn't open", windows.Front.View.TextOf((LabelledElement)windows.Front.View.Document.Find("heading")!));
        Assert.Contains("broken", Written(), StringComparison.Ordinal);
        Assert.Single(apps.Running);
    }

    [Fact]
    public void AnAppIsDescribedByItsBundle()
    {
        Write("Other", "");
        Directory.CreateDirectory(Path.Combine(root, "Empty.app"));

        Assert.True(Open("""
            local other = foundation.desktop.describe("Other.app")
            print(other.name, other.icon)
            print(foundation.desktop.describe("Empty.app"))
            """, needs: "system"));

        Assert.Equal(["Other\tnil", "nil\tEmpty.app has no Contents/Info.xml."], output.All);
    }

    [Theory]
    [InlineData("files", true)]
    [InlineData("", false)]
    public void AnIconElsewhereTakesTheFilesScope(string needs, bool isAllowed)
    {
        var opened = Open("""
            foundation.ui.open("main.uix"):setItems("list", { { text = "A", icon = "/mnt/a.png" } })
            """, """<Interface><Window width="99" height="99"/><List name="list" x="0" y="0" width="99"/></Interface>""", needs);

        Assert.Equal(isAllowed, opened);
        Assert.Equal(!isAllowed, output.All.Any(line => line.Contains("with the files scope, a full path", StringComparison.Ordinal)));
    }

    [Fact]
    public void ClosingAnAlertCancelsIt()
    {
        Open(Ask);
        Press(DesktopKey.Enter);

        windows.Close(windows.Front!);

        Assert.Equal("2", Count());
    }

    [Fact]
    public void AnAppThatQuitsDuringAnAlertIsntAnswered()
    {
        Open("""
            foundation.ui.open("main.uix")
            foundation.ui.alert({ title = "Sure?" }, function() print("answered") end)
            """);
        dialogs.ShowAbout(windows.Front!.App!);
        Assert.Equal(3, windows.Windows.Count);

        session.Update(new DesktopInput(0, 0, false, [new KeyPress(DesktopKey.Character, 'q', Control: true)], TimeSpan.Zero));
        Assert.Single(apps.Running);
        appWindows.Tick();

        Assert.Empty(apps.Running);
        Assert.Empty(windows.Windows);
        Assert.Equal("", Written());
    }

    [Fact]
    public void AnAppWithOnlyAnAboutWindowLeftHasFinished()
    {
        Open("""foundation.ui.open("main.uix")""");
        var window = windows.Front!;
        dialogs.ShowAbout(window.App!);
        dialogs.ShowAbout(window.App!);
        Assert.Equal(2, windows.Windows.Count);

        windows.Close(window);
        appWindows.Tick();

        Assert.Empty(apps.Running);
        Assert.Empty(windows.Windows);
    }

    private const string Dock = """
        local window = foundation.ui.open("main.uix")
        local function refresh()
          local items = {}
          for _, app in ipairs(foundation.desktop.apps()) do items[#items + 1] = { text = app.name, open = app.open } end
          for _, one in ipairs(foundation.desktop.minimized()) do
            items[#items + 1] = { name = tostring(one.id), text = one.title, window = true, group = "windows" }
          end
          window:setItems("shelf", items)
        end
        foundation.desktop.onChange(refresh)
        window:on("shelf", function(event) print(foundation.desktop.restore(tonumber(event.item))) end)
        refresh()
        """;

    private const string Shelf = """<Interface><Panel/><Shelf name="shelf"/></Interface>""";

    private IReadOnlyList<ShelfItem> OnShelf() =>
        windows.Panel!.View.ItemsOf((ShelfElement)windows.Panel.View.Document.Find("shelf")!);

    [Fact]
    public void AnAppWithThePanelHearsWhatOpensAndWhatsMinimized()
    {
        Write("Dock", Dock, Shelf, "system");
        Write("Counter", """foundation.ui.open("main.uix", { title = "Sheep" })""");
        Assert.True(apps.OpenApp("Dock", root, output));
        appWindows.Tick();
        Assert.Equal(["Counter", "Dock*"], OnShelf().Select(Say));

        apps.OpenApp("Counter", root, output);
        appWindows.Tick();
        windows.Minimize(windows.Front!);
        Assert.Equal(["Counter*", "Dock*"], OnShelf().Select(Say));
        appWindows.Tick();
        Assert.Equal(["Counter*", "Dock*", "Sheep"], OnShelf().Select(Say));

        // One that's minimized can still change its title.
        windows.Rename(windows.Minimized[0], "Ewes");
        appWindows.Tick();
        Assert.Equal("Ewes", OnShelf()[^1].Text);

        session.Update(new DesktopInput(0, 0, false,
            [new(DesktopKey.Tab, Control: true, Alt: true), new(DesktopKey.End), new(DesktopKey.Enter)], TimeSpan.Zero));
        appWindows.Tick();
        Assert.Equal("Ewes", windows.Front!.Title);
        Assert.Equal(["Counter*", "Dock*"], OnShelf().Select(Say));
        Assert.Equal("true", Written());

        static string Say(ShelfItem item) => item.Text + (item.IsOpen ? "*" : "");
    }

    [Fact]
    public void AnAppHearsWhatChangedAndCanChangeTheDesktop()
    {
        Assert.True(Open("""
            local desktop = foundation.desktop
            foundation.ui.open("main.uix")
            foundation.ui.onShow(function(part) print("shows " .. part) end)
            desktop.onChange(function(what) print(what) end)
            print(desktop.look().theme, desktop.setLook("theme", "Dark"))
            print(desktop.setLook("theme", "pink"))
            print(#desktop.choices("accent"), desktop.choices("wallpaper")[1].name)
            desktop.setLook("accent", "8a5a2b")
            print(desktop.look().accent, desktop.look().theme)
            desktop.setVdb(true)
            print(desktop.vdb().on, desktop.vdb().address, #desktop.vdb().computers, desktop.forget("Computer 1"))
            """, needs: "system"));
        appWindows.Tick();
        Assert.Equal(
            ["light\ttrue", "nil\ttheme can't be pink", "9\tnone", "#8A5A2B\tdark", "true\t10.0.2.15\t0\tfalse"], output.All);
        Assert.Equal("apps\nlook\nvdb\nclock", Written());
        Assert.True(appWindows.Look.Current.IsDark && vdb.IsOn);

        // Each is told of once, and by itself.
        appWindows.Tick();
        Assert.Equal("", Written());
        now = now.AddSeconds(59);
        appWindows.Tick();
        Assert.Equal("", Written());
        now = now.AddSeconds(1);
        appWindows.Tick();
        Assert.Equal("clock", Written());
        appWindows.Look.Restore();
        appWindows.Tick();
        Assert.Equal("look", Written());
        vdb.TurnOff("the network went");
        appWindows.Tick();
        Assert.Equal("vdb", Written());

        appWindows.Ask("Counter", root, "clock");
        appWindows.Tick();
        Assert.Equal("shows clock", Written());
        appWindows.Ask("Counter", root);
        appWindows.Tick();
        Assert.Equal("", Written());
    }

    [Fact]
    public void AnAppOpenedAtOneOfItsPartsHearsWhichOnceItsOpen()
    {
        Write("Counter", """foundation.ui.open("main.uix") foundation.ui.onShow(print)""");
        Write("Plain", """foundation.ui.open("main.uix")""");
        appWindows.Ask("Counter", root, "clock");
        appWindows.Ask("Plain", root, "clock");
        appWindows.Tick();
        Assert.Equal("clock", Written());
        Assert.Equal(2, apps.Running.Count);
    }

    [Theory]
    [InlineData("""desktop.setLook("shape", "round")""", "there's no setting called")]
    [InlineData("""desktop.setVdb("on")""", "needs true or false")]
    [InlineData("""ui.onShow("clock")""", "needs a function")]
    public void AMistakeWithTheDesktopSaysWhatItIs(string call, string expected)
    {
        Assert.False(Open($"foundation.{call}", needs: "system"));
        Assert.Contains(output.All, line => line.Contains(expected, StringComparison.Ordinal));
    }

    [Fact]
    public void AnAppUsesPopupsSwatchesAndCheckboxes()
    {
        Assert.True(Open("""
            local window = foundation.ui.open("main.uix")
            window:setItems("kind", { { name = "a", text = "A" }, { name = "b", text = "B" } })
            window:setItems("color", { { name = "red", text = "Red", color = "#FF0000" } })
            window:setChecked("on", true)
            print(window:chosen("kind"), window:chosen("color"), window:checked("on"), window:items("color")[1].color)
            print(pcall(window.setChosen, window, "kind", nil))
            print(pcall(window.setItems, window, "color", { "Red" }))
            window:on("on", function(event) print(event.kind, event.checked) end)
            window:focus("on")
            """, """
            <Interface><Window width="200" height="100"/><Popup name="kind" x="0" y="0" width="90"/><Swatches name="color" x="0" y="30" width="90"/>
            <Checkbox name="on" x="0" y="60" width="90" text="On"/></Interface>
            """));
        Press(DesktopKey.Character, ' ');
        Assert.Equal("1\ttrue\t#FF0000", output.All[0].Replace("\tnil", "", StringComparison.Ordinal));
        Assert.Contains("one always has something chosen", output.All[1], StringComparison.Ordinal);
        Assert.Contains("needs a color for everything", output.All[2], StringComparison.Ordinal);
        Assert.Equal("changed\tfalse", Written());
    }

    [Fact]
    public void OnlyAnAppTrustedWithTheSystemHasThePanelAndOnlyOne()
    {
        Write("Plain", """foundation.ui.open("main.uix")""", Shelf);
        Write("First", """foundation.ui.open("main.uix")""", Shelf, "system");
        Write("Second", """foundation.ui.open("main.uix")""", Shelf, "system");

        Assert.False(apps.OpenApp("Plain", root, output));
        Assert.True(apps.OpenApp("First", root, output));
        Assert.False(apps.OpenApp("Second", root, output));

        Assert.Contains(output.All, line => line.Contains("First already has the panel, and there's only one", StringComparison.Ordinal));
        Assert.Equal("First", windows.Panel!.Title);
    }

    [Fact]
    public void TheSystemsKeptAppsComeBackHoweverTheyEnd()
    {
        Write("Dock", Dock, Shelf, "system", "kept=\"true\"");

        appWindows.OpenKept();
        appWindows.OpenKept();
        var first = windows.Panel;
        Assert.NotNull(first);

        apps.CloseApp("Dock", output, EndingKind.Killed);
        Assert.Null(windows.Panel);
        appWindows.Tick();

        Assert.NotNull(windows.Panel);
        Assert.NotSame(first, windows.Panel);
        Assert.Empty(windows.Windows);
    }

    [Fact]
    public void AnAppOfSomeonesOwnCantKeepItselfRunning()
    {
        var users = Path.Combine(root, "user");
        Write("Clingy", """foundation.ui.open("main.uix")""", more: "kept=\"true\"", folder: users);
        AppWindows other = new(windows, dialogs, held, log.Add);
        AppManager manager = new(root, new RuntimeCommands(_ => false), new Supervisor(() => TimeSpan.Zero), userAppsDirectory: users, addToApp: other.AddTo);
        other.Opener = manager;

        other.OpenKept();

        Assert.Single(manager.Available());
        Assert.Empty(manager.Running);
    }

    [Fact]
    public void OpeningAnAppAgainBringsBackEverythingItMinimized()
    {
        Open("""foundation.ui.open("main.uix", { title = "One" }) foundation.ui.open("main.uix", { title = "Two" })""");
        windows.Minimize(windows.Front!);
        appWindows.OpenOrRaise("Counter", root, output);
        Assert.Equal("One", windows.Front!.Title);
        Assert.Single(windows.Minimized);

        windows.Minimize(windows.Front!);
        appWindows.OpenOrRaise("Counter", root, output);

        Assert.Empty(windows.Minimized);
        Assert.Equal(["Two", "One"], windows.Windows.Select(window => window.Title));
    }

    [Fact]
    public void MenuItemsAnswerAndAreCheckedAndTurnedOff()
    {
        Open("""
            local window = foundation.ui.open("main.uix")
            window:on("loud", function(event) window:setText("count", event.name) end)
            window:setChecked("loud", true)
            window:setDisabled("more", true)
            """, Counter.Replace("</Interface>", """
            <Menu role="view"><MenuItem name="loud" title="Loud" shortcut="Ctrl+L"/>
            <Menu name="more" title="More"><MenuItem name="in" title="In" shortcut="Ctrl+I"/></Menu></Menu></Interface>
            """, StringComparison.Ordinal));

        session.Update(new DesktopInput(0, 0, false, [new KeyPress(DesktopKey.Character, 'l', Control: true)], TimeSpan.Zero));

        Assert.Equal("loud", Count());
        Assert.True(session.Menus.Find(new KeyPress(DesktopKey.Character, 'l', Control: true))!.IsChecked);

        // What's in a menu that's turned off is turned off too.
        Assert.True(session.Menus.Find(new KeyPress(DesktopKey.Character, 'i', Control: true))!.IsDisabled);
    }

    [Fact]
    public void WordsComeFromTheAppsTables()
    {
        var resources = Path.Combine(root, "Counter.app", "Contents", "Resources");
        Directory.CreateDirectory(resources);
        File.WriteAllText(Path.Combine(resources, "_1_counter.cst"), "start ^None yet^\n");

        Open("""foundation.ui.open("main.uix")""", """
            <Interface><Window width="99" height="99"/><String name="start" table="1" key="start"/><String name="b" table="1" key="gone"/>
            <Text name="count" x="0" y="0" width="99" string="start"/></Interface>
            """);

        Assert.Equal("None yet", Count());
        Assert.Equal(["Counter: main.uix, there's no text for 1:gone."], log);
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

    private const string InTheBar = """<Interface><StatusItem name="lamp" title="Lamp"/></Interface>""";

    [Fact]
    public void AnAppNotifiesUnderItsOwnName()
    {
        Assert.True(Open("""
            foundation.ui.open("main.uix")
            foundation.notify("  Done.  ")
            """));

        var said = Assert.Single(appWindows.Notifications.Kept);
        Assert.Equal(("Counter", "Done."), (said.App, said.Text));
        Assert.False(Open("""foundation.notify(" ")"""));
    }

    [Fact]
    public void ADrawerOpensOnlyInAnswerToSomeone()
    {
        Assert.False(Open("""foundation.ui.open("main.uix")""", """<Interface><Drawer width="200"/></Interface>"""));
        Assert.Contains("a <Drawer> only opens in answer to something someone did", string.Join('\n', output.All));

        Assert.True(Open("""
            local window = foundation.ui.open("main.uix")
            window:on("add", function()
              local drawer = foundation.ui.open("drawer.uix")
              drawer:onClose(function() window:setText("count", "closed") return false end)
            end)
            """));
        File.WriteAllText(Path.Combine(root, "Counter.app", "Contents", "Resources", "drawer.uix"), """<Interface><Drawer width="200"/></Interface>""");
        Press(DesktopKey.Enter);
        Assert.NotNull(windows.Drawer);

        // The window stays when it goes, and so does the app.
        Press(DesktopKey.Escape);
        Assert.Null(windows.Drawer);
        Assert.Equal("closed", Count());
        Press(DesktopKey.Tab);
        Assert.Single(apps.Running);
    }

    [Fact]
    public void AnAppHasOneStatusItem()
    {
        Assert.False(Open("""
            foundation.ui.open("main.uix")
            foundation.ui.open("main.uix")
            """, InTheBar));
        Assert.Contains("already has a <StatusItem>", string.Join('\n', output.All));
        Assert.Empty(windows.StatusItems);
    }

    [Fact]
    public void AnAppInTheMenuBarOutlivesItsAlertButNotItsLastWindow()
    {
        Assert.True(Open("""
            foundation.ui.open("main.uix")
            foundation.ui.alert({ title = "Hello" })
            """, InTheBar));
        Press(DesktopKey.Enter);
        Assert.Empty(windows.Windows);
        Assert.Single(apps.Running);
        apps.CloseApp("dev.example.counter", output);

        Assert.True(Open("""
            foundation.ui.open("item.uix")
            foundation.ui.open("main.uix")
            """.Replace("item.uix", "main.uix", StringComparison.Ordinal) + "\n", Counter));
        Press(DesktopKey.Escape);
        windows.Close(windows.Front!);
        windows.Close(windows.Front!);
        Press(DesktopKey.Escape);
        Assert.Empty(apps.Running);
    }

    [Fact]
    public void AStatusItemThatOpensNothingIsHeard()
    {
        Assert.True(Open("""
            local item = foundation.ui.open("main.uix")
            item:on("lamp", function() item:setTitle(item:isInFront() and "?" or "Lit") end)
            """, InTheBar));

        windows.StatusItems[0].ReportMenu("lamp");

        Assert.Equal("Lit", windows.StatusItems[0].Title);
    }

    private sealed class Lines : IShellOutput
    {
        public List<string> All { get; } = [];

        public void WriteLine(string text) => All.Add(text);

        public void Clear() => All.Clear();
    }

    private const string Everything = """
        <Interface>
          <Window width="200" height="300"/>
          <TextField name="field" x="0" y="0" width="100"/>
          <List name="list" x="0" y="30" width="100" height="60"/>
          <Slider name="slider" x="0" y="100" width="100" max="10"/>
          <ProgressBar name="progress" x="0" y="130" width="100"/>
          <Region name="region" x="0" y="150" width="102" height="52"/>
          <Text name="words" x="0" y="250" width="50"/>
        </Interface>
        """;

    [Fact]
    public void AnAppUsesEveryControl()
    {
        Assert.True(Open("""
            local window = foundation.ui.open("main.uix")
            window:setItems("list", { "One", { text = "Two", name = "two", detail = "2 KB", icon = "gone.png" } })
            window:setChosen("list", "two")
            print(window:chosen("list"))
            window:setChosen("list", 1)
            print(window:chosen("list"))
            window:setChosen("list")
            print(select("#", window:chosen("list")), window:items("list")[2].detail, #window:items("list"))
            window:setValue("slider", 99)
            window:setValue("progress", 0.25)
            print(window:value("slider"), window:value("progress"))
            print(window:size("region"))
            window:draw("region", { { x = 1, y = 2, width = 3, height = 4, color = "accent" }, { x = 0, y = 0, text = "Hi", size = "title" }, { width = 9, height = 9, picture = "gone.png" } })
            window:on("field", function(event) print(event.kind, event.text) end)
            window:on("list", function(event) print(event.kind, event.index, event.item) end)
            window:on("slider", function(event) print(event.kind, event.value) end)
            window:focus("field")
            """, Everything));

        Press(DesktopKey.Character, 'a');
        Press(DesktopKey.Enter);
        Press(DesktopKey.Tab);
        Press(DesktopKey.End);
        Press(DesktopKey.Enter);
        Press(DesktopKey.Tab);
        Press(DesktopKey.Home);

        Assert.Equal(["2\ttwo", "1\tnil", "0\t2 KB\t2", "10.0\t0.25", "100\t50"], output.All);
        Assert.Equal(
            [
                "changed\ta", "submitted\ta", "chosen\t2\ttwo", "opened\t2\ttwo", "changed\t0.0", "settled\t0.0",
            ],
            Written().Split('\n'));
        var view = windows.Front!.View;
        Assert.Equal(3, ((RegionControl)view.ControlOf(view.Document.Find("region")!)!).Shapes.Count);
    }

    private const string Screen = """
        <Interface>
          <Window width="200" height="100"/>
          <TextArea name="screen" output="true" x="0" y="0" width="200" height="100"/>
          <Text name="count" x="0" y="0" width="50" text="0"/>
          <Text name="words" x="0" y="0" width="50"/>
        </Interface>
        """;

    [Fact]
    public void AnAppShowsOutputAndHearsWhatsTypedAfterIt()
    {
        Assert.True(Open("""
            local window = foundation.ui.open("main.uix")
            window:append("screen", "gone\n")
            window:clear("screen")
            window:append("screen", "one ", "good")
            window:append("screen", { { text = "two", role = "folder" }, { text = "\n> " } })
            window:on("screen", function(event)
              if event.kind == "changed" then return end
              print(event.kind, event.key, event.text)
              window:setText("screen", "")
              window:setTitle("Two")
            end)
            window:focus("screen")
            """, Screen));

        Press(DesktopKey.Character, 'a');
        Press(DesktopKey.Up);
        Press(DesktopKey.Enter);

        Assert.Equal("key\tUp\ta\nsubmitted\tnil\t", Written());
        var view = windows.Front!.View;
        Assert.Equal("one two\n> ", view.OutputOf((TextAreaElement)view.Document.Find("screen")!));
        Assert.Equal("Two", windows.Front.Title);
    }

    [Fact]
    public void AnAppCanKeepItsWindowOpenWhenSomeoneClosesItButNotWhenItsQuit()
    {
        Assert.True(Open("""
            local window, asked = foundation.ui.open("main.uix"), 0
            window:onClose(function()
              asked = asked + 1
              window:setText("count", asked)
              if asked == 3 then error("no") end
              return asked > 1 and nil
            end)
            """));

        windows.AskToClose(windows.Front!);
        Assert.Equal("1", Count());

        apps.CloseApp("Counter", output);
        Assert.Empty(windows.Windows);
    }

    [Theory]
    [InlineData("return true", 0)]
    [InlineData("error('no')", 0)]
    [InlineData("return", 0)]
    [InlineData("return false", 1)]
    public void OnlyFalseKeepsAWindowOpen(string code, int left)
    {
        Assert.True(Open($"foundation.ui.open('main.uix'):onClose(function() {code} end)"));

        windows.AskToClose(windows.Front!);

        Assert.Equal(left, windows.Windows.Count);
    }

    [Theory]
    [InlineData("""append("words", "a")""", "isn't an area with output=\"true\"")]
    [InlineData("""append("screen", "a", "loud")""", "doesn't know the role \"loud\"")]
    [InlineData("""append("screen", { "a" })""", "needs part 1 to be a table with text in it")]
    [InlineData("""onClose(1)""", "needs a function")]
    public void AMistakeWithOutputSaysWhatItIs(string call, string expected)
    {
        Assert.False(Open($"foundation.ui.open(\"main.uix\"):{call}", Screen));
        Assert.Contains(output.All, line => line.Contains(expected, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("""setItems("list", 3)""", "needs a table of items")]
    [InlineData("""setItems("list", { "One", 2 })""", "needs item 2 to be text, or a table with text in it")]
    [InlineData("""setItems("list", { { name = "a" } })""", "needs item 1 to be text")]
    [InlineData("""setItems("list", { { text = "A", name = "a" }, { text = "B", name = "a" } })""", "more than one item called \"a\"")]
    [InlineData("""setItems("list", { { text = "A", icon = "../a.png" } })""", "needs icons in Contents/Resources")]
    [InlineData("""setItems("field", {})""", "which isn't a list, a grid, a popup, swatches, or tabs")]
    [InlineData("""setChosen("list", 1)""", "found no item 1 in \"list\", which has 0")]
    [InlineData("""setChosen("list", "a")""", "found no item called \"a\"")]
    [InlineData("""setValue("slider", 0/0)""", "needs a number")]
    [InlineData("""setValue("field", 1)""", "which has no value")]
    [InlineData("""draw("region", { 1 })""", "needs shape 1 to be a table")]
    [InlineData("""draw("region", { { width = -1 } })""", "a size of 0 or more")]
    [InlineData("""draw("region", { { x = 1e9 } })""", "needs x to be a number of pixels")]
    [InlineData("""draw("region", { { color = "loud" } })""", "doesn't know the colour \"loud\"")]
    [InlineData("""draw("region", { { picture = "/a.png" } })""", "needs pictures in Contents/Resources")]
    [InlineData("""focus("words")""", "can't give \"words\" the keyboard")]
    [InlineData("""setDisabled("words", true)""", "can't turn off \"words\"")]
    [InlineData("""on("progress", print)""", "never hears from \"progress\"")]
    public void AMistakeWithAControlSaysWhatItIs(string call, string expected)
    {
        Assert.False(Open($"foundation.ui.open(\"main.uix\"):{call}", Everything));
        Assert.Contains(output.All, line => line.Contains(expected, StringComparison.Ordinal));
    }
}
