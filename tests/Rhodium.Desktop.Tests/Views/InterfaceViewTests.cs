using Rhodium.Desktop.Views;
using Rhodium.Interface.Documents;

namespace Rhodium.Tests.Views;

public sealed class InterfaceViewTests
{
    private readonly InterfaceView view = new(InterfaceReader.Parse("""
        <Interface>
          <Window width="200" height="100"/>
          <Button name="one" x="0" y="0" width="50" height="20" keys="1 Escape"/>
          <Button name="two" x="60" y="0" width="50" height="20"/>
          <Button name="done" x="120" y="0" width="50" height="20" default="true"/>
        </Interface>
        """), new FakeTypeface());

    private ButtonElement Button(string name) => (ButtonElement)view.Document.Find(name)!;

    private string? Press(DesktopKey key, char character = '\0', bool shift = false, bool control = false) =>
        view.Press(new KeyPress(key, character, control, shift), TimeSpan.Zero)?.Name;

    [Fact]
    public void LettingGoOnAButtonPressesIt()
    {
        view.PointerDown(10, 10);
        Assert.True(view.IsDown(Button("one")));

        Assert.Equal("one", view.PointerUp(12, 12)?.Name);
        Assert.False(view.IsDown(Button("one")));
    }

    [Fact]
    public void LettingGoSomewhereElseChangesNothing()
    {
        view.PointerDown(10, 10);
        view.PointerMoved(70, 10);
        Assert.False(view.IsDown(Button("one")));
        Assert.False(view.IsDown(Button("two")));

        Assert.Null(view.PointerUp(70, 10));
    }

    [Fact]
    public void AButtonsOwnKeyPressesIt()
    {
        Assert.Equal("one", Press(DesktopKey.Character, '1'));
        Assert.Equal("one", Press(DesktopKey.Escape));
        Assert.Null(Press(DesktopKey.Character, '2'));
        Assert.Null(Press(DesktopKey.Character, '1', control: true));
    }

    [Fact]
    public void EnterPressesTheDefaultUntilTheKeyboardIsOnAnother()
    {
        Assert.Equal("done", Press(DesktopKey.Enter));
        Assert.Null(Press(DesktopKey.Character, ' '));

        Press(DesktopKey.Tab);
        Press(DesktopKey.Tab);

        Assert.Equal("two", Press(DesktopKey.Enter));
        Assert.Equal("two", Press(DesktopKey.Character, ' '));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EnterAnswersAgainOnceSomeoneTypesOrClicks(bool isClick)
    {
        Press(DesktopKey.Tab);
        Press(DesktopKey.Tab);

        if (isClick)
        {
            view.PointerDown(10, 10);
            view.PointerUp(10, 10);
        }
        else
        {
            Press(DesktopKey.Character, '1');
        }

        Assert.Equal("done", Press(DesktopKey.Enter));
    }

    [Fact]
    public void TabGoesAroundBothWaysAndSkipsWhatsTurnedOff()
    {
        view.SetDisabled(Button("two"), true);

        List<string?> visited = [];
        for (var count = 0; count < 3; count++)
        {
            Press(DesktopKey.Tab);
            visited.Add(view.Focused?.Name);
        }

        Press(DesktopKey.Tab, shift: true);
        visited.Add(view.Focused?.Name);
        Assert.Equal(["one", "done", "one", "done"], visited);
    }

    [Fact]
    public void AButtonThatsTurnedOffAnswersNothing()
    {
        Press(DesktopKey.Tab);
        view.PointerDown(10, 10);

        view.SetDisabled(Button("one"), true);
        view.SetDisabled(Button("done"), true);

        Assert.Null(view.Focused);
        Assert.Null(view.PointerUp(10, 10));
        Assert.Null(Press(DesktopKey.Character, '1'));
        Assert.Null(Press(DesktopKey.Enter));
        view.PointerDown(10, 10);
        Assert.Null(view.PointerUp(10, 10));
    }

    [Fact]
    public void TabWithEverythingTurnedOffGoesNowhere()
    {
        foreach (var name in (string[])["one", "two", "done"])
            view.SetDisabled(Button(name), true);

        Press(DesktopKey.Tab);

        Assert.Null(view.Focused);
    }

    [Fact]
    public void AKeyShowsItsButtonPushedForAMoment()
    {
        Press(DesktopKey.Character, '1');
        view.NeedsDrawing = false;

        view.Tick(InterfaceView.KeyFlash / 2);
        Assert.True(view.IsDown(Button("one")));
        Assert.False(view.NeedsDrawing);

        view.Tick(InterfaceView.KeyFlash);
        Assert.False(view.IsDown(Button("one")));
        Assert.True(view.NeedsDrawing);
    }

    [Fact]
    public void SayingTheSameThingAgainDrawsNothing()
    {
        view.NeedsDrawing = false;

        view.SetText(Button("one"), "");
        view.SetChecked(Button("one"), false);
        view.SetDisabled(Button("one"), false);
        view.PointerDown(199, 99);

        Assert.False(view.NeedsDrawing);
    }
}
