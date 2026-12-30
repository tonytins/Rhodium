using Rhodium.Desktop.Editing;
using Rhodium.Desktop;
using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Menus;
using Rhodium.Desktop.Shells;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Views.Controls;
using Rhodium.Desktop.Windows;
using Rhodium.Interface.Documents;
using Rhodium.Vdb;

namespace Rhodium.Tests.Windows;

public sealed class DesktopSessionTests
{
    private static readonly DesktopLook Look = new(new Appearance());
    private readonly WindowManager windows = new();
    private readonly List<string> events = [];
    private readonly DesktopSession session;

    public DesktopSessionTests() => session = new DesktopSession(1000, 800, windows, Look, TestDialogs.For(windows), new Clipboard());

    private DesktopWindow Open(string title, int width = 200, int height = 100, Action? pressed = null)
    {
        DesktopWindow window = new(title, new InterfaceView(InterfaceReader.Parse($"""
            <Interface><Window width="{width}" height="{height}"/>
            <Button name="go" x="0" y="0" width="{width}" height="{height}" default="true"/></Interface>
            """), new FakeTypeface()))
        {
            Reported = happened =>
            {
                events.Add($"{title}: {happened.Name}");
                pressed?.Invoke();
            },
            Closed = () => events.Add($"{title} closed"),
        };
        windows.Open(window);
        return window;
    }

    // A panel with things on it, as Dock has.
    private DesktopWindow OpenPanel(params string[] items)
    {
        InterfaceView view = new(InterfaceReader.Parse("""<Interface><Panel/><Shelf name="shelf"/></Interface>"""), new FakeTypeface());
        view.SetItems((ShelfElement)view.Document.Find("shelf")!, [.. items.Select(item => new ShelfItem(item, item))]);
        DesktopWindow panel = new("Panel", view) { Reported = happened => events.Add($"Panel: {happened.Item}") };
        windows.Open(panel);
        return panel;
    }

    private bool Update(int x = 0, int y = 0, bool isDown = false, params KeyPress[] keys) =>
        session.Update(new DesktopInput(x, y, isDown, keys, TimeSpan.FromSeconds(1)));

    private void Click(int x, int y)
    {
        Update(x, y, isDown: true);
        Update(x, y);
    }

    private static KeyPress Letter(char letter, bool shift = false) =>
        new(DesktopKey.Character, letter, Control: true, Shift: shift);

    [Fact]
    public void ANewWindowIsInTheMiddleAndTheNextIsAStepAway()
    {
        var first = Open("First");
        var second = Open("Second");

        Update();

        Assert.Equal(new Rect(400, 348, 200, 126), first.Area);
        Assert.Equal((426, 374), (second.Area.X, second.Area.Y));
        Assert.Equal(second, windows.Front);
    }

    [Fact]
    public void WithEveryWindowClosedTheSystemsMenuStillOpensAnApp()
    {
        DesktopSession empty = new(1000, 800, windows, Look, TestDialogs.For(windows), new Clipboard(), ("Files", () => Open("Files")));

        empty.Update(new DesktopInput(0, 0, false,
            [new(DesktopKey.F10), new(DesktopKey.Character, 'o'), new(DesktopKey.Enter)], TimeSpan.Zero));

        Assert.Equal("Files", Assert.Single(windows.Windows).Title);
    }

    [Fact]
    public void TheSystemsMenuOpensSettingsAndThePlugOpensItsPage()
    {
        List<string?> opened = [];
        VdbAccess vdb = new(bytes => bytes.Fill(7));
        DesktopSession with = new(1000, 800, windows, Look, TestDialogs.For(windows), new Clipboard(), vdb: vdb, openSettings: opened.Add);
        Press(new(DesktopKey.F10), new(DesktopKey.Character, 's'), new(DesktopKey.Enter));
        Assert.Equal([null], opened);

        vdb.Connected = new TrustedComputer("Computer 1", "", IsBuiltIn: false);
        Press();
        var plug = with.Menus.PlaceOf(with.Menus.Items.First(item => item.Kind == BarTitle.Plug));
        with.Update(new DesktopInput(plug.X + 5, 5, true, [], TimeSpan.Zero));
        with.Update(new DesktopInput(plug.X + 5, 5, false, [], TimeSpan.Zero));
        Press(new(DesktopKey.Up), new(DesktopKey.Enter));
        Assert.Equal([null, "developer"], opened);

        void Press(params KeyPress[] keys) => with.Update(new DesktopInput(500, 700, false, keys, TimeSpan.Zero));
    }

