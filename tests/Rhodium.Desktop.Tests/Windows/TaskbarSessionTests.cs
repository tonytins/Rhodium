using Rhodium.Desktop;
using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Editing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Menus;
using Rhodium.Desktop.Shells;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Windows;
using Rhodium.Interface;
using Rhodium.Interface.Documents;

namespace Rhodium.Tests.Windows;

/// <summary>Windows, menus, and the system's bar with the desktop arranged as Taskbar, and going between that and Dock.</summary>
public sealed class TaskbarSessionTests
{
    private const string Tall = """
        <Interface><Window width="300" height="2000" resizable="true" minHeight="100"/><Button name="go" x="0" y="0" width="50"/></Interface>
        """;

    private const string WithToolbar = """
        <Interface><Window width="300" height="200" resizable="true"/>
        <Toolbar><Button name="new" text="New" width="60"/></Toolbar>
        <Menu role="file"><MenuItem name="save" title="Save" shortcut="Ctrl+S"/></Menu>
        <Menu title="Go"><MenuItem name="home" title="Home"/></Menu></Interface>
        """;

    private readonly WindowManager windows = new() { Shell = ShellKind.Taskbar };
    private readonly Dialogs dialogs;
    private readonly DesktopSession session;
    private readonly List<string> events = [];
    private TimeSpan now;

    public TaskbarSessionTests()
    {
        dialogs = TestDialogs.For(windows);
        session = new DesktopSession(1000, 800, windows, new DesktopLook(new Appearance { HasMotion = false }), dialogs, new Clipboard());
    }

    private DesktopWindow Open(string document = WithToolbar, string title = "Any")
    {
        DesktopWindow window = new(title, new InterfaceView(InterfaceReader.Parse(document), new FakeTypeface()))
        {
            App = new DesktopApp(title) { Quit = () => events.Add($"{title} quit") },
            Reported = happened => events.Add(happened.Name),
        };
        windows.Open(window);
        Update();
        return window;
    }

    private void Update(int x = 500, int y = 700, bool isDown = false, params KeyPress[] keys)
    {
        now += TimeSpan.FromSeconds(1);
        session.Update(new DesktopInput(x, y, isDown, keys, now));
    }

    private void Click(Rect place)
    {
        var (x, y) = (place.X + (place.Width / 2), place.Y + (place.Height / 2));
        Update(x, y, isDown: true);
        Update(x, y);
    }

    private void Press(params DesktopKey[] keys) => Update(keys: [.. keys.Select(key => new KeyPress(key))]);

    private void Change(ShellKind shell)
    {
        windows.Shell = shell;
        Update();
    }

    private static Rect TitleOf(DesktopWindow window, string title)
    {
        var index = window.Menus!.Shown.ToList().FindIndex(menu => menu.Title == title);
        return window.Menus.Titles[index].Offset(window.MenuRow.X, window.MenuRow.Y);
    }

    [Fact]
    public void AWindowHasItsTitleThenItsMenusThenItsToolbar()
    {
        var window = Open();

        Assert.Equal(window.TitleBar.Bottom, window.MenuRow.Y);
        Assert.Equal(window.MenuRow.Bottom, window.ToolbarRow.Y);
        Assert.Equal(window.ToolbarRow.Bottom, window.Content.Y);
        Assert.Equal(window.Area.Bottom, window.Content.Bottom);
        Assert.True(window.CloseButton.X > window.MinimizeButton.X);
        Assert.True(window.MinimizeButton.X > window.Area.X + (window.Area.Width / 2));
        Assert.Equal(["File", "Go", "Help"], window.Menus!.Titles.Select((_, index) => window.Menus.Shown[index].Title));
    }

    [Fact]
    public void AWindowsMenusWorkByMouse()
    {
        var window = Open();

        Click(TitleOf(window, "Go"));
        Assert.Equal("Home", Assert.Single(session.Menus.Open[0].Lines).Title);
        Click(session.Menus.Open[0].RowAt(0));

        Assert.Equal(["home"], events);
        Assert.Empty(session.Menus.Open);
    }

    [Fact]
    public void AWindowsMenusWorkByKeyboardAndReachTheSystems()
    {
        Open();
        Press(DesktopKey.F10, DesktopKey.Enter);
        Assert.Equal(["save"], events);

        Press(DesktopKey.F10, DesktopKey.Left);
        Assert.Equal(0, session.Menus.OpenIndex);
        Press(DesktopKey.Escape, DesktopKey.Escape);
        Update(keys: new KeyPress(DesktopKey.Character, 's', Control: true));
        Assert.Equal(["save", "save"], events);
        Update(keys: new KeyPress(DesktopKey.Character, 'q', Control: true));
        Assert.Equal("Any quit", events[^1]);
    }

    [Fact]
    public void ClickingTheMenusOfAWindowBehindBringsItForward()
    {
        var behind = Open(title: "Behind");
        var front = Open(title: "Front");
        front.Place(600, 100);
        behind.Place(50, 100);
        Update();

        Click(TitleOf(behind, "Go"));

        Assert.Same(behind, windows.Front);
    }

    [Fact]
    public void AWindowTooTallForTheScreenKeepsItsTitleAndClearsTheBar()
    {
        var window = Open(Tall);

        Assert.True(window.Area.Y >= 0);
        Assert.True(window.Area.Bottom <= new DesktopRoom(1000, 800, ShellKind.Taskbar).Bar.Y, $"{window.Area}");
        Click(window.CloseButton);
        Assert.Empty(windows.Windows);
    }

