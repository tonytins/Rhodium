using Rhodium.Desktop;
using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Windows;
using Rhodium.Interface.Documents;

namespace Rhodium.Tests.Windows;

public sealed class DesktopSessionTests
{
    private static readonly DesktopLook Look = new(new Appearance());
    private readonly WindowManager windows = new();
    private readonly List<string> events = [];
    private readonly DesktopSession session;

    public DesktopSessionTests() => session = new DesktopSession(1000, 800, windows, Look);

    private DesktopWindow Open(string title, int width = 200, int height = 100, Action? pressed = null)
    {
        DesktopWindow window = new(title, new InterfaceView(InterfaceReader.Parse($"""
            <Interface><Window width="{width}" height="{height}"/>
            <Button name="go" x="0" y="0" width="{width}" height="{height}" default="true"/></Interface>
            """), new FakeTypeface()))
        {
            Pressed = name =>
            {
                events.Add($"{title}: {name}");
                pressed?.Invoke();
            },
            Closed = () => events.Add($"{title} closed"),
        };
        windows.Open(window);
        return window;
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

        Assert.Equal(new Rect(400, 337, 200, 126), first.Area);
        Assert.Equal((426, 363), (second.Area.X, second.Area.Y));
        Assert.Equal(second, windows.Front);
    }

    [Fact]
    public void AWindowWithNoOthersIsInTheMiddleAgain()
    {
        Open("First");
        Update();
        windows.Close(windows.Front!);

        var again = Open("Again");
        Update();

        Assert.Equal((400, 337), (again.Area.X, again.Area.Y));
    }

    [Fact]
    public void AWindowBiggerThanTheScreenKeepsItsTitleBarOnIt()
    {
        var window = Open("Huge", 3000, 3000);

        Update();

        Assert.Equal((0, 0), (window.Area.X, window.Area.Y));
    }

    [Fact]
    public void ManyWindowsAllOpenOnTheScreen()
    {
        for (var count = 0; count < 100; count++)
            Open($"{count}");

        Update();

        Assert.All(windows.Windows, window => Assert.Equal(window.Area, window.Area.Intersect(new Rect(0, 0, 1000, 800))));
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
    public void ControlWClosesTheFrontWindowAndTheLastOneEndsTheDesktop()
    {
        Open("First");
        Open("Second");

        Update(keys: Letter('w'));
        Assert.Equal(["Second closed"], events);
        Assert.False(session.IsFinished);

        Update(keys: Letter('w'));
        Assert.True(session.IsFinished);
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

        var (text, x, _, _, _) = painter.Texts[0];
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
        Assert.Equal(window.Content, painter.Texts[^1].Clip);
    }
}
