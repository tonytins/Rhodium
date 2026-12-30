using Rhodium.Desktop;
using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Editing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Menus;
using Rhodium.Desktop.Shells;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Windows;
using Rhodium.Interface.Documents;

namespace Rhodium.Tests.Menus;

/// <summary>What a popup opens, through the whole desktop, since it has the mouse and the keyboard from everything else.</summary>
public sealed class ChoiceMenuTests
{
    private readonly WindowManager windows = new();
    private readonly DesktopSession session;
    private readonly List<string> heard = [];
    private readonly DesktopWindow window;
    private Action? told;

    public ChoiceMenuTests()
    {
        session = new DesktopSession(1000, 800, windows, new DesktopLook(new Appearance()), TestDialogs.For(windows), new Clipboard());
        window = Open("""
            <Popup name="theme" x="20" y="40" width="100"><Item text="Light"/><Item text="Dark"/><Item text="Dusk"/></Popup>
            <Button name="ok" x="0" y="100" width="300" height="100" default="true"/>
            """);
        Update();
    }

    private PopupElement Popup => (PopupElement)window.View.Document.Find("theme")!;

    private (int X, int Y) Button => (window.Content.X + 60, window.Content.Y + 50);

    private DesktopWindow Open(string contents)
    {
        DesktopWindow opened = new("Settings", new InterfaceView(
            InterfaceReader.Parse($"<Interface><Window width=\"300\" height=\"200\"/>{contents}</Interface>"), new FakeTypeface()))
        {
            Reported = happened =>
            {
                heard.Add($"{happened.Name} {happened.Kind} {happened.Index}");
                told?.Invoke();
            },
        };
        windows.Open(opened);
        return opened;
    }

    private bool Update(int x = 0, int y = 0, bool isDown = false, int wheel = 0, params KeyPress[] keys) =>
        session.Update(new DesktopInput(x, y, isDown, keys, TimeSpan.FromSeconds(1), wheel));

    private void Click((int X, int Y) at)
    {
        Update(at.X, at.Y, isDown: true);
        Update(at.X, at.Y);
    }

    private void Press(params DesktopKey[] keys) => Update(keys: [.. keys.Select(key => new KeyPress(key))]);

    private static (int X, int Y) Middle(Rect row) => (row.X + (row.Width / 2), row.Y + (row.Height / 2));

    [Fact]
    public void TheChosenLineIsOverTheButtonAndAClickChoosesAnother()
    {
        window.View.SetChosen(Popup, 1);
        Click(Button);
        var open = session.Choices!;

        // The line's text is where the button's was.
        Assert.Equal(Button.X - 40 - 14, open.Area.X);
        Assert.InRange(open.RowAt(1).Y - (Button.Y - 10), 0, 4);
        Assert.Equal(1, open.Lit);
        Assert.Empty(heard);

        Click(Middle(open.RowAt(2)));
        Assert.Null(session.Choices);
        Assert.Equal(["theme Chosen 2"], heard);
        Assert.Equal(2, window.View.ChosenIn(Popup));
    }

    [Fact]
    public void DraggingFromTheButtonChoosesInOneGo()
    {
        Update(Button.X, Button.Y, isDown: true);
        var row = Middle(session.Choices!.RowAt(1));
        Update(row.X, row.Y, isDown: true);
        Assert.Equal(1, session.Choices!.Lit);
        Update(row.X, row.Y);
        Assert.Equal(["theme Chosen 1"], heard);

        // Letting go somewhere else is a change of mind.
        Update(Button.X, Button.Y, isDown: true);
        Update(5, 700, isDown: true);
        Update(5, 700);
        Assert.Null(session.Choices);
        Assert.Single(heard);
    }

    [Fact]
    public void AClickOutsideOnlyClosesIt()
    {
        var other = Open("""<Button name="other" x="0" y="0" width="300" height="200"/>""");
        windows.Raise(window);
        Update();
        Click(Button);
        Click((window.Content.X + 20, window.Content.Y + 190));
        Assert.Null(session.Choices);
        Assert.Empty(heard);
        Assert.Equal(window, windows.Front);

        Click((window.Content.X + 20, window.Content.Y + 190));
        Assert.Equal(["ok Pressed "], heard);
        Assert.True(windows.IsOpen(other));
    }

