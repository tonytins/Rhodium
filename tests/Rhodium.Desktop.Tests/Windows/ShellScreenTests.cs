using Rhodium.Desktop;
using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Editing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Views.Controls;
using Rhodium.Desktop.Windows;
using Rhodium.Interface;
using Rhodium.Interface.Documents;

namespace Rhodium.Tests.Windows;

public sealed class ShellScreenTests
{
    private readonly WindowManager windows = new();
    private readonly List<ViewEvent> events = [];
    private readonly DesktopSession session;

    public ShellScreenTests() =>
        session = new DesktopSession(1000, 800, windows, new DesktopLook(new Appearance()), TestDialogs.For(windows), new Clipboard());

    private DesktopWindow Open(string document, DesktopApp? app = null, bool isAlert = false, Func<bool>? closing = null)
    {
        DesktopWindow window = new("Thing", new InterfaceView(InterfaceReader.Parse($"<Interface>{document}</Interface>"), new FakeTypeface()))
        {
            App = app,
            IsAlert = isAlert,
            Closing = closing,
            Reported = events.Add,
        };
        windows.Open(window);
        Update();
        return window;
    }

    private DesktopWindow OpenScreen(DesktopApp? app = null) => Open("""
        <Shell style="s"/><Style name="s" backgroundColor="#102030"/><Menu title="Cards"><MenuItem name="go" title="Go" shortcut="Ctrl+G"/></Menu>
        <Region name="all" x="0" y="0" right="0" bottom="0" frame="false"/>
        """, app);

    private DesktopWindow OpenWindow(DesktopApp? app = null, bool isAlert = false) => Open("""<Window width="200" height="100"/>""", app, isAlert);

    private void Update(int x = 0, int y = 0, bool isDown = false, params KeyPress[] keys) =>
        session.Update(new DesktopInput(x, y, isDown, keys, TimeSpan.FromSeconds(1)));

    private static readonly KeyPress altTab = new(DesktopKey.Tab, Alt: true);

    [Fact]
    public void ItHasTheWholeScreenAndItsControlsKeepClearOfTheMenuBar()
    {
        var screen = OpenScreen();

        Assert.Equal(new Rect(0, 0, 1000, 800), screen.Area);
        Assert.Equal(new Rect(0, DesktopLook.MenuBarHeight, 1000, 800 - DesktopLook.MenuBarHeight), screen.Content);
        Assert.Contains(events, happened => happened is { Name: "all", Kind: ViewEventKind.Resized });
    }

    [Fact]
    public void ItsControlsKeepClearOfThePanelAsItComesAndGoes()
    {
        var screen = OpenScreen();
        InterfaceView view = new(InterfaceReader.Parse("""<Interface><Panel/><Shelf name="shelf"/></Interface>"""), new FakeTypeface());
        view.SetItems((ShelfElement)view.Document.Find("shelf")!, [new ShelfItem("One", "One")]);
        DesktopWindow panel = new("Panel", view);

        windows.Open(panel);
        Update();
        Assert.True(screen.Content.Bottom <= panel.Area.Y);
        Assert.Equal(800, screen.Area.Bottom);

        windows.Close(panel);
        Update();
        Assert.Equal(800, screen.Content.Bottom);
    }

    [Fact]
    public void ItTakesTurnsWithWindows()
    {
        var before = OpenWindow();
        var screen = OpenScreen();
        Assert.Same(screen, windows.At(before.Area.X + 5, before.Area.Y + 5));

        Update(keys: altTab);
        Assert.Same(before, windows.Front);
        Assert.Same(before, windows.At(before.Area.X + 5, before.Area.Y + 5));

        Update(keys: altTab);
        Assert.Same(screen, windows.Front);
    }

    [Fact]
    public void ItsAlertsStayOverIt()
    {
        DesktopApp app = new("Cards") { Quit = () => { } };
        var screen = OpenScreen(app);
        var alert = OpenWindow(app, isAlert: true);

        windows.Raise(screen);

        Assert.Same(alert, windows.Front);
    }

    [Fact]
    public void ItsMenusAndTheStandardOnesWork()
    {
        var screen = OpenScreen();

        Update(keys: new KeyPress(DesktopKey.Character, 'g', Control: true));
        Assert.Contains(events, happened => happened is { Name: "go", Kind: ViewEventKind.Pressed });

        Update(keys: new KeyPress(DesktopKey.Character, 'm', Control: true));
        Assert.Contains(screen, windows.Minimized);
        windows.Raise(screen);
        Update();
        Assert.Equal(new Rect(0, 0, 1000, 800), screen.Area);

        Update(keys: new KeyPress(DesktopKey.Character, 'w', Control: true));
        Assert.False(windows.IsOpen(screen));
    }

    [Fact]
    public void ItCantBeMovedOrClosedByTheMouse()
    {
        var screen = OpenScreen();
        var (area, room) = (screen.Area, screen.Content);

        Update(keys: new KeyPress(DesktopKey.Right, Control: true, Alt: true));
        Update(keys: new KeyPress(DesktopKey.Right, Control: true, Alt: true, Shift: true));
        Update(12, 30, isDown: true);
        Update(300, 300, isDown: true);
        Update(300, 300);

        Assert.True(windows.IsOpen(screen));
        Assert.Equal((area, room), (screen.Area, screen.Content));
    }

    [Fact]
    public void NothingUnderItIsDrawn()
    {
        var before = OpenWindow();
        OpenScreen();
        var after = OpenWindow();
        RecordingPainter painter = new();

        session.Draw(painter);

        Assert.Contains(painter.Fills, fill => fill.Area == new Rect(0, 0, 1000, 800) && fill.Paint.Top == new Color(0x10, 0x20, 0x30));
        Assert.DoesNotContain(painter.Fills, fill => fill.Area == before.Area.Inset(-1));
        Assert.Contains(painter.Fills, fill => fill.Area == after.Area.Inset(-1));
    }

    [Fact]
    public void AWindowAfterItOpensInTheMiddle()
    {
        OpenWindow();
        var alone = windows.Front!.Area;
        windows.Close(windows.Front);
        OpenScreen();

        Assert.Equal(alone, OpenWindow().Area);
    }

    [Theory]
    [InlineData("<Shell/>\n<Toolbar><Button name=\"a\" text=\"A\"/></Toolbar>", "line 2: A <Shell> has no frame, so it can't have a <Toolbar> or a <Sidebar>.")]
    [InlineData("<Shell width=\"100\"/>", "line 1: It's as big as the screen, so it can't have width.")]
    [InlineData("<Shell style=\"none\"/>", "line 1: There's no style called \"none\".")]
    [InlineData("<Shell/>\n<Window width=\"1\" height=\"1\"/>", "line 2: A document is for one thing, so it can't have a <Window> too.")]
    public void ADocumentThatMakesNoSenseIsRefused(string document, string problem) =>
        Assert.Equal(problem, Assert.Throws<InterfaceException>(() => InterfaceReader.Parse($"<Interface>{document}</Interface>")).Message);
}