    [Fact]
    public void AWindowWithNoOthersIsInTheMiddleAgain()
    {
        Open("First");
        Update();
        windows.Close(windows.Front!);

        var again = Open("Again");
        Update();

        Assert.Equal((400, 348), (again.Area.X, again.Area.Y));
    }

    [Fact]
    public void AWindowBiggerThanTheScreenKeepsItsTitleBarOnIt()
    {
        var window = Open("Huge", 3000, 3000);

        Update();

        Assert.Equal((0, DesktopLook.MenuBarHeight), (window.Area.X, window.Area.Y));
    }

    [Fact]
    public void ManyWindowsAllOpenOnTheScreen()
    {
        for (var count = 0; count < 100; count++)
            Open($"{count}");

        Update();

        Assert.All(windows.Windows, window => Assert.Equal(window.Area, window.Area.Intersect(new Rect(0, DesktopLook.MenuBarHeight, 1000, 800 - DesktopLook.MenuBarHeight))));
    }

    [Fact]
    public void AClickRaisesAWindowAndPressesWhatsUnderIt()
    {
        var first = Open("First");
        Open("Second");
        Update();

        Click(first.Content.X + 2, first.Content.Y + 2);

        Assert.Equal(first, windows.Front);
        Assert.Equal(["First: go"], events);
    }

    [Fact]
    public void OnlyTheFrontWindowHearsTheKeyboard()
    {
        Open("First");
        Open("Second");

        Update(keys: new KeyPress(DesktopKey.Enter));

        Assert.Equal(["Second: go"], events);
    }

    [Fact]
    public void TheCloseButtonClosesUnlessTheMouseLeavesIt()
    {
        Open("Under");
        var window = Open("Over");
        Update();
        var (x, y) = (window.CloseButton.X + 3, window.CloseButton.Y + 3);

        Update(x, y, isDown: true);
        Update(x + 100, y);
        Assert.Empty(events);

        Click(x, y);
        Assert.Equal(["Over closed"], events);
        Assert.False(session.IsFinished);
    }

    [Fact]
    public void ControlWClosesTheFrontWindowAndTheDesktopStays()
    {
        Open("First");
        Open("Second");

        Update(keys: Letter('w'));
        Assert.Equal(["Second closed"], events);
        Assert.False(session.IsFinished);

        Update(keys: Letter('w'));
        Update(keys: Letter('w'));
        Assert.Empty(windows.Windows);
        Assert.False(session.IsFinished);
    }

    [Fact]
    public void AMinimizedWindowIsStillOpenAndComesBackWhereItWas()
    {
        var first = Open("First");
        var second = Open("Second");
        Update();
        var area = second.Area;

        Click(second.MinimizeButton.X + 3, second.MinimizeButton.Y + 3);
        Assert.Equal([first], windows.Windows);
        Assert.Equal([second], windows.Minimized);
        Assert.Equal(first, windows.Front);

        windows.Raise(second);
        Update();
        Assert.Equal(second, windows.Front);
        Assert.Equal(area, second.Area);
        Assert.Empty(windows.Minimized);
        Assert.Empty(events);
    }

