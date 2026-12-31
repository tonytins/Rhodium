using Rhodium.Bundles;
using Rhodium.Desktop;
using Rhodium.Desktop.Apps;
using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Editing;
using Rhodium.Desktop.Lock;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Notifications;
using Rhodium.Desktop.Shells;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Windows;
using Rhodium.Interface;
using Rhodium.Interface.Documents;
using Rhodium.Processes;
using Rhodium.Scripting;
using Rhodium.Shell;

namespace Rhodium.Tests.Shells;

/// <summary>The parts of the shell, played by small apps of the tests' own, and Running Apps.</summary>
public sealed class DesktopShellTests : IDisposable
{
    private const string Icons = """
        <Interface>
          <Shell/><Menu title="Go"><MenuItem name="crash" title="Crash" shortcut="Ctrl+K"/><MenuItem name="leave" title="Leave" shortcut="Ctrl+L"/></Menu>
          <Grid name="icons" x="0" right="0" y="0" bottom="0" frame="false" flow="down"><Item text="One"/><Item text="Two"/></Grid>
        </Interface>
        """;

    private const string Window = """<Interface><Window width="200" height="100"/><Button name="crash" x="0" y="0" width="50" default="true"/></Interface>""";
    private const string Shelf = """<Interface><Panel/><Shelf name="shelf"/></Interface>""";

    // Has a desktop when it's asked for one, and otherwise a window.
    private const string Both = """
        local function desktop()
          local screen = foundation.ui.open("desktop.uix")
          screen:on("crash", function() foundation.nothing.here() end)
          screen:on("leave", function() screen:close() end)
        end
        foundation.ui.onShow(function(part) if part == "desktop" then desktop() elseif not part then foundation.ui.open("main.uix") end end)
        if foundation.ui.part ~= "desktop" then foundation.ui.open("main.uix") end
        """;

    private readonly string root = Path.Combine(Path.GetTempPath(), $"rhodium-shell-{Guid.NewGuid():N}");
    private readonly Lines output = new();
    private readonly WindowManager windows = new();
    private readonly AppWindows appWindows;
    private readonly AppManager apps;
    private readonly DesktopShell shell;
    private readonly DesktopSession session;
    private readonly ScreenLock screenLock = new();
    private TimeSpan now;

    public DesktopShellTests()
    {
        Directory.CreateDirectory(root);
        var dialogs = TestDialogs.For(windows);
        appWindows = new AppWindows(windows, dialogs, output, _ => { }) { Notifications = new(() => new DateTime(2026, 12, 30, 9, 0, 0)) };
        apps = new AppManager(root, new RuntimeCommands(_ => false), new Supervisor(() => now), addToApp: appWindows.AddTo);
        appWindows.Opener = apps;
        shell = new DesktopShell(appWindows, PathOf("Home"), PathOf("Shelf"), PathOf("Bar"), screenLock: screenLock);
        appWindows.Shell = shell;
        session = new DesktopSession(1000, 800, windows, new DesktopLook(new Appearance()), dialogs, new Clipboard(), showRunningApps: shell.ShowRunningApps,
            screenLock: screenLock);

        Write("Home", Both);
        Write("Cards", Both);
        Write("Shelf", """foundation.ui.open("main.uix"):setItems("shelf", { { name = "a", text = "A" } })""", Shelf, "needs=\"system\"");
        Write("Bar", """
            local shelf = foundation.ui.open("main.uix")
            local function show()
              local items = {}
              for _, one in ipairs(foundation.desktop.windows()) do items[#items + 1] = { name = tostring(one.id), text = one.title, front = one.front } end
              shelf:setItems("shelf", items)
            end
            foundation.desktop.onChange(show)
            show()
            """, Shelf, "needs=\"system\" panel=\"true\"");
        Write("Other", """foundation.ui.open("main.uix"):on("crash", function() foundation.nothing.here() end)""");
    }

    public void Dispose()
    {
        foreach (var app in apps.Running.ToList())
            apps.CloseApp(app.Bundle.Identifier, output);
        Directory.Delete(root, recursive: true);
    }

    private string PathOf(string name) => $"{root}/{name}.app";

