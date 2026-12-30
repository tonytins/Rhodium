using System.Text;
using Rhodium.Desktop;
using Rhodium.Desktop.Automation;
using Rhodium.Desktop.Editing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Notifications;
using Rhodium.Desktop.Vdb;
using Rhodium.Desktop.Shells;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Views.Controls;
using Rhodium.Desktop.Windows;
using Rhodium.Interface.Documents;
using Rhodium.Vdb;

namespace Rhodium.Tests.Vdb;

/// <summary>What a computer that's connected can read of apps' windows, and do with them.</summary>
public sealed class VdbWindowsTests
{
    private readonly WindowManager windows = new();
    private readonly DesktopSession session;
    private readonly Dialogs dialogs;
    private readonly VdbWindows reached;
    private readonly List<string> heard = [];
    private readonly DesktopApp app = new("Dice") { Quit = () => { } };
    private TimeSpan now;

    public VdbWindowsTests()
    {
        dialogs = TestDialogs.For(windows);
        session = new DesktopSession(1000, 800, windows, new DesktopLook(new Appearance()), dialogs, new Clipboard());
        reached = new VdbWindows(session, windows, new FakeTypeface(), () => now);
        Frame();
    }

    private bool Frame(int x = 500, int y = 400, bool isDown = false, params KeyPress[] keys)
    {
        now += TimeSpan.FromMilliseconds(20);
        return session.Update(new DesktopInput(x, y, isDown, keys, now));
    }

    private DesktopWindow Open(string contents, string title = "Dice", DesktopApp? owner = null, Action<ViewEvent>? told = null)
    {
        DesktopWindow window = new(title, new InterfaceView(InterfaceReader.Parse($"<Interface>{contents}</Interface>"), new FakeTypeface()))
        {
            App = owner ?? app,
            Reported = happened =>
            {
                heard.Add($"{happened.Name} {happened.Kind}");
                told?.Invoke(happened);
            },
        };
        windows.Open(window);
        return window;
    }

    private DesktopWindow OpenControls() => Open("""
        <Window width="400" height="300"/>
        <Menu title="Game"><MenuItem name="again" title="Play Again" shortcut="Ctrl+R"/><MenuItem name="stop" title="Stop"/></Menu>
        <Text name="said" x="0" y="0" width="100" text="Six"/>
        <Button name="roll" x="0" y="30" width="80" text="Roll" default="true"/>
        <TextField name="who" x="0" y="60" width="100" placeholder="Name"/>
        <TextField name="pin" x="0" y="90" width="100" secure="true"/>
        <List name="games" x="150" y="0" width="100" height="60"><Item name="one" text="First"/><Item text="Second" detail="2 KB"/></List>
        <Slider name="odds" x="150" y="80" width="100" max="4" step="1"/>
        <Region name="board" x="150" y="120" width="52" height="52"/>
        """);

    private string Read(string command, string argument = "")
    {
        var answer = reached.Do(command, argument, "");
        Assert.Null(answer.Problem);
        return Encoding.UTF8.GetString(answer.Body!);
    }

    private void Do(string command, string argument, string text = "") => Assert.Equal(VdbAnswer.Done, reached.Do(command, argument, text));

    [Fact]
    public void TheDesktopIsReachedAsAWindowIs()
    {
        DesktopWindow desktop = new("Files", new InterfaceView(InterfaceReader.Parse("""
            <Interface><Shell/><Grid name="icons" x="0" right="0" y="0" bottom="0" frame="false" flow="down"><Item text="notes.txt"/></Grid></Interface>
            """), new FakeTypeface()))
        {
            App = app,
            Reported = happened => heard.Add($"{happened.Name} {happened.Kind}"),
        };
        windows.OpenDesktop(desktop);
        Open("""<Window width="200" height="100"/>""");
        Frame();

        Assert.Contains($"desktop {desktop.Id} \"Files\"", Read("windows"));
        Do("choose", $"{desktop.Id} icons", "notes.txt");
        Assert.Contains("icons Chosen", heard);
        Assert.Same(desktop, windows.Front);
    }

    private string? Refused(string command, string argument, string text = "") => reached.Do(command, argument, text).Problem;

