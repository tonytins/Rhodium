using Rhodium.Desktop;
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
using Rhodium.Shell;

namespace Rhodium.Tests.Lock;

public sealed class LockScreenTests : IDisposable
{
    private const string Document = """
        <Interface><Window width="300" height="200" resizable="true"/>
        <Toolbar><Button name="new" text="New" width="60"/></Toolbar>
        <TextField name="field" x="0" y="0" width="200"/>
        <Slider name="slider" x="0" y="50" width="200"/></Interface>
        """;

    private static readonly KeyPress Space = new(DesktopKey.Character, ' ');
    private static readonly KeyPress LockKeys = new(DesktopKey.Character, 'l', Control: true, Alt: true);

    private readonly string folder = Directory.CreateTempSubdirectory("rhodium-lock").FullName;
    private readonly WindowManager windows = new();
    private readonly List<string> problems = [];
    private readonly NotificationCenter notifications;
    private DateTime? time = new DateTime(2026, 12, 30, 15, 42, 10);
    private ScreenLock screenLock;
    private DesktopSession session;
    private TimeSpan now;

    public LockScreenTests()
    {
        notifications = new NotificationCenter(() => time);
        (screenLock, session) = Start(Path.Combine(AppContext.BaseDirectory, "lock.uix"));
    }

    public void Dispose() => Directory.Delete(folder, recursive: true);

    private (ScreenLock, DesktopSession) Start(string? document)
    {
        ScreenLock made = new(document, problems.Add);
        return (made, new DesktopSession(1000, 800, windows, new DesktopLook(new Appearance { HasMotion = false }), TestDialogs.For(windows, problems.Add), new Clipboard(),
            notifications: notifications, showRunningApps: () => problems.Add("running apps"), screenLock: made));
    }

    private DesktopWindow Open()
    {
        DesktopWindow window = new("Any", new InterfaceView(InterfaceReader.Parse(Document), new FakeTypeface())) { App = new DesktopApp("Any") { Quit = () => { } } };
        windows.Open(window);
        Update();
        window.View.Focus(window.View.Document.Find("field")!);
        return window;
    }

    private bool Update(params KeyPress[] keys) => Step(1, 500, 700, false, keys);

    private bool Step(double seconds, int x, int y, bool isDown, params KeyPress[] keys)
    {
        now += TimeSpan.FromSeconds(seconds);
        return session.Update(new DesktopInput(x, y, isDown, keys, now));
    }

    private RecordingPainter Draw()
    {
        RecordingPainter painter = new();
        session.Draw(painter);
        return painter;
    }

    private static string TextIn(DesktopWindow window) => window.View.TextOf((LabelledElement)window.View.Document.Find("field")!);

    [Fact]
    public void ItShowsTheTimeAndNothingElse()
    {
        Open();
        Assert.True(Update(LockKeys));

        Assert.True(session.IsCovered);
        Assert.Equal(["3:42 PM", "Wednesday, December 30", "Press Space to unlock"], Draw().Texts.Select(text => text.Text));
        Assert.Empty(problems);
        Assert.False(Update());

        time = time!.Value.AddMinutes(1);
        Assert.True(Update());
        Assert.Equal("3:43 PM", Draw().Texts[0].Text);

        // The hardware clock may never have been set.
        time = null;
        Assert.True(Update());
        Assert.Equal("Press Space to unlock", Assert.Single(Draw().Texts, text => text.Text.Length > 0).Text);
    }

    [Fact]
    public void OnlySpaceOpensIt()
    {
        var window = Open();
        Update(LockKeys);

        foreach (var key in Enum.GetValues<DesktopKey>())
        {
            Update(new KeyPress(key, 'q', Control: true, Shift: true), new KeyPress(key, 'l', Control: true, Alt: true), new KeyPress(key, 'a'));
            Assert.True(session.IsCovered);
        }

        Step(1, window.CloseButton.X + 3, window.CloseButton.Y + 3, isDown: true);
        Step(1, window.CloseButton.X + 3, window.CloseButton.Y + 3, isDown: false);
        Assert.Equal((true, false), (windows.IsOpen(window), session.IsFinished));
        Assert.Empty(problems);

        Assert.True(Update(Space));
        Assert.False(session.IsCovered);
        Assert.Equal("", TextIn(window));
        Assert.Contains(Draw().Texts, text => text.Text == "Any");
    }

    [Fact]
    public void ASpaceThatsHeldDoesNotGoOnToType()
    {
        var window = Open();
        Update(LockKeys);

        Step(0.1, 0, 0, false, Space);
        Step(0.5, 0, 0, false, Space);
        for (var repeat = 0; repeat < 10; repeat++)
            Step(0.1, 0, 0, false, Space);
        Step(0.1, 0, 0, false, new KeyPress(DesktopKey.Character, 'a'));
        Assert.Equal("a", TextIn(window));

        Step(0.8, 0, 0, false, Space);
        Assert.Equal("a ", TextIn(window));
    }