    private void Write(string name, string script, string document = Window, string more = "desktop=\"true\"")
    {
        var contents = Path.Combine(PathOf(name), "Contents");
        Directory.CreateDirectory(Path.Combine(contents, "Lua"));
        Directory.CreateDirectory(Path.Combine(contents, "Resources"));
        File.WriteAllText(Path.Combine(contents, "Info.xml"), $"""<App version="1"><Info identifier="dev.example.{name.ToLowerInvariant()}" name="{name}" {more}/></App>""");
        File.WriteAllText(Path.Combine(contents, "Lua", "main.lua"), script);
        File.WriteAllText(Path.Combine(contents, "Resources", "main.uix"), document);
        File.WriteAllText(Path.Combine(contents, "Resources", "desktop.uix"), Icons);
    }

    private void Frame(params KeyPress[] keys)
    {
        now += TimeSpan.FromMilliseconds(20);
        session.Update(new DesktopInput(500, 790, false, keys, now));
        appWindows.Tick();
    }

    private void Frames(int count = 4)
    {
        for (var frame = 0; frame < count; frame++)
            Frame();
    }

    private void Start()
    {
        shell.Start();
        Frames();
    }

    private static KeyPress Control(char character) => new(DesktopKey.Character, character, Control: true);

    private static readonly KeyPress runningApps = new(DesktopKey.Delete, Control: true, Alt: true);

    private string? DesktopApp => windows.Desktop?.App?.Name;

    // Newest first, as they're kept.
    private string[] Said => [.. appWindows.Notifications.Kept.Select(notification => notification.Text)];

    private AppProcess Process(string name) => apps.Running.Single(app => app.Bundle.Name == name).Process;

    private void End(string name, EndingKind kind) => apps.Supervisor.End(Process(name), kind, "It ended.");

    private void CrashDesktop()
    {
        windows.Raise(windows.Desktop!);
        for (var fault = 0; fault < Supervisor.FaultsToCrash; fault++)
            Frame(Control('k'));
        Frames();
    }

    [Fact]
    public void ThePartsOpenInTheirPlacesWithNoWindows()
    {
        Start();

        Assert.Equal("Home", DesktopApp);
        Assert.Equal("Shelf", windows.Panel!.App!.Name);
        Assert.Empty(windows.Windows);
        Assert.Same(windows.Desktop, windows.Front);
        Assert.True(Process("Home").IsKept);
        Assert.Empty(Said);
    }

    [Fact]
    public void ADesktopThatCrashesComesBackAndOtherWindowsStay()
    {
        Start();
        apps.OpenApp("Other", root, output);
        Frames();
        var before = windows.Desktop;

        CrashDesktop();

        Assert.Equal("Home", DesktopApp);
        Assert.NotSame(before, windows.Desktop);
        Assert.Equal("Other", Assert.Single(windows.Windows).App!.Name);
        Assert.Equal(["Home stopped, and was started again."], Said);
    }

    [Fact]
    public void OneThatCrashesThreeTimesGivesWayToTheSystemsOwn()
    {
        Start();
        apps.OpenApp("Other", root, output);
        shell.ChooseDesktop(PathOf("Cards"));
        Frames();
        Assert.Equal("Cards", DesktopApp);
        Assert.DoesNotContain(apps.Running, app => app.Bundle.Name == "Home");

        for (var crash = 0; crash < 3; crash++)
            CrashDesktop();

        Assert.Equal("Home", DesktopApp);
        Assert.Equal(PathOf("Home"), shell.ChosenDesktop);
        Assert.Equal("Other", Assert.Single(windows.Windows).App!.Name);
        Assert.Equal("Cards couldn't show the desktop, so Home does.", Said[0]);
        Assert.Equal(3, Said.Length);
    }

    [Theory]
    [InlineData("Home", "Shelf")]
    [InlineData("Shelf", "Home")]
    public void OneOfTheSystemsOwnThatKeepsStoppingIsLeftOut(string name, string other)
    {
        Start();
        for (var crash = 0; crash < 3; crash++)
        {
            End(name, EndingKind.Crashed);
            Frames();
        }

        Assert.Equal([other], apps.Running.Select(app => app.Bundle.Name));
        Assert.Equal($"{name} kept stopping, and wasn't started again.", Said[0]);

        Frames(50);
        Assert.Equal(3, Said.Length);
    }