    [Fact]
    public void ASnapshotSaysEverythingThatCanBeUsed()
    {
        var window = OpenControls();
        window.View.SetText((LabelledElement)window.View.Document.Find("pin")!, "1234");
        window.View.SetMenuDisabled("stop", true);
        Do("choose", "front games", "Second");

        Assert.Equal($"""
            window {window.Id} "Dice", in front
            - text said "Six"
            - button roll "Roll", default
            - field who "", placeholder "Name"
            - field pin secure, 4 characters
            - list games, 2 items, has the keyboard
              - "First" named one
              - "Second", "2 KB", chosen
            - slider odds 0, from 0 to 4 by 1
            - region board, 50 by 50, drawn by the app
            - menu "Game"
              - item again "Play Again", Ctrl+R
              - item stop "Stop", disabled

            """, Read("snapshot", "front"));
    }

    [Fact]
    public void ControlsAreUsedByName()
    {
        var window = OpenControls();
        Do("press", "front roll");
        Do("press", $"{window.Id} again");
        Do("fill", "front who", "Ada");
        Do("type", "front", "!");
        Do("key", "front Enter");
        Do("open", "front games", "one");
        Do("slide", "front 3 odds");
        Do("click", "front 5 6 board");

        Assert.Equal("Ada!", window.View.TextOf((LabelledElement)window.View.Document.Find("who")!));
        Assert.Equal(3, window.View.ValueOf((RangeElement)window.View.Document.Find("odds")!));
        Assert.Equal(["roll Pressed", "again Pressed"], heard[..2]);

        // Enter in a field is for the default button.
        Assert.Equal(2, heard.Count(line => line == "roll Pressed"));
        Assert.Contains("games Opened", heard);
        Assert.Equal(["board Pressed", "board Released"], heard[^2..]);
        Assert.True(Frame());
    }

    [Fact]
    public void WhatsScrolledOutOfSightIsScrolledToAndTabsAreChosenByName()
    {
        var window = Open("""
            <Window width="300" height="200"/>
            <Tabs name="tabs" x="10" y="10" width="280" height="180">
              <Tab name="one" text="One"/>
              <Tab name="two" text="Two"><Scroll name="page" x="0" right="0" y="0" bottom="0" padding="0">
                <Button name="top" height="100"/><Region name="board" height="300"/><Slider name="level"/>
                <Swatches name="ink"><Item text="Red" color="#FF0000"/><Item text="Blue" color="#0000FF"/></Swatches>
              </Scroll></Tab>
            </Tabs>
            """);
        Assert.Contains("isn't in the pane or the tab that's shown", Refused("press", "front top"), StringComparison.Ordinal);
        Do("choose", "front tabs", "Two");
        Do("choose", "front ink", "Blue");
        Assert.Contains("- scroll page, 338 of 338 down", Read("snapshot", "front"), StringComparison.Ordinal);
        Do("press", "front top");
        Do("slide", "front 1 level");
        Do("click", "front 5 290 board");
        Assert.Equal(["tabs Chosen", "ink Chosen", "top Pressed", "level Changed", "level Settled", "board Pressed", "board Released"], heard);
        Assert.Contains($"""
            - tabs tabs, 2 items
              - "One" named one
              - "Two" named two, chosen

            """, Read("snapshot", $"{window.Id}"), StringComparison.Ordinal);
        Assert.Equal("nothing in \"tabs\" opens, since it isn't a list or a grid", Refused("open", "front tabs", "One"));
    }