    [Fact]
    public void WithEveryWindowMinimizedTheKeyboardAndTheMenusBringThemBack()
    {
        var first = Open("First");
        var second = Open("Second");
        Update(keys: [Letter('m'), Letter('m')]);
        Assert.Null(windows.Front);

        Update(keys: new KeyPress(DesktopKey.Tab, Alt: true));
        Assert.Equal(first, windows.Front);

        // Minimize, then Second, in the Window menu.
        Update();
        var line = session.Menus.Menus.Single(menu => menu.Title == "Window").Lines[^1];
        Assert.Equal("Second", line.Title);
        line.Chosen!();
        Assert.Equal(second, windows.Front);

        Update(keys: [Letter('m'), Letter('m')]);
        Assert.Equal(["Rh", "Window"], session.Menus.Menus.Select(menu => menu.Title));
        Assert.Equal(["First", "Second"], session.Menus.Menus[1].Lines.Select(line => line.Title));
    }

    [Fact]
    public void AnAlertAndWhatWaitsOnItCantBeMinimized()
    {
        DesktopApp app = new("App") { Quit = () => { } };
        DesktopWindow window = new("Window", Plain()) { App = app };
        DesktopWindow alert = new("Alert", Plain()) { App = app, IsAlert = true };
        windows.Open(window);
        windows.Open(alert);

        Assert.False(windows.Minimize(alert));
        Assert.False(windows.Minimize(window));
        Assert.True(alert.MinimizeButton.IsEmpty);
        Assert.Equal([window, alert], windows.Windows);

        static InterfaceView Plain() => new(InterfaceReader.Parse("""<Interface><Window width="99" height="99"/></Interface>"""), new FakeTypeface());
    }

    [Fact]
    public void ThePanelStaysOverWindowsWithoutBeingInFront()
    {
        var panel = OpenPanel("One", "Two");
        var window = Open("Window");
        Update();
        Assert.InRange(panel.Area.X + panel.Area.Right, 999, 1001);
        Assert.Equal(791, panel.Area.Bottom);
        Assert.True(window.Area.Bottom < panel.Area.Y);

        windows.Move(window, panel.Area.X - 20, panel.Area.Y - 20, DesktopRoom.UnderMenuBar(1000, 800));
        Click(panel.Area.X + 12, panel.Area.Y + 10);

        Assert.Equal(["Panel: One"], events);
        Assert.Equal(window, windows.Front);
        Assert.DoesNotContain(panel, windows.Windows);
    }

    [Fact]
    public void SomethingCanLeaveThePanelJustBeforeItsDrawn()
    {
        var panel = OpenPanel("One", "Two");
        Update(keys: [new(DesktopKey.Tab, Control: true, Alt: true), new(DesktopKey.End)]);

        panel.View.SetItems((ShelfElement)panel.View.Document.Roots[0], [new ShelfItem("One", "One")]);
        session.Draw(new RecordingPainter());
        panel.View.SetItems((ShelfElement)panel.View.Document.Roots[0], []);
        session.Draw(new RecordingPainter());

        Update();
        Assert.True(panel.Area.IsEmpty);
    }

    [Fact]
    public void TheKeyboardGoesToThePanelAndBack()
    {
        OpenPanel("One", "Two");
        Open("Window");
        KeyPress toggle = new(DesktopKey.Tab, Control: true, Alt: true);

        Update(keys: [toggle, new(DesktopKey.Right), new(DesktopKey.Enter), new(DesktopKey.Enter)]);
        Assert.Equal(["Panel: Two", "Window: go"], events);

        events.Clear();
        Update(keys: [toggle, new(DesktopKey.Escape), new(DesktopKey.Enter), toggle, toggle, new(DesktopKey.Enter)]);
        Assert.Equal(["Window: go", "Window: go"], events);
    }

    [Fact]
    public void WhenThePanelGoesTheWindowHasTheKeyboardAgain()
    {
        var panel = OpenPanel("One");
        Open("Window");
        Update(keys: new KeyPress(DesktopKey.Tab, Control: true, Alt: true));

        windows.Close(panel);
        Update(keys: new KeyPress(DesktopKey.Enter));

        Assert.Null(windows.Panel);
        Assert.Equal(["Window: go"], events);
        Assert.Equal(panel.Title, OpenPanel("Again").Title);
    }