    [Theory]
    [InlineData(EndingKind.Quit)]
    [InlineData(EndingKind.Killed)]
    public void OneThatSomeoneEndsComesBackWithNothingSaidHoweverOften(EndingKind kind)
    {
        Start();
        for (var time = 0; time < 5; time++)
        {
            End("Home", kind);
            End("Shelf", kind);
            Frames();
        }

        Assert.Equal("Home", DesktopApp);
        Assert.NotNull(windows.Panel);
        Assert.Empty(Said);
    }

    [Fact]
    public void ADesktopThatClosesItselfCountsAsStopping()
    {
        Start();
        apps.OpenApp("Home", root, output);
        for (var time = 0; time < 3; time++)
        {
            windows.Raise(windows.Desktop!);
            Frame(Control('l'));
            Frames();
        }

        Assert.Null(windows.Desktop);
        Assert.Equal("Home kept stopping, and wasn't started again.", Said[0]);
    }

    [Theory]
    [InlineData("""foundation.ui.onShow(function() end)""")]
    [InlineData("""error("no")""")]
    [InlineData("""foundation.ui.open("main.uix")""")]
    public void OneThatGivesNoDesktopIsReplacedAtOnce(string script)
    {
        Write("Cards", script);
        Start();

        shell.ChooseDesktop(PathOf("Cards"));
        Frames(8);

        Assert.Equal("Home", DesktopApp);
        Assert.Equal("Cards couldn't show the desktop, so Home does.", Said[0]);
    }

    [Fact]
    public void ASecondDesktopIsTurnedDownAndTheFirstStays()
    {
        Write("Cards", """foundation.ui.onShow(function() foundation.ui.open("desktop.uix") foundation.ui.open("desktop.uix") end)""");
        Start();

        shell.ChooseDesktop(PathOf("Cards"));
        Frames();

        Assert.Equal("Cards", DesktopApp);
        Assert.Empty(windows.Windows);
        Assert.Contains(output.All, line => line.Contains("Cards has the desktop already, and there's only one", StringComparison.Ordinal));
    }

    [Fact]
    public void AnAlertAskedOnTheDesktopGoesBackThere()
    {
        Write("Home", """
            foundation.ui.onShow(function()
              foundation.ui.open("desktop.uix"):on("crash", function() foundation.ui.alert({ title = "Well?" }) end)
            end)
            """);
        Start();
        apps.OpenApp("Other", root, output);
        windows.Raise(windows.Desktop!);

        Frame(Control('k'));
        Assert.True(windows.Front!.IsAlert);
        Frame(new KeyPress(DesktopKey.Enter));

        Assert.Same(windows.Desktop, windows.Front);
    }

    [Fact]
    public void OneThatWasDeletedIsReplacedOnceItStops()
    {
        Start();
        shell.ChooseDesktop(PathOf("Cards"));
        Frames();
        Directory.Delete(PathOf("Cards"), recursive: true);
        Frames();
        Assert.Equal("Cards", DesktopApp);

        End("Cards", EndingKind.Quit);
        Frames(8);

        Assert.Equal("Home", DesktopApp);
        Assert.Equal(["Cards couldn't show the desktop, so Home does."], Said);
    }

    [Fact]
    public void AnAppThatsOpenAlreadyKeepsItsWindowsAsItGetsAndLosesTheDesktop()
    {
        Start();
        apps.OpenApp("Cards", root, output);
        var process = Process("Cards");

        shell.ChooseDesktop(PathOf("Cards"));
        Frames();
        Assert.Equal("Cards", DesktopApp);
        Assert.Same(process, Process("Cards"));
        Assert.True(process.IsKept);

        shell.ChooseDesktop(PathOf("Home"));
        Frames();
        Assert.Equal("Home", DesktopApp);
        Assert.False(process.IsKept);
        Assert.Equal("Cards", Assert.Single(windows.Windows).App!.Name);
    }

    [Fact]
    public void OpeningTheDesktopsAppShowsAWindow()
    {
        Start();

        Assert.True(appWindows.OpenOrRaise("Home", root, output));
        Frames();
        Assert.Equal("Home", Assert.Single(windows.Windows).App!.Name);

        appWindows.OpenOrRaise("Home", root, output);
        Assert.Single(windows.Windows);
    }

