using Rhodium.Desktop;
using Rhodium.Desktop.Drawers;
using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Editing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Notifications;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Windows;
using Rhodium.Interface.Documents;

namespace Rhodium.Tests.Drawers;

/// <summary>What opens beside the windows, with the windows, the menus, and the panel around it.</summary>
public sealed class DrawerSessionTests
{
    private readonly WindowManager windows = new();
    private readonly NotificationCenter notifications = new(() => new DateTime(2026, 12, 29, 15, 42, 0));
    private readonly Clipboard clipboard = new();
    private readonly List<string> events = [];
    private readonly DesktopSession session;
    private readonly DesktopApp app;
    private readonly DesktopApp other;
    private TimeSpan now;

    public DrawerSessionTests()
    {
        session = new DesktopSession(1000, 800, windows, new DesktopLook(new Appearance()), TestDialogs.For(windows), clipboard, notifications: notifications);
        app = App("A");
        other = App("B");
        Update();
    }

    private (int X, int Y) Bell => (session.Menus.Titles[^1].X + 5, 5);

    private DesktopApp App(string name) => new(name) { Quit = () => events.Add($"{name} quit") };

    private DesktopWindow Open(string contents, DesktopApp? owner = null, string title = "A", bool isAlert = false, Action? pressed = null)
    {
        DesktopWindow window = new(title, new InterfaceView(InterfaceReader.Parse($"<Interface>{contents}</Interface>"), new FakeTypeface()))
        {
            App = owner ?? app,
            IsAlert = isAlert,
            Reported = happened =>
            {
                events.Add($"{title}: {happened.Name}");
                if (happened.Kind == ViewEventKind.Pressed)
                    pressed?.Invoke();
            },
            Closed = () => events.Add($"{title} closed"),
        };
        windows.Open(window);
        return window;
    }

    private DesktopWindow OpenWindow(Action? pressed = null) => Open(
        """<Window width="200" height="100"/><Button name="go" x="0" y="0" width="200" height="100"/>""", title: "Window", pressed: pressed);

    private DesktopWindow OpenDrawer(string edge = "right", string contents = """<Button name="in" x="0" y="0" width="100"/>""") =>
        Open($"""<Drawer width="300" edge="{edge}"/>{contents}""", title: "Drawer");

    private bool Update(int x = 500, int y = 400, bool isDown = false, params KeyPress[] keys)
    {
        now += TimeSpan.FromMilliseconds(20);
        return session.Update(new DesktopInput(x, y, isDown, keys, now));
    }

    private void Arrive()
    {
        for (var frame = 0; frame < 12; frame++)
            Update();
    }

    private void Click((int X, int Y) at)
    {
        Update(at.X, at.Y, isDown: true);
        Update(at.X, at.Y);
    }

    private void Press(DesktopKey key, char character = '\0', bool control = false, bool alt = false) =>
        Update(keys: new KeyPress(key, character, Control: control, Alt: alt));

    [Fact]
    public void TheBellOpensTheHistoryAndClosesIt()
    {
        notifications.Send("A", null, "hello");
        Click(Bell);
        Assert.IsType<HistoryDrawer>(session.Drawer.Content);
        Assert.False(notifications.HasUnseen);
        Arrive();
        Assert.Equal(new Rect(700, 23, 300, 777), session.Drawer.Area);

        Click(Bell);
        Assert.Null(session.Drawer.Content);
        Arrive();
        Assert.Null(session.Drawer.Leaving);
    }

    [Fact]
    public void TheKeyboardReachesTheBell()
    {
        Update(keys: [new(DesktopKey.F10), new(DesktopKey.Left), new(DesktopKey.Enter)]);
        Assert.IsType<HistoryDrawer>(session.Drawer.Content);

        Press(DesktopKey.Escape);
        Assert.Null(session.Drawer.Content);
    }

    [Fact]
    public void ADrawerSlidesInAndOnlyThenAnswersTheMouse()
    {
        OpenDrawer();
        Update();
        Update();
        var (start, _) = (session.Drawer.Area.X, 0);
        Assert.InRange(start, 701, 1000);
        Click((session.Drawer.Area.X + 5, 30));
        Assert.Empty(events);

        Arrive();
        Assert.Equal(700, session.Drawer.Area.X);
        Click((705, 30));
        Assert.Equal(["Drawer: in"], events);
        Assert.NotNull(session.Drawer.Content);
    }