    [Fact]
    public void ThePanelNamesWhatTheMouseIsOver()
    {
        var panel = OpenPanel("One", "Two");
        Update();
        RecordingPainter painter = new();

        Assert.True(Update(panel.Area.X + 12, panel.Area.Y + 10));
        Assert.False(Update(panel.Area.X + 13, panel.Area.Y + 10));
        session.Draw(painter);
        Assert.Contains(painter.Texts, drawn => drawn.Text == "One" && drawn.Y < panel.Area.Y);

        Assert.True(Update(2, 400));
    }

    [Fact]
    public void ControlShiftQLeavesTheWindowsOpen()
    {
        var window = Open("First");

        Update(keys: Letter('q', shift: true));

        Assert.True(session.IsFinished);
        Assert.Equal([window], windows.Windows);
        Assert.Empty(events);
    }

    [Fact]
    public void AWindowClosedWhileItsButtonIsHeldHearsNothingMore()
    {
        Open("Under");
        var window = Open("Over");
        Update();
        var (x, y) = (window.Content.X + 2, window.Content.Y + 2);

        Update(x, y, isDown: true);
        Update(x, y, isDown: true, Letter('w'));
        Update(x, y);

        Assert.Equal(["Over closed"], events);
    }

    [Fact]
    public void AButtonThatOpensAWindowPutsItOnTheScreen()
    {
        DesktopWindow? opened = null;
        Open("First", pressed: () => opened ??= Open("Second"));

        Update(keys: new KeyPress(DesktopKey.Enter));

        Assert.True(opened?.IsPlaced);
        Assert.Equal(opened, windows.Front);
    }

    [Fact]
    public void NothingNewMeansNothingToDraw()
    {
        var window = Open("First");
        Assert.True(Update());

        Assert.False(Update());
        Assert.False(Update(500, 500));

        Assert.True(Update(window.Content.X + 2, window.Content.Y + 2, isDown: true));
        Assert.False(Update(window.Content.X + 3, window.Content.Y + 2, isDown: true));
    }

    [Fact]
    public void OnlyTheFrontWindowsDefaultButtonTakesTheAccent()
    {
        var first = Open("First");
        var second = Open("Second");
        Update();
        RecordingPainter painter = new();

        session.Draw(painter);

        var accented = painter.Fills.Where(fill => fill.Paint == Look.AccentFace.Paint).Select(fill => fill.Area);
        Assert.Equal([second.Content.Inset(1)], accented);
        Assert.Equal([first.Area, second.Area], painter.Shadows);
    }

    [Fact]
    public void ALongTitleStaysClearOfTheCloseButton()
    {
        var window = Open("A title that goes on for a good deal longer than its window does");
        Update();
        RecordingPainter painter = new();

        session.Draw(painter);

        var (text, x, _, _, _) = painter.Texts.First(drawn => drawn.Text.StartsWith("A title", StringComparison.Ordinal));
        Assert.EndsWith("…", text, StringComparison.Ordinal);
        Assert.True(x >= window.CloseTarget.Right);
        Assert.True(x + painter.Typeface.Measure(text, 13) <= window.Area.Right);
    }

    [Fact]
    public void WhatsInAWindowIsClippedToIt()
    {
        var window = Open("First");
        Update();
        RecordingPainter painter = new();

        session.Draw(painter);

        Assert.Equal(new Rect(0, 0, 1000, 800), painter.Clip);
        Assert.Equal([window.Content], painter.Fills.Zip(painter.FillClips).Where(fill => fill.First.Paint == Look.AccentFace.Paint).Select(fill => fill.Second));
    }

    private DesktopWindow OpenAlert(DesktopWindow over)
    {
        var alert = new DesktopWindow("Alert", View("""<Button name="no" x="0" y="0" width="50" keys="Escape" default="true"/>"""))
        {
            App = over.App,
            IsAlert = true,
            Reported = happened => events.Add($"Alert: {happened.Name}"),
        };
        windows.Open(alert);
        return alert;
    }

    private DesktopWindow OpenFor(DesktopApp app, string contents, string attributes = "")
    {
        DesktopWindow window = new(app.Name, View(contents, attributes)) { App = app, Reported = happened => events.Add($"{app.Name}: {happened.Name}") };
        windows.Open(window);
        return window;
    }