    [Fact]
    public void ComingBackToTheDesktopHasItsAppLookAgain()
    {
        Write("Home", Both + """
             foundation.desktop.onChange(function(what) print("heard " .. what) end)
            """, more: "desktop=\"true\" needs=\"system\"");
        Start();
        var before = output.All.Count(line => line == "heard apps");
        Frames();
        Assert.Equal(before, output.All.Count(line => line == "heard apps"));

        shell.Start();
        Frames();

        Assert.Equal(before + 1, output.All.Count(line => line == "heard apps"));
    }

    [Fact]
    public void AltTabReachesTheDesktopAfterTheLastWindow()
    {
        Start();
        apps.OpenApp("Other", root, output);
        apps.OpenApp("Cards", root, output);
        Frames();
        KeyPress next = new(DesktopKey.Tab, Alt: true), back = new(DesktopKey.Tab, Alt: true, Shift: true);

        List<string> seen = [];
        foreach (var key in (KeyPress[])[next, next, next, back, back, back])
        {
            Frame(key);
            seen.Add(windows.Front!.App!.Name);
        }

        Assert.Equal(["Other", "Home", "Cards", "Home", "Other", "Cards"], seen);
    }

    [Fact]
    public void TheDesktopHasItsMenusWithNoWayToCloseIt()
    {
        Start();
        Frame(Control('w'));
        Frame(Control('m'));
        Frames();

        Assert.Equal("Home", DesktopApp);
        Assert.Empty(windows.Minimized);
        Assert.Empty(Said);
    }

    [Fact]
    public void NamesOnTheDesktopAreOnADarkPlate()
    {
        Start();
        RecordingPainter painter = new();

        session.Draw(painter);

        var one = painter.Texts.First(text => text.Text == "One");
        Assert.Equal(Color.White, one.Color);
        Assert.Contains(painter.Fills, fill => fill.Paint == new Paint(DesktopLook.BarePlate) && fill.Area.Contains(one.X, one.Y));
    }

    private InterfaceView Running => windows.Above!.View;

    private string Note => Running.TextOf((LabelledElement)Running.Document.Find("note")!);

    private string[] Listed => [.. Running.ItemsOf((ItemsElement)Running.Document.Find("apps")!).Select(item => $"{item.Text} {item.Detail}".Trim())];

    private void Choose(string name)
    {
        var list = (ItemsElement)Running.Document.Find("apps")!;
        Running.Focus(list);
        Frame(new KeyPress(DesktopKey.Home));
        while (Running.ItemsOf(list)[Running.ChosenIn(list)!.Value].Text != name)
            Frame(new KeyPress(DesktopKey.Down));
    }

    private void Press(string button)
    {
        Running.Focus(Running.Document.Find(button)!);
        Frame(new KeyPress(DesktopKey.Character, ' '));
        Frames();
    }

    [Fact]
    public void RunningAppsListsWhatsOpenAndEndsTheOneInFront()
    {
        Start();
        apps.OpenApp("Other", root, output);
        Frames();

        Frame(runningApps);
        Frame(runningApps);

        Assert.Equal(["Home Desktop", "Other", "Shelf Panel"], Listed.Order());
        Assert.Equal("Changes that aren't saved are lost.", Note);

        Press("quit");
        Assert.Equal(["Home Desktop", "Shelf Panel"], Listed.Order());
        Assert.Empty(windows.Windows);
        Assert.Empty(Said);
    }

    [Fact]
    public void RunningAppsSaysWhatEndingAPartMeans()
    {
        Start();
        Frame(runningApps);
        Choose("Shelf");
        Assert.Equal("Starts again by itself.", Note);
        Choose("Home");
        Assert.Equal("Starts again by itself.", Note);

        appWindows.OpenOrRaise("Home", root, output);
        Frames();
        Assert.Equal("Starts again by itself, without its windows.", Note);

        Press("quit");
        Assert.Equal("Home", DesktopApp);
        Assert.Empty(windows.Windows);
        Assert.Equal(["Home Desktop", "Shelf Panel"], Listed.Order());
    }

    [Fact]
    public void RestartingTheDesktopBringsBackWhatWasLeftOut()
    {
        Start();
        apps.OpenApp("Other", root, output);
        for (var crash = 0; crash < 3; crash++)
        {
            End("Home", EndingKind.Crashed);
            End("Shelf", EndingKind.Crashed);
            Frames();
        }

        Assert.Null(windows.Desktop);
        Assert.Null(windows.Panel);

        Frame(runningApps);
        Press("restart");

        Assert.Equal("Home", DesktopApp);
        Assert.NotNull(windows.Panel);
        Assert.Equal("Other", Assert.Single(windows.Windows).App!.Name);
    }