    [Fact]
    public void WithoutMotionItsThereAtOnce()
    {
        session.Show(new DesktopLook(new Appearance { HasMotion = false }), null);
        OpenDrawer("left");
        Update();

        Assert.Equal(new Rect(0, 23, 300, 777), session.Drawer.Area);
        Press(DesktopKey.Escape);
        Assert.Null(session.Drawer.Leaving);
    }

    [Fact]
    public void AClickOutsideClosesItAndStillDoesItsJob()
    {
        OpenWindow();
        OpenDrawer();
        Arrive();
        var window = windows.Front!;

        Click((window.Content.X + 5, window.Content.Y + 5));

        Assert.Equal(["Window: go", "Drawer closed"], events);
        Assert.Null(session.Drawer.Content);
    }

    // The click is outside the drawer, but it isn't to open a second one in the place of the first.
    [Fact]
    public void TheButtonThatOpenedItClosesIt()
    {
        DesktopWindow? drawer = null;
        var window = OpenWindow(() =>
        {
            if (drawer is not null && windows.IsOpen(drawer))
                windows.Close(drawer);
            else
                drawer = OpenDrawer();
        });
        Update();
        var button = (window.Content.X + 5, window.Content.Y + 5);

        Click(button);
        Update();
        Assert.NotNull(session.Drawer.Content);
        Arrive();
        Click(button);
        Update();
        Assert.Null(session.Drawer.Content);
    }

    [Fact]
    public void ThereIsOneAtATime()
    {
        var first = OpenDrawer();
        Arrive();
        var second = OpenDrawer("left");
        Update();
        Assert.False(windows.IsOpen(first));
        Assert.Equal(second, windows.Drawer);

        Click(Bell);
        Assert.IsType<HistoryDrawer>(session.Drawer.Content);
        Assert.False(windows.IsOpen(second));

        OpenDrawer();
        Update();
        Assert.IsType<AppDrawer>(session.Drawer.Content);
    }

    [Fact]
    public void TheAppHearsThatItsClosingButHasNoSay()
    {
        var asked = 0;
        DesktopWindow drawer = new("Drawer", new InterfaceView(InterfaceReader.Parse("""<Interface><Drawer width="300"/></Interface>"""), new FakeTypeface()))
        {
            Closing = () =>
            {
                asked++;
                return false;
            },
        };
        windows.Open(drawer);
        Update();

        Press(DesktopKey.Escape);

        Assert.Equal((1, false), (asked, windows.IsOpen(drawer)));
    }

    [Fact]
    public void ItHasTheKeyboardAndGivesItBack()
    {
        Open("""<Window width="200" height="100"/><TextField name="behind" x="0" y="0" width="100"/>""", title: "Window");
        var behind = windows.Front!.View;
        behind.Focus(behind.Document.Find("behind")!);
        var drawer = OpenDrawer(contents: """<TextField name="field" x="0" y="0" width="100"/>""");
        Arrive();
        clipboard.Text = "pasted";

        Update(keys: [new(DesktopKey.Tab), new(DesktopKey.Character, 'v', Control: true)]);
        Assert.Equal("pasted", Text(drawer.View, "field"));

        Update(keys: [new(DesktopKey.Character, 'w', Control: true), new(DesktopKey.Character, 'x')]);
        Assert.Equal("x", Text(behind, "behind"));
        Assert.True(windows.IsOpen(windows.Front!));

        static string Text(InterfaceView view, string name) => view.TextOf((LabelledElement)view.Document.Find(name)!);
    }