    private static InterfaceView View(string contents, string attributes = "") => new(InterfaceReader.Parse(
        $"<Interface><Window width=\"200\" height=\"100\" {attributes}/>{contents}</Interface>"), new FakeTypeface());

    private DesktopApp App(string name) => new(name) { Quit = () => events.Add($"{name} quit") };

    private static KeyPress Key(DesktopKey key, bool control = false, bool shift = false, bool alt = false) =>
        new(key, '\0', control, shift, alt);

    [Fact]
    public void OneEscapeDoesOneThing()
    {
        OpenFor(App("A"), """
            <Button name="stop" x="0" y="0" width="50" keys="Escape"/>
            <Menu title="Shapes"><Menu title="More"><MenuItem name="square" title="Square"/></Menu></Menu>
            """);

        // Round past the bell and Window, which come after the app's own menus, and into the submenu.
        Update(keys: [Key(DesktopKey.F10), Key(DesktopKey.Left), Key(DesktopKey.Left), Key(DesktopKey.Left), Key(DesktopKey.Right)]);
        Assert.Equal(2, session.Menus.Open.Count);

        Update(keys: Key(DesktopKey.Escape));
        Assert.Single(session.Menus.Open);
        Update(keys: Key(DesktopKey.Escape));
        Assert.False(session.Menus.IsOpen);
        Assert.Empty(events);
        Update(keys: Key(DesktopKey.Escape));
        Assert.Equal(["A: stop"], events);
    }

    [Fact]
    public void AMenusShortcutChoosesItAndTheWindowDoesntHearIt()
    {
        var window = OpenFor(App("A"), """
            <Button name="n" x="0" y="0" width="50" keys="n"/>
            <Menu role="file"><MenuItem name="new" title="New" shortcut="Ctrl+N"/></Menu>
            """);

        Update(keys: Letter('n'));
        Assert.Equal(["A: new"], events);

        window.View.SetMenuDisabled("new", true);
        Update(keys: Letter('n'));
        Assert.Equal(["A: new"], events);
    }

    [Fact]
    public void ControlQAsksTheAppInFrontToQuit()
    {
        OpenFor(App("A"), "");
        OpenFor(App("B"), "");

        Update(keys: [Letter('q'), Key(DesktopKey.Tab, alt: true), Letter('q')]);

        Assert.Equal(["B quit", "A quit"], events);
    }

    [Fact]
    public void AltTabComesToEveryWindowAndShiftGoesBack()
    {
        var all = new[] { Open("A"), Open("B"), Open("C") };
        List<DesktopWindow?> seen = [];
        for (var press = 0; press < 3; press++)
        {
            Update(keys: Key(DesktopKey.Tab, alt: true));
            seen.Add(windows.Front);
        }

        Assert.Equal([all[1], all[0], all[2]], seen);
        Update(keys: [Key(DesktopKey.Tab, alt: true), Key(DesktopKey.Tab, shift: true, alt: true)]);
        Assert.Equal(all, windows.Windows);
    }

    [Fact]
    public void AnAlertHoldsUpItsOwnAppAndNoOther()
    {
        var other = OpenFor(App("Other"), """<Button name="go" x="0" y="0" width="200" height="100" default="true"/>""");
        var window = OpenFor(App("A"), """<Button name="go" x="0" y="0" width="200" height="100"/>""");
        var alert = OpenAlert(window);
        Update();

        // Clicking what's waiting, even its close button, only brings the alert back.
        windows.Raise(other);
        windows.Move(window, 0, 100, DesktopRoom.UnderMenuBar(1000, 800));
        Click(window.Content.X + 2, window.Content.Y + 2);
        Assert.Equal([other, window, alert], windows.Windows);
        Click(window.CloseButton.X + 3, window.CloseButton.Y + 3);
        Assert.Empty(events);

        Update(keys: [Key(DesktopKey.Tab, alt: true), Key(DesktopKey.Enter)]);
        Assert.Equal(["Other: go"], events);
        Update(keys: [Key(DesktopKey.Tab, alt: true), Key(DesktopKey.Escape)]);
        Assert.Equal(["Other: go", "Alert: no"], events);
        Assert.Equal([other, window, alert], windows.Windows);
    }