    [Theory]
    [InlineData(DesktopKey.Escape)]
    [InlineData(DesktopKey.Enter)]
    public void RunningAppsClosesWithNothingEnded(DesktopKey key)
    {
        Start();
        apps.OpenApp("Other", root, output);
        Frames();
        Frame(runningApps);
        Frame(new KeyPress(DesktopKey.Tab, Alt: true));
        Assert.Same(windows.Above, windows.Front);

        Frame(new KeyPress(key));
        Frames();

        Assert.Null(windows.Above);
        Assert.Equal(3, apps.Running.Count());
        Assert.Equal("Other", windows.Front!.App!.Name);
    }

    [Fact]
    public void RunningAppsOpensOverAMenuAndAnAlert()
    {
        Start();
        apps.OpenApp("Other", root, output);
        appWindows.Dialogs.ShowAlert(null, "Well?", "", ["Yes", "No"], cancel: 1);
        Frame(new KeyPress(DesktopKey.F10));

        Frame(runningApps);
        Assert.Same(windows.Above, windows.Front);
        Assert.False(session.IsFinished);

        Frame(new KeyPress(DesktopKey.Escape));
        Assert.Equal("Well?", windows.Front!.View.TextOf((LabelledElement)windows.Front.View.Document.Find("heading")!));
    }

    private static string Asks(DesktopWindow question, string name = "heading") =>
        question.View.TextOf((LabelledElement)question.View.Document.Find(name)!);

    private void Wait(double seconds)
    {
        for (var passed = 0.0; passed < seconds; passed += 0.25)
        {
            now += TimeSpan.FromSeconds(0.23);
            Frame();
        }
    }

    private void Choose(ShellKind kind)
    {
        shell.ChooseShell(kind);
        Frames();
    }

    [Fact]
    public void ChoosingAShellChangesItAtOnceAndKeepsTheWindows()
    {
        Start();
        apps.OpenApp("Other", root, output);
        Frames();
        var other = windows.Front!;
        var place = other.Area;

        Choose(ShellKind.Taskbar);

        Assert.Equal("Bar", windows.Panel!.App!.Name);
        Assert.Equal("Home", DesktopApp);
        Assert.Same(other, Assert.Single(windows.Windows));
        Assert.Equal("Keep Taskbar?", Asks(windows.Above!));
        Assert.Equal("Dock comes back in 15 seconds.", Asks(windows.Above!, "message"));

        Frame(new KeyPress(DesktopKey.Tab), new KeyPress(DesktopKey.Character, ' '));
        Frames();
        Assert.Null(windows.Above);
        Wait(20);
        Assert.Equal(ShellKind.Taskbar, shell.Shell);

        // Back again, it's where it was.
        Choose(ShellKind.Dock);
        Assert.Equal(place, other.Area);
        Assert.Equal("Shelf", windows.Panel!.App!.Name);
        Assert.Equal("Keep Dock?", Asks(windows.Above!));
        Assert.Empty(Said);
    }

    [Theory]
    [InlineData(DesktopKey.Enter)]
    [InlineData(DesktopKey.Escape)]
    [InlineData(null)]
    public void NotKeepingAShellBringsBackTheOneBefore(DesktopKey? key)
    {
        Start();
        apps.OpenApp("Other", root, output);
        Choose(ShellKind.Taskbar);
        if (key is { } answer)
        {
            Frame(new KeyPress(answer));
        }
        else
        {
            Wait(13.9);
            Assert.Equal("Dock comes back in 1 second.", Asks(windows.Above!, "message"));
            Wait(1.5);
        }

        Frames();
        Assert.Null(windows.Above);
        Assert.Equal(ShellKind.Dock, shell.Shell);
        Assert.Equal("Shelf", windows.Panel!.App!.Name);
        Assert.Equal("Other", Assert.Single(windows.Windows).App!.Name);
        Assert.Empty(output.All);
        Assert.Empty(Said);
    }

    [Fact]
    public void ChoosingTheOneBeforeWhileItAsksAnswersIt()
    {
        Start();
        Choose(ShellKind.Taskbar);
        Choose(ShellKind.Dock);

        Assert.Null(windows.Above);
        Wait(20);
        Assert.Equal(ShellKind.Dock, shell.Shell);
    }