    [Fact]
    public void WhatWasBeingDraggedIsLetGo()
    {
        var window = Open();
        var (x, y) = (window.TitleBar.Right - 20, window.TitleBar.Y + 5);
        Step(1, x, y, isDown: true);
        Step(1, x + 50, y, isDown: true, LockKeys);
        var place = window.Area;

        // The button is still down when the desktop is back.
        Step(1, x + 100, y, isDown: true, Space);
        Step(1, x + 150, y, isDown: true);
        Step(1, x + 150, y, isDown: false);
        Assert.Equal(place, window.Area);
        Assert.True(windows.IsOpen(window));
    }

    [Fact]
    public void AMenuClosesAndAnAlertIsStillThere()
    {
        Open();
        Update(new KeyPress(DesktopKey.F10));
        Assert.NotEmpty(session.Menus.Open);
        screenLock.Lock();
        Update();
        Assert.Empty(session.Menus.Open);
        Update(Space);

        var answer = -1;
        var alert = TestDialogs.For(windows).ShowAlert(null, "Really?", "", ["Yes", "No"], 1, (button, _) => answer = button);
        Update();
        screenLock.Lock();
        Update();
        Update(new KeyPress(DesktopKey.Enter), new KeyPress(DesktopKey.Escape));
        Update(Space);
        Assert.Equal((-1, alert), (answer, windows.Front));
    }

    [Theory]
    [InlineData(ShellKind.Dock)]
    [InlineData(ShellKind.Taskbar)]
    public void TheSystemsMenuHasIt(ShellKind shell)
    {
        windows.Shell = shell;
        Update();
        var line = Assert.Single(session.Menus.Menus[0].Lines, line => line.Title == "Lock Screen");
        Assert.Equal("Ctrl+Alt+L", line.Shortcut.ToString());

        line.Chosen!();
        Update();
        Assert.True(session.IsCovered);
    }

    [Fact]
    public void WhatAppsSayWaitsInTheHistory()
    {
        notifications.Send("Before", null, "Showing");
        Update();
        Assert.NotNull(notifications.Toast);
        screenLock.Lock();
        Update();
        notifications.Send("After", null, "Not seen");
        Update();
        Assert.False(Update());
        Update(Space);
        Update();

        Assert.Null(notifications.Toast);
        Assert.True(notifications.HasUnseen);
        Assert.Equal(["After", "Before"], notifications.Kept.Select(one => one.App));
    }

    [Fact]
    public void AWindowThatOpensMeanwhileIsThereAfterwards()
    {
        screenLock.Lock();
        Update();
        var window = Open();
        Assert.True(session.IsCovered);
        Update(Space);
        Assert.True(window.IsPlaced);
        Assert.Equal(window, windows.Front);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("<Interface><Shell/><Text name=\"time\" x=\"0\" y=\"0\"/></Interface>")]
    [InlineData("<Interface><Window width=\"9\" height=\"9\"/><Text name=\"time\"/><Text name=\"date\"/><Text name=\"hint\"/></Interface>")]
    [InlineData("not a document")]
    public void ADocumentThatCannotBeReadChangesNothingThatMatters(string? document)
    {
        var path = $"{folder}/lock.uix";
        if (document is not null)
            File.WriteAllText(path, document);
        (screenLock, session) = Start(path);

        Update(LockKeys);
        Assert.Contains("lock.uix", Assert.Single(problems), StringComparison.Ordinal);
        Assert.Equal(["3:42 PM", "Wednesday, December 30", "Press Space to unlock"], Draw().Texts.Select(text => text.Text));
        Update(Space);
        Assert.False(session.IsCovered);
    }

    [Fact]
    public void AVisitStartsUnlocked()
    {
        screenLock.Lock();
        Update();
        session = new DesktopSession(1000, 800, windows, new DesktopLook(new Appearance()), TestDialogs.For(windows), new Clipboard(), screenLock: screenLock);
        Update();
        Assert.False(session.IsCovered);
    }

    [Fact]
    public void ItReadsOverAnyWallpaper()
    {
        Update(LockKeys);
        var painter = Draw();
        var shade = painter.Fills[^1];
        Assert.Equal(new Rect(0, 0, 1000, 800), shade.Area);
        foreach (var wallpaper in (Color[])[Color.Black, Color.White])
        {
            foreach (var text in painter.Texts)
                Assert.True(Contrast.Between(text.Color, Paint.Over(wallpaper, shade.Paint.Middle)) >= Contrast.ForText, $"{text.Text} on {wallpaper}");
        }
    }

    [Fact]
    public void TheCommandLocksOnlyADesktopThatShows()
    {
        LockCommand command = new(screenLock);
        Prompt output = new();
        CommandRegistry commands = new();

        command.Execute(new ShellContext(output, output, commands), []);
        Assert.False(screenLock.IsLocked);
        Assert.Contains("nothing to lock", Assert.Single(output.All), StringComparison.Ordinal);

        command.Execute(new ShellContext(output, output, commands) { HasConsole = false }, []);
        Assert.True(screenLock.IsLocked);
    }

    private sealed class Prompt : IShellOutput, IShellHost
    {
        public List<string> All { get; } = [];

        public void WriteLine(string text) => All.Add(text);

        public void Clear() => All.Clear();

        public void Halt()
        {
        }

        public void Reboot()
        {
        }

        public void Shutdown()
        {
        }
    }
}