    [Fact]
    public void AWindowThatOpensDuringAnAlertGoesBehindIt()
    {
        var app = App("A");
        var alert = OpenAlert(OpenFor(app, ""));

        var late = OpenFor(app, "");

        Assert.Equal(alert, windows.Front);
        Assert.True(windows.IsWaiting(late));
    }

    [Fact]
    public void DraggingATitleBarMovesTheWindowAndNeverLosesIt()
    {
        var window = Open("A");
        Update();
        var (x, y) = (window.Area.X + 100, window.Area.Y + 10);

        Update(x, y, isDown: true);
        Update(x - 50, y + 20, isDown: true);
        Assert.Equal((350, 368), (window.Area.X, window.Area.Y));

        Update(x, 0, isDown: true);
        Assert.Equal(DesktopLook.MenuBarHeight, window.Area.Y);
        Update(999, 799, isDown: true);
        Assert.True(window.TitleBar.Intersect(new Rect(0, 0, 1000, 800)) is { Width: >= WindowManager.LeastShown, Height: DesktopLook.TitleBarHeight });

        Update(999, 799);
        Update(500, 500);
        Assert.NotEqual(500, window.Area.X + 100);
        Assert.Empty(events);
    }

    [Fact]
    public void TheCornerResizesDownToTheLeast()
    {
        var window = OpenFor(App("A"), "", "resizable=\"true\" minWidth=\"150\"");
        Update();
        var (x, y) = (window.Area.Right - 3, window.Area.Bottom - 3);

        Update(x, y, isDown: true);
        Update(x + 40, y + 30, isDown: true);
        Assert.Equal((240, 130), (window.View.Width, window.View.Height));

        Update(0, 0, isDown: true);
        Assert.Equal((150, 100), (window.View.Width, window.View.Height));
        Assert.Equal(150, window.Area.Width);
    }

    [Fact]
    public void TheKeyboardMovesAndResizesToo()
    {
        var window = OpenFor(App("A"), "", "resizable=\"true\"");
        var still = OpenFor(App("B"), "");
        Update();
        var before = window.Area;

        Update(keys: Key(DesktopKey.Right, control: true, shift: true, alt: true));
        Assert.Equal(200, still.View.Width);

        windows.Raise(window);
        Update(keys: [Key(DesktopKey.Left, control: true, alt: true), Key(DesktopKey.Down, control: true, shift: true, alt: true)]);
        Assert.Equal(before with { X = before.X - 24, Height = before.Height + 24 }, window.Area);
    }

    [Fact]
    public void AClickOutsideAMenuOnlyClosesIt()
    {
        var window = Open("A");
        Update(keys: Key(DesktopKey.F10));

        Click(window.Content.X + 2, window.Content.Y + 2);
        Assert.False(session.Menus.IsOpen);
        Assert.Empty(events);

        Click(window.Content.X + 2, window.Content.Y + 2);
        Assert.Equal(["A: go"], events);
    }

    [Fact]
    public void AMenuChosenWithTheMouseReachesTheWindow()
    {
        OpenFor(App("A"), """<Menu title="Shapes"><MenuItem name="square" title="Square"/></Menu>""");
        Update();
        var title = session.Menus.Titles[^3];

        Update(title.X + 2, 5, isDown: true);
        var row = session.Menus.Open[0].RowAt(0);
        Update(row.X + 5, row.Y + 5, isDown: true);
        Update(row.X + 5, row.Y + 5);

        Assert.Equal(["A: square"], events);
    }

    [Fact]
    public void WithNothingOpenThereIsStillAWayOut()
    {
        Update(keys: [Key(DesktopKey.F10), Key(DesktopKey.Down), Key(DesktopKey.Enter)]);

        Assert.True(session.IsFinished);
    }