    [Fact]
    public void TheQuestionWaitsForRunningAppsAndRunningAppsForTheQuestion()
    {
        Start();
        Frame(runningApps);
        shell.ChooseShell(ShellKind.Taskbar);
        Wait(20);
        Assert.NotNull(Running.Document.Find("apps"));

        Frame(new KeyPress(DesktopKey.Escape));
        Frames();
        Assert.Equal("Keep Taskbar?", Asks(windows.Above!));
        Frame(runningApps);
        Assert.Equal("Keep Taskbar?", Asks(windows.Above!));
    }

    [Theory]
    [InlineData("Home")]
    [InlineData("Bar")]
    public void APartThatKeepsStoppingInTaskbarBringsDockBackWithTheWindows(string name)
    {
        Start();
        apps.OpenApp("Other", root, output);
        Choose(ShellKind.Taskbar);
        for (var crash = 0; crash < 3; crash++)
        {
            End(name, EndingKind.Crashed);
            Frames();
        }

        Assert.Equal(ShellKind.Dock, shell.Shell);
        Assert.Null(windows.Above);
        Assert.Equal("Home", DesktopApp);
        Assert.Equal("Shelf", windows.Panel!.App!.Name);
        Assert.Equal("Other", Assert.Single(windows.Windows).App!.Name);
        Assert.Equal($"{name} kept stopping, so Dock is back.", Said[0]);
        Assert.DoesNotContain(apps.Running, app => app.Bundle.Name == "Bar");
    }

    [Fact]
    public void RunningAppsGoesBackToDockWithNothingAsked()
    {
        Start();
        Frame(runningApps);
        Assert.Null(Running.Document.Find("goBack"));
        Frame(new KeyPress(DesktopKey.Escape));

        Choose(ShellKind.Taskbar);
        Frame(new KeyPress(DesktopKey.Tab), new KeyPress(DesktopKey.Character, ' '));
        Frame(runningApps);
        Press("goBack");

        Assert.Equal(ShellKind.Dock, shell.Shell);
        Assert.Null(windows.Above);
        Assert.Equal("Shelf", windows.Panel!.App!.Name);
    }

    [Fact]
    public void RunningAppsLocksTheScreenAndPartsAreStillLookedAfter()
    {
        Start();
        Frame(runningApps);
        Press("lock");
        Frames();
        Assert.True(session.IsCovered);
        Assert.Null(windows.Above);

        // An app goes on running, and so does what starts it again.
        var home = apps.Running.First(app => app.Bundle.Name == "Home").Process;
        apps.Supervisor.End(home, EndingKind.Crashed, "It crashed.");
        Frames();
        Assert.True(session.IsCovered);
        Assert.Equal("Home", DesktopApp);

        Frame(new KeyPress(DesktopKey.Character, ' '));
        Assert.False(session.IsCovered);
    }

    [Fact]
    public void ThePanelInTheBarHearsWhichWindowIsInFront()
    {
        Start();
        Choose(ShellKind.Taskbar);
        Frame(new KeyPress(DesktopKey.Tab), new KeyPress(DesktopKey.Character, ' '));
        apps.OpenApp("Other", root, output);
        Frames();
        apps.OpenApp("Cards", root, output);
        Frames();
        Assert.Equal(["Other", "Cards*"], InBar());

        // An alert about a window isn't one of them, and the window it's about is still in front.
        appWindows.Dialogs.ShowAlert(windows.Front!.App, "Well?", "", ["Yes"], cancel: 0);
        Frames();
        Assert.Equal(["Other", "Cards*"], InBar());

        Frame(new KeyPress(DesktopKey.Escape));
        windows.Raise(windows.Desktop!);
        Frames();
        Assert.Equal(["Other", "Cards"], InBar());

        string[] InBar()
        {
            var view = windows.Panel!.View;
            return [.. view.ItemsOf((ShelfElement)view.Document.Find("shelf")!).Select(item => item.Text + (item.IsFront ? "*" : ""))];
        }
    }

    private sealed class Lines : IShellOutput
    {
        public List<string> All { get; } = [];

        public void WriteLine(string text) => All.Add(text);

        public void Clear() => All.Clear();
    }
}