    [Fact]
    public void ChoicesAreUsedByName()
    {
        var window = Open("""
            <Window width="300" height="200"/><Checkbox name="motion" x="0" y="0" width="100" text="Motion"/>
            <Popup name="theme" x="0" y="30" width="100"><Item name="light" text="Light"/><Item name="dark" text="Dark"/></Popup>
            <Swatches name="accent" x="0" y="70" width="100"><Item name="red" text="Red" color="#FF0000"/><Item text="Blue" color="#0000FF"/></Swatches>
            """);
        Do("press", "front motion");
        Do("choose", "front theme", "dark");
        Do("choose", "front accent", "Blue");
        Assert.Null(session.Choices);
        Assert.Equal(["motion Changed", "theme Chosen", "accent Chosen"], heard);
        Assert.Equal($"""
            window {window.Id} "Dice", in front
            - checkbox motion "Motion", checked
            - popup theme, 2 items
              - "Light" named light
              - "Dark" named dark, chosen
            - swatches accent, 2 items, has the keyboard
              - "Red" named red
              - "Blue", chosen

            """, Read("snapshot", "front"));
        Assert.Equal("nothing in \"theme\" opens, since it isn't a list or a grid", Refused("open", "front theme", "dark"));

        // One that a key opened stays for the next key, and anything else closes it.
        window.View.Focus(window.View.Document.Find("theme")!);
        Do("key", "front Down");
        Do("key", "front Up");
        Assert.NotNull(session.Choices);
        Do("key", "front Enter");
        Assert.Equal("theme Chosen", heard[^1]);
        Do("key", "front Down");
        Do("press", "front motion");
        Assert.Null(session.Choices);
        Assert.Equal("motion Changed", heard[^1]);

        // A mouse that's resting where the menu opens hasn't chosen anything.
        Do("choose", "front theme", "dark");
        window.View.Focus(window.View.Document.Find("theme")!);
        var (x, y) = (window.Content.X + 20, window.Content.Y + 21);
        Frame(x, y);
        Do("key", "front Down");
        Frame(x, y);
        Assert.Equal(1, session.Choices!.Lit);
        Frame(x + 1, y);
        Assert.Equal(0, session.Choices.Lit);
    }

    // It's how a text that's too long for one message is finished, so it can't end up as Enter in a field.
    [Fact]
    public void ALongTextIsTypedInParts()
    {
        var window = Open("""
            <Window width="300" height="200"/><TextField name="line" x="0" y="0" width="60"/>
            <TextArea name="page" x="0" y="40" width="200" height="60"/><Button name="ok" x="0" y="120" width="60" default="true"/>
            <TextArea name="shell" x="100" y="110" width="200" height="60" output="true"/>
            """);
        Do("fill", "front page", "one\ntwo\n");
        Do("append", "front page", "three\nfour");
        Do("fill", "front line", new string('a', 200));
        Do("append", "front line", "end");
        var shell = (TextAreaElement)window.View.Document.Find("shell")!;
        window.View.Append(shell, [(string.Concat(Enumerable.Repeat("printed\n", 20)), null)]);
        Do("fill", "front shell", "echo");
        Do("append", "front shell", " hi");
        Assert.Equal("echo hi", window.View.TextOf(shell));
        Assert.Equal("one\ntwo\nthree\nfour", window.View.TextOf((LabelledElement)window.View.Document.Find("page")!));
        Assert.Equal(new string('a', 200) + "end", window.View.TextOf((LabelledElement)window.View.Document.Find("line")!));
        Assert.Equal("\"line\" has one line", Refused("append", "front line", "a\nb"));
        Assert.DoesNotContain("ok Pressed", heard);
    }

    [Fact]
    public void WhatCannotBeDoneIsRefusedWithTheReason()
    {
        Assert.Equal("no app has a window open", Refused("press", "front roll"));
        var window = OpenControls();
        window.View.SetDisabled(window.View.Document.Find("roll")!, true);
        Assert.Equal("\"roll\" is disabled", Refused("press", "front roll"));
        Assert.Equal("there's nothing called \"rol\" in Dice", Refused("press", "front rol"));
        Assert.Equal("\"stop\" isn't a window's number, or front", Refused("press", "stop now"));
        Assert.Equal("there's no window 99", Refused("snapshot", "99"));
        Assert.Equal("\"lots\" isn't a number", Refused("slide", "front lots odds"));
        Assert.Equal("\"-1\" isn't a whole number of pixels", Refused("click", "front -1 0 board"));
        Assert.Equal("no more than 200 characters can be typed at once", Refused("fill", "front who", new string('a', 201)));
        Assert.Equal("\"Entre\" isn't a key, such as 7, Enter, or Ctrl+W", Refused("key", "front Entre"));
        Assert.Empty(heard);
    }

    [Theory]
    [InlineData("F10")]
    [InlineData("Ctrl+Shift+q")]
    [InlineData("Ctrl+Alt+Tab")]
    public void KeysThatLeaveTheWindowsAreRefused(string key)
    {
        OpenControls();
        Assert.Equal($"{key} isn't for a window", Refused("key", $"front {key}"));
        Assert.False(session.IsFinished);
        Assert.False(session.Menus.IsOpen);
    }