    [Fact]
    public void ItWorksFromTheKeyboardAlone()
    {
        Press(DesktopKey.Tab, DesktopKey.Down, DesktopKey.Down, DesktopKey.Down, DesktopKey.Down);
        Assert.Equal(0, session.Choices!.Lit);
        Press(DesktopKey.Up, DesktopKey.Enter);
        Assert.Equal(["theme Chosen 2"], heard);

        // Escape and Tab keep it as it was, and the next Enter is for the button that answers.
        Press(DesktopKey.Up, DesktopKey.Home, DesktopKey.Escape);
        Press(DesktopKey.Up, DesktopKey.Home, DesktopKey.Tab);
        Assert.Null(session.Choices);
        Assert.Equal(2, window.View.ChosenIn(Popup));
        Update(keys: [new(DesktopKey.Down), new(DesktopKey.Character, 'd'), new(DesktopKey.Character, 'd'), new(DesktopKey.Character, 'l'), new(DesktopKey.Character, ' ')]);
        Assert.Equal(0, window.View.ChosenIn(Popup));
        Press(DesktopKey.Enter);
        Assert.Equal("ok Pressed ", heard[^1]);
    }

    [Fact]
    public void AltTabAndTheWheelStayInIt()
    {
        var other = Open("""<Button name="other" x="0" y="0" width="300" height="200"/>""");
        windows.Raise(window);
        Update();
        Click(Button);
        Update(Button.X, Button.Y, wheel: 3, keys: [new(DesktopKey.Tab, Alt: true)]);
        Assert.Equal(window, windows.Front);
        Assert.True(windows.IsOpen(other));
        Assert.Null(session.Choices);
    }

    [Fact]
    public void ALongOneScrollsAndStaysOnTheScreen()
    {
        window.View.SetItems(Popup, [.. Enumerable.Range(0, 60).Select(number => new InterfaceItem(null, $"Item {number}"))]);
        window.View.SetChosen(Popup, 59);
        Click(Button);
        var open = session.Choices!;
        Assert.True(open.Area.Y >= DesktopLook.MenuBarHeight && open.Area.Bottom < 800);
        Assert.Equal((ChoiceMenu.MostRows * DesktopLook.MenuRowHeight) + 8, open.Area.Height);
        Assert.Equal(open.Inside.Bottom, open.RowAt(59).Bottom);

        Press(DesktopKey.Down);
        Assert.Equal(open.Inside.Y, open.RowAt(0).Y);
        Update(open.Area.X + 30, open.Area.Y + 20, wheel: 2);
        Assert.True(open.RowAt(0).Y < open.Inside.Y);

        // Dragging its bar chooses nothing.
        var thumb = Middle(open.Bar.Thumb);
        Update(thumb.X, thumb.Y, isDown: true);
        Update(open.Area.X + 30, open.Area.Bottom - 20, isDown: true);
        Update(open.Area.X + 30, open.Area.Bottom - 20);
        Assert.Same(open, session.Choices);
        Assert.Empty(heard);
        Assert.True(open.Bar.Offset > 200);
        Click(Middle(open.RowAt(50)));
        Assert.Equal(["theme Chosen 50"], heard);
    }

    [Fact]
    public void ItGoesWithWhateverItWasFor()
    {
        foreach (var change in (Action[])
            [
                () => window.View.SetItems(Popup, [new InterfaceItem(null, "New"), new InterfaceItem(null, "Newer")]),
                () => { window.View.SetDisabled(Popup, true); },
                () => { window.View.SetDisabled(Popup, false); windows.Move(window, 50, 50, DesktopRoom.UnderMenuBar(1000, 800)); },
                () => windows.Minimize(window),
                () => { windows.Raise(window); Open("<Button name=\"b\" x=\"0\" y=\"0\" width=\"9\"/>"); },
                () => { windows.Close(windows.Front!); windows.Close(window); },
            ])
        {
            if (windows.Minimized.Contains(window))
                windows.Raise(window);
            window.View.SetDisabled(Popup, false);
            Update();
            Click(Button);
            Assert.NotNull(session.Choices);
            change();
            Assert.True(Update());
            Assert.Null(session.Choices);
            if (windows.IsOpen(window))
                windows.Raise(window);
        }

        Assert.Empty(heard);
    }

    [Fact]
    public void ChoosingCanReplaceWhatThereIsToChoose()
    {
        told = () => window.View.SetItems(Popup, [new InterfaceItem(null, "Only")]);
        Press(DesktopKey.Tab, DesktopKey.Down, DesktopKey.Down, DesktopKey.Enter, DesktopKey.Down, DesktopKey.Enter);
        Assert.Equal(["theme Chosen 1"], heard);
        Assert.Null(session.Choices);
    }

    [Fact]
    public void ItsDrawnOverTheWindowWithAMarkByWhatsChosen()
    {
        Click(Button);
        RecordingPainter painter = new();
        session.Draw(painter);
        var open = session.Choices!;
        Assert.Contains(open.Area, painter.Shadows);
        foreach (var line in (string[])["Light", "Dark", "Dusk"])
            Assert.Contains(painter.Texts, text => text.Text == line && text.X == open.Area.X + OpenMenu.TextLeft);

        // It never gets wider or taller than there's room for.
        Assert.All(painter.Texts.Where(text => text.Text == "Dusk"), text => Assert.Equal(open.Inside, text.Clip));
    }
}