    [Fact]
    public void AnAlertIsOverItAndIsAnsweredFirst()
    {
        OpenDrawer();
        Arrive();
        Open("""<Window width="700" height="100"/><Button name="no" x="0" y="0" width="700" keys="Escape"/>""", isAlert: true, title: "Alert");
        Update();
        events.Clear();

        Press(DesktopKey.Escape);
        Assert.Equal(["Alert: no"], events);
        var alert = windows.Front!;
        Click((alert.Area.Right - 5, alert.Content.Y + 5));
        Assert.Equal(["Alert: no", "Alert: no"], events);
        Assert.NotNull(session.Drawer.Content);

        windows.Close(alert);
        Press(DesktopKey.Escape);
        Assert.Null(session.Drawer.Content);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GoingToAnotherWindowOrLeavingClosesIt(bool isLeaving)
    {
        OpenWindow();
        OpenWindow();
        OpenDrawer();
        Arrive();

        if (isLeaving)
            Update(keys: new KeyPress(DesktopKey.Character, 'q', Control: true, Shift: true));
        else
            Press(DesktopKey.Tab, alt: true);

        Assert.Null(windows.Drawer);
        Assert.Null(session.Drawer.Content);
    }

    [Fact]
    public void AStatusItemsControlsOpenUnderIt()
    {
        var item = Open("""<StatusItem title="96 MB" width="268" height="80"/><Button name="free" x="0" y="0" width="100"/>""", other, "96 MB");
        Update();
        var title = session.Menus.Titles[^2];

        Click((title.X + 3, 5));
        Assert.Equal(title.Right, session.Drawer.Area.Right);
        Assert.True(session.Drawer.HasArrived);
        Click((session.Drawer.Area.X + 5, session.Drawer.Area.Y + 5));
        Assert.Equal(["96 MB: free"], events);

        // It may have no window, so its menu is how it's quit.
        Assert.Equal(["Rh", "B"], session.Menus.Menus.Select(menu => menu.Title));
        Press(DesktopKey.Character, 'q', control: true);
        Assert.Contains("B quit", events);

        windows.Close(item);
        Update();
        Assert.Null(session.Drawer.Content);
        Assert.Single(session.Menus.Items);
    }

    [Fact]
    public void AClickOnTheItemAgainClosesWhatsUnderIt()
    {
        var item = Open("""<StatusItem title="m" width="268" height="80"/><Text x="0" y="0" width="100"/>""", other, "m");
        Update();
        var at = (session.Menus.Titles[^2].X + 3, 5);

        Click(at);
        Assert.NotNull(session.Drawer.Content);
        Click(at);
        Assert.Null(session.Drawer.Content);
        Assert.True(windows.IsOpen(item));
    }

    [Fact]
    public void AStatusItemsMenuDropsDownWithAWayToQuit()
    {
        Open("""<StatusItem title="m"/><Menu title="More"><MenuItem name="one" title="One"/></Menu>""", other, "m");
        Update();
        var title = session.Menus.Titles[^2];

        Click((title.X + 3, 5));
        Assert.Equal(["One", "", "Quit B"], session.Menus.Open[0].Lines.Select(line => line.Title));
        Press(DesktopKey.Down);
        Press(DesktopKey.Enter);
        Assert.Equal(["m: one"], events);
    }

    [Fact]
    public void AStatusItemWithNothingToOpenIsAButton()
    {
        var item = Open("""<StatusItem name="lamp" title="Lamp"/>""", other, "Lamp");
        Update();
        Click((session.Menus.Titles[^2].X + 3, 5));
        Assert.Equal(["Lamp: lamp"], events);

        windows.Rename(item, "A much longer lamp");
        Update();
        Assert.Equal("A much longer lamp", session.Menus.Items[0].Title);
        Assert.Equal(session.Menus.ClockArea.X - 5, session.Menus.Titles[^2].Right);
    }

    [Fact]
    public void ItemsThereIsNoRoomForGoFirstAndTheBellGoesLast()
    {
        for (var index = 0; index < 60; index++)
            Open($"""<StatusItem name="i" title="Item {index}"/>""", other, $"Item {index}");
        Update();

        Assert.False(session.Menus.Titles[^1].IsEmpty);
        Assert.False(session.Menus.Titles[^2].IsEmpty);
        Assert.True(session.Menus.Titles[session.Menus.Menus.Count].IsEmpty);

        // The keyboard goes past the ones that aren't there.
        for (var press = 0; press < 80; press++)
            Update(keys: press == 0 ? new KeyPress(DesktopKey.F10) : new KeyPress(DesktopKey.Right));
        Assert.True(session.Menus.IsOpen);
    }

    [Fact]
    public void TheClockIsOnlyAClock()
    {
        Assert.Equal("Tue 3:42 PM", session.Menus.Clock);
        Click((session.Menus.ClockArea.X + 5, 5));
        Assert.False(session.Menus.IsOpen);
        Assert.Null(session.Drawer.Content);
    }

    [Fact]
    public void AToastIsOverEverythingButTheMenusAndAClickGoesThroughIt()
    {
        var window = Open("""<Window width="900" height="700"/><Button name="go" x="0" y="0" width="900" height="700"/>""", title: "Window");
        notifications.Send("B", null, "Something happened.");
        Update();
        RecordingPainter painter = new();
        session.Draw(painter);
        Assert.Contains(painter.Texts, text => text.Text == "Something happened.");

        Assert.True(window.Content.Contains(730, 80));
        Click((730, 80));
        Assert.Equal(["Window: go"], events);
        Assert.NotNull(notifications.Toast);
    }
}