    [Fact]
    public void TheMenuBarIsDrawnOverTheWindows()
    {
        Open("A");
        Update(keys: Key(DesktopKey.F10));
        RecordingPainter painter = new();

        session.Draw(painter);

        Assert.True(painter.Fills.FindLastIndex(fill => fill.Paint == Look.WindowBody) <
            painter.Fills.FindIndex(fill => fill.Area == new Rect(0, 0, 1000, DesktopLook.MenuBarHeight)));
        Assert.Contains(painter.Texts, drawn => drawn.Text == "Ctrl+Shift+Q");
    }

    private string Says(DesktopWindow window, string name) => window.View.TextOf((LabelledElement)window.View.Document.Find(name)!);

    [Fact]
    public void WhatsCopiedInOneAppCanBePastedInAnother()
    {
        const string Field = """<TextField name="field" x="0" y="0" width="100" text="words"/>""";
        var first = OpenFor(App("A"), Field);
        var second = OpenFor(App("B"), Field);

        Update(keys: [Key(DesktopKey.Tab), Letter('c'), Key(DesktopKey.Tab, alt: true)]);
        Assert.Equal(first, windows.Front);
        Update(keys: [Key(DesktopKey.Tab), Letter('v'), Letter('v')]);

        Assert.Equal(("wordswords", "words"), (Says(first, "field"), Says(second, "field")));
        Update(keys: [Letter('z'), Letter('z'), Letter('z', shift: true)]);
        Assert.Equal("words", Says(first, "field"));
    }

    [Fact]
    public void AnAppHearsWhatTheEditMenuDidRightAway()
    {
        OpenFor(App("A"), """<TextField name="field" x="0" y="0" width="100" text="words"/>""");
        Update(keys: [Key(DesktopKey.Tab), Key(DesktopKey.Delete)]);
        Assert.Equal(["A: field"], events);

        Update(keys: Letter('z'));

        Assert.Equal(["A: field", "A: field"], events);
    }

    [Fact]
    public void AWindowWithNoTextKeepsTheEditingKeysForItself()
    {
        OpenFor(App("A"), """<Menu role="edit"><MenuItem name="copy" title="Copy Result" shortcut="Ctrl+C"/></Menu>""");

        Update(keys: Letter('c'));

        Assert.Equal(["A: copy"], events);
    }

    [Fact]
    public void TheWheelScrollsWhatsUnderThePointerWhicheverWindowItsIn()
    {
        var items = string.Concat(Enumerable.Range(0, 50).Select(number => $"<Item text=\"{number}\"/>"));
        var behind = OpenFor(App("A"), $"""<List name="list" x="0" y="0" right="0" bottom="0">{items}</List>""");
        var front = OpenFor(App("B"), "");
        Update();
        windows.Move(front, 600, 400, DesktopRoom.UnderMenuBar(1000, 800));
        var list = (ItemsElement)behind.View.Document.Find("list")!;
        var before = behind.View.AreaOf(list, 0).Y;

        session.Update(new DesktopInput(behind.Content.X + 5, behind.Content.Y + 5, false, [], TimeSpan.FromSeconds(1), Wheel: 1));

        Assert.True(behind.View.AreaOf(list, 0).Y < before);
        Assert.Equal(front, windows.Front);
    }

    [Fact]
    public void ATitleBarsButtonIsPressedAndTheRestOfItMovesTheWindow()
    {
        var window = OpenFor(App("A"), """<Toolbar><Button name="list" symbol="list"/></Toolbar><Sidebar width="80"><Text text="Places"/></Sidebar>""");
        Update();
        Assert.Equal((280, 138), (window.Area.Width, window.Area.Height));
        var button = window.View.AreaOf(window.View.Document.Find("list")!).Offset(window.Content.X, window.Content.Y);

        Click(button.X + 5, button.Y + 5);
        Assert.Equal(["A: list"], events);

        var x = window.Area.X;
        Update(window.Content.X + 20, window.Area.Y + 8, isDown: true);
        Update(window.Content.X + 30, window.Area.Y + 8, isDown: true);
        Assert.Equal(x + 10, window.Area.X);
    }
}