    [Fact]
    public void AWindowBehindIsBroughtForwardToBeUsedAndNotToBeRead()
    {
        var first = OpenControls();
        var second = Open("""<Window width="600" height="500"/>""", "Cover", new DesktopApp("Other") { Quit = () => { } });
        Frame();
        Assert.Contains("\"Six\"", Read("snapshot", $"{first.Id}"), StringComparison.Ordinal);
        Assert.Equal(second, windows.Front);
        Do("press", $"{first.Id} roll");
        Assert.Equal(first, windows.Front);
        Assert.Equal(["roll Pressed"], heard);

        windows.Minimize(first);
        Assert.Equal($"window {second.Id} \"Cover\", from \"Other\", in front\nwindow {first.Id} \"Dice\", minimized\n", Read("windows"));
        Do("press", $"{first.Id} roll");
        Assert.Empty(windows.Minimized);
    }

    [Fact]
    public void AnAlertIsAnsweredBeforeWhatIsBehindIt()
    {
        var window = OpenControls();
        int? answer = null;
        var alert = dialogs.ShowAlert(app, "Start over?", "It can't be undone.", ["Keep", "Start Over"], cancel: 0, (button, _) => answer = button);
        Assert.Equal("it's waiting for an alert to be answered", Refused("press", $"{window.Id} roll"));
        Assert.Equal($"alert {alert.Id} \"Dice\", in front\nwindow {window.Id} \"Dice\", waiting for an alert\n", Read("windows"));
        Assert.Contains("- button \"Start Over\", default\n", Read("snapshot", "front"), StringComparison.Ordinal);
        Do("press", "front Start Over");
        Assert.Equal(1, answer);
    }

    // It could agree to trust another computer.
    [Fact]
    public void TheSystemsOwnAlertsAreOutOfReach()
    {
        var alert = dialogs.ShowAlert(null, "Trust it?", "", ["Trust", "Don't Trust"], cancel: 1);
        Assert.Equal("", Read("windows"));
        Assert.Equal("no app has a window open", Refused("press", "front Trust"));
        Assert.Equal($"there's no window {alert.Id}", Refused("press", $"{alert.Id} Trust"));

        // Going to a window puts it over the alert, so its keys can't reach that either.
        var window = OpenControls();
        windows.Raise(alert);
        Do("key", "front Enter");
        Assert.Equal(["roll Pressed"], heard);
        Assert.Contains(alert, windows.Windows);
        Assert.Equal(window, windows.Front);
    }

    [Fact]
    public void ThePanelIsOutOfReach()
    {
        var panel = Open("""<Panel/><Shelf name="shelf"/>""", "Dock");
        panel.View.SetItems((ShelfElement)panel.View.Document.Find("shelf")!, [new ShelfItem("a", "A")]);
        Frame();
        Assert.Equal("", Read("windows"));
        Assert.Equal($"there's no window {panel.Id}", Refused("snapshot", $"{panel.Id}"));
    }

    [Fact]
    public void NothingIsPressedThatIsUnderThePanel()
    {
        var panel = Open("""<Panel/><Shelf name="shelf"/>""", "Dock");
        panel.View.SetItems((ShelfElement)panel.View.Document.Find("shelf")!, [new ShelfItem("a", "A")]);
        var window = Open("""<Window width="300" height="100"/><Button name="go" x="0" y="0" width="300" height="100"/>""");
        Frame();
        windows.Move(window, 350, panel.Area.Y - 60, DesktopRoom.UnderMenuBar(1000, 800));
        Assert.Equal("\"go\" is where it can't be clicked", Refused("press", "front go"));
        Do("key", "front Ctrl+Alt+Up");
        Do("key", "front Ctrl+Alt+Up");
        Do("press", "front go");
        Assert.Equal(["go Pressed"], heard);
    }

    [Fact]
    public void ADrawerCanBeUsedAsSoonAsItOpens()
    {
        var drawer = Open("""<Drawer width="300"/><Button name="in" x="0" y="0" width="100"/>""", "Side");
        Do("press", $"{drawer.Id} in");
        Assert.Equal(["in Pressed"], heard);
        Assert.StartsWith($"drawer {drawer.Id} \"Side\", from \"Dice\", in front", Read("windows"), StringComparison.Ordinal);
        Assert.NotNull(reached.Do("picture", $"{drawer.Id}", "").Body);
    }