    [Theory]
    [InlineData(WithToolbar)]
    [InlineData(Tall)]
    public void GoingToTheOtherShellAndBackPutsAWindowWhereItWas(string document)
    {
        windows.Shell = ShellKind.Dock;
        var window = Open(document);
        window.Place(120, 40);
        var (area, content) = (window.Area, window.Content);

        Change(ShellKind.Taskbar);
        Assert.True(window.Area.Y >= 0 && window.Area.Bottom <= 800, $"{window.Area}");
        Change(ShellKind.Dock);

        Assert.Equal((area, content), (window.Area, window.Content));
    }

    [Fact]
    public void OneMovedInTheOtherShellStaysWhereItWasPut()
    {
        windows.Shell = ShellKind.Dock;
        var window = Open();
        Change(ShellKind.Taskbar);
        window.Place(300, 200);
        Change(ShellKind.Dock);

        Assert.Equal((300, true), (window.Area.X, window.Area.Y >= 24));
    }

    [Theory]
    [InlineData(ShellKind.Dock)]
    [InlineData(ShellKind.Taskbar)]
    public void AnAlertADrawerAndAMenuComeThroughAChangeOfShell(ShellKind from)
    {
        var to = from == ShellKind.Dock ? ShellKind.Taskbar : ShellKind.Dock;
        Change(from);
        var window = Open();
        Press(DesktopKey.F10);
        Change(to);
        Assert.Empty(session.Menus.Open);

        var alert = dialogs.ShowAlert(window.App, "Well?", "", ["Yes", "No"], cancel: 1, (button, _) => events.Add($"answered {button}"));
        Update();
        Change(from);
        Assert.Same(alert, windows.Front);
        Assert.True(new DesktopRoom(1000, 800, from).Inside.Contains(alert.Area.X, alert.Area.Y));
        Press(DesktopKey.Escape);
        Assert.Equal(["answered 1"], events);

        Click(session.Menus.PlaceOf(session.Menus.Items.First(item => item.Kind == BarTitle.Bell)));
        Assert.NotNull(session.Drawer.Content);
        Change(to);
        Update();
        Assert.Null(session.Drawer.Content);
        Assert.Same(window, windows.Front);
    }

    [Fact]
    public void ClosingAWindowWithItsMenuOpenLeavesTheSystemsMenu()
    {
        var window = Open();
        Press(DesktopKey.F10);
        windows.Close(window);
        Update();

        Assert.Empty(session.Menus.Open);
        Press(DesktopKey.F10);
        Assert.Equal(0, session.Menus.OpenIndex);
        Assert.True(session.Menus.Open[0].Area.Bottom <= 800 - DesktopLook.TaskbarHeight + 1);
    }

    [Fact]
    public void MenusThatDontFitGoInOneMoreAtTheEnd()
    {
        var menus = string.Concat(Enumerable.Range(0, 8).Select(index => $"""<Menu title="Menu {index}"><MenuItem name="item{index}" title="Item {index}"/></Menu>"""));
        var window = Open($"""<Interface><Window width="200" height="100"/>{menus}</Interface>""");

        Assert.Equal(WindowMenus.MoreTitle, window.Menus!.Shown[^1].Title);
        Assert.True(window.Menus.Titles[^1].Right <= window.MenuRow.Width);

        Click(TitleOf(window, WindowMenus.MoreTitle));
        Press(DesktopKey.Up, DesktopKey.Up, DesktopKey.Right, DesktopKey.Enter);
        Assert.Equal(["item7"], events);
    }

    [Fact]
    public void ThePanelIsInTheBarAndTheBarIsOverTheWindows()
    {
        InterfaceView view = new(InterfaceReader.Parse("""<Interface><Panel/><Shelf name="shelf"/></Interface>"""), new FakeTypeface());
        view.SetItems((ShelfElement)view.Document.Find("shelf")!, [new("a", "Alpha") { IsFront = true }, new("b", "Beta") { IsMinimized = true }]);
        DesktopWindow panel = new("Panel", view) { Reported = happened => events.Add(happened.Item!) };
        windows.Open(panel);
        var window = Open(Tall);
        window.Place(0, 300);
        Update();

        var bar = new DesktopRoom(1000, 800, ShellKind.Taskbar).Bar;
        Assert.Equal(session.Menus.PanelRoom, panel.Area);
        Assert.True(panel.Area.Y >= bar.Y && panel.Area.Bottom <= bar.Bottom);
        var second = view.PlaceOf((ShelfElement)view.Document.Find("shelf")!, 1)!.Value.Offset(panel.Area.X, panel.Area.Y);
        Click(second);
        Assert.Equal(["b"], events);

        // The mouse was on it just now, and the keyboard still finds its way along it, from the one in front.
        Update(keys: [new(DesktopKey.Tab, Control: true, Alt: true), new(DesktopKey.Right), new(DesktopKey.Enter)]);
        Assert.Equal(["b", "b"], events);

        Change(ShellKind.Dock);
        Assert.True(panel.Area.Bottom < 800);
        Assert.Equal(56, panel.Area.Height);
    }

    [Fact]
    public void WhatsDrawnInTheBarIsReadable()
    {
        foreach (var isDark in (bool[])[false, true])
        {
            DesktopLook look = new(new Appearance { IsDark = isDark });
            var bar = look.MenuBar.Bottom;
            Assert.True(Contrast(look.Role(ColorRole.Text), bar) >= 4.5);
            Assert.True(Contrast(look.Role(ColorRole.SecondaryText), bar) >= 3);
        }

        static double Contrast(Color one, Color other)
        {
            var (a, b) = (Luminance(one), Luminance(other));
            return (Math.Max(a, b) + 0.05) / (Math.Min(a, b) + 0.05);
        }

        static double Luminance(Color color) => (0.2126 * Linear(color.Red)) + (0.7152 * Linear(color.Green)) + (0.0722 * Linear(color.Blue));

        static double Linear(byte part)
        {
            var value = part / 255.0;
            return value <= 0.04045 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }
    }
}