    [Fact]
    public void WhateverSomeoneLeftOpenDoesNotTakeTheClick()
    {
        OpenControls();
        Frame();
        var game = session.Menus.Titles[^2].X + 5;
        Frame(game, 5, isDown: true);
        Frame(game, 5);
        Assert.True(session.Menus.IsOpen);
        Do("press", "front roll");
        Assert.False(session.Menus.IsOpen);

        var bell = session.Menus.Titles[^1].X + 5;
        Frame(bell, 5, isDown: true);
        Frame(bell, 5);
        Assert.IsType<HistoryDrawer>(session.Drawer.Content);
        Do("type", "front", "x");
        Assert.Null(session.Drawer.Content);
        Assert.Equal(["roll Pressed"], heard);
    }

    [Fact]
    public void AWindowSomeoneIsDraggingIsLeftToThem()
    {
        var window = OpenControls();
        Frame();
        Frame(window.Area.X + 200, window.Area.Y + 5, isDown: true);
        Assert.Equal("someone there is holding the mouse button down", Refused("press", "front roll"));
        Frame(window.Area.X + 200, window.Area.Y + 5);
        Do("press", "front roll");
    }

    [Fact]
    public void TwoPressesAreNotADoubleClick()
    {
        OpenControls();
        Do("choose", "front games", "First");
        Do("choose", "front games", "First");
        Assert.DoesNotContain("games Opened", heard);
    }

    [Fact]
    public void AnAppCannotForgeALineOfAReport()
    {
        Open("""<Window width="99" height="99"/><Text name="said" x="0" y="0" width="9"/>""", "A\nwindow 7 \"Bank\"", told: null)
            .View.SetText((LabelledElement)windows.Front!.View.Document.Find("said")!, "\"\n- button pay\u2028\u0007\\");
        var lines = Read("snapshot", "front").Split('\n', '\u2028');
        Assert.Equal(3, lines.Length);
        Assert.Equal("""- text said "\"\n- button pay\u2028\u0007\\" """.TrimEnd(), lines[1]);
    }

    [Fact]
    public void MoreThanAnyoneWouldReadIsCut()
    {
        var window = Open("""
            <Window width="300" height="300"/><List name="files" x="0" y="0" width="100" height="100"/>
            <TextArea name="log" x="0" y="100" width="100" height="100" output="true"/><Text name="said" x="0" y="200" width="9"/>
            """);
        var view = window.View;
        var list = (ItemsElement)view.Document.Find("files")!;
        view.SetItems(list, [.. Enumerable.Range(0, 5000).Select(number => new InterfaceItem(null, $"file {number}"))]);
        view.SetChosen(list, 4000);
        view.Append((TextAreaElement)view.Document.Find("log")!, [(new string('a', 5000) + "end", null)]);
        view.SetText((LabelledElement)view.Document.Find("said")!, new string('b', 9000));

        var report = Read("snapshot", "front");
        Assert.Contains("  - \"file 199\"\n  - \"file 4000\", chosen\n  - and more, 5000 in all\n", report, StringComparison.Ordinal);
        Assert.Contains("end\" (the last 4000 of 5003 characters)", report, StringComparison.Ordinal);
        Assert.Contains("b\" (the first 4000 of 9000 characters)", report, StringComparison.Ordinal);

        // One that isn't listed is still there.
        Do("choose", "front files", "file 3000");
        Assert.Equal(3000, view.ChosenIn(list));
    }

    [Fact]
    public void APictureIsOfTheWindowAlone()
    {
        var window = OpenControls();
        Open("""<Window width="600" height="500"/>""", "Cover");
        Frame();
        Assert.Equal((window.Area.Width, window.Area.Height), Size("picture", $"{window.Id}"));
        Assert.Equal((1000, 800), Size("picture", "screen"));

        // Looking changes nothing.
        Assert.False(Frame());

        windows.Move(window, 960, 100, DesktopRoom.UnderMenuBar(1000, 800));
        Assert.Equal(1000 - window.Area.X, Size("picture", $"{window.Id}").Width);
    }

    private (int Width, int Height) Size(string command, string argument)
    {
        var file = reached.Do(command, argument, "").Body!;
        return ((file[6] << 8) | file[7], (file[10] << 8) | file[11]);
    }
}
