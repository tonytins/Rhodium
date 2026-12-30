using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Menus;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Shells;
using Rhodium.Interface.Documents;

namespace Rhodium.Tests.Menus;

public sealed class MenuBarTests
{
    private readonly MenuBar bar = new(new FakeTypeface(), new DesktopRoom(600, 400));
    private bool isDisabled = true;

    public MenuBarTests() => bar.Show(
    [
        new("One", BarTitle.Plain, [new("Apple"), MenuLine.Separator, new("Off") { Disabled = () => isDisabled }, new("Banana")]),
        new("Two", BarTitle.Plain,
        [
            new("Cherry"),
            new("More") { Submenu = [new("Deep"), new("Deeper") { Submenu = [new("Deepest")] }] },
            new("Date"),
        ]),
    ]);

    private void Press(params DesktopKey[] keys)
    {
        foreach (var key in keys)
            bar.Press(new KeyPress(key));
    }

    private string? Lit => bar.Open[^1].LitLine?.Title;

    private (int X, int Y) Row(int level, int index)
    {
        var row = bar.Open[level].RowAt(index);
        return (row.X + 5, row.Y + 5);
    }

    private void Move((int X, int Y) to, double at) => bar.PointerMoved(to.X, to.Y, TimeSpan.FromSeconds(at));

    [Fact]
    public void ArrowsSkipWhatCantBeChosenAndGoAround()
    {
        bar.OpenFirst();
        Assert.Equal("Apple", Lit);
        Press(DesktopKey.Down);
        Assert.Equal("Banana", Lit);
        Press(DesktopKey.Down);
        Assert.Equal("Apple", Lit);

        isDisabled = false;
        Press(DesktopKey.Up, DesktopKey.Up);
        Assert.Equal("Off", Lit);
    }

    [Fact]
    public void ALetterGoesToTheNextLineThatStartsWithIt()
    {
        bar.OpenFirst();
        Assert.Null(bar.Press(new KeyPress(DesktopKey.Character, 'b')));
        Assert.Equal("Banana", Lit);
        bar.Press(new KeyPress(DesktopKey.Character, 'o'));
        Assert.Equal("Banana", Lit);
    }

    [Fact]
    public void LeftAndRightGoThroughSubmenusAndThenMenus()
    {
        bar.OpenFirst();
        Press(DesktopKey.Right, DesktopKey.Down, DesktopKey.Right, DesktopKey.Down, DesktopKey.Right);
        Assert.Equal("Deepest", Lit);

        Press(DesktopKey.Left, DesktopKey.Left);
        Assert.Equal((1, "More"), (bar.Open.Count, Lit));
        Press(DesktopKey.Left);
        Assert.Equal(0, bar.OpenIndex);
        Press(DesktopKey.Left);
        Assert.Equal(1, bar.OpenIndex);
    }

    [Fact]
    public void EnterChoosesAndClosesButOnlyOpensASubmenu()
    {
        bar.OpenFirst();
        Press(DesktopKey.Right, DesktopKey.Down, DesktopKey.Enter);
        Assert.Equal("Deep", Lit);

        Assert.Equal("Deep", bar.Press(new KeyPress(DesktopKey.Enter))?.Title);
        Assert.False(bar.IsOpen);
    }

    [Fact]
    public void AClickOpensAMenuAndAnotherClosesIt()
    {
        var x = bar.Titles[1].X + 3;
        bar.PointerDown(x, 5);
        Assert.Null(bar.PointerUp(x, 5));
        Assert.Equal(1, bar.OpenIndex);

        bar.PointerDown(x, 5);
        bar.PointerUp(x, 5);
        Assert.False(bar.IsOpen);
    }

    [Fact]
    public void LettingGoOffTheMenusClosesThem()
    {
        bar.PointerDown(bar.Titles[0].X + 3, 5);
        Assert.Null(bar.PointerUp(500, 300));
        Assert.False(bar.IsOpen);
    }

    [Fact]
    public void LettingGoOnALineThatsOffChoosesNothing()
    {
        bar.PointerDown(bar.Titles[0].X + 3, 5);
        var (x, y) = Row(0, 2);
        Assert.Null(bar.PointerUp(x, y));
        (x, y) = Row(0, 1);
        Assert.Null(bar.PointerUp(x, y));
        Assert.True(bar.IsOpen);
    }

    [Fact]
    public void ASubmenuOpensOnceTheMouseRestsAndOutlastsAShortCutAcross()
    {
        bar.PointerDown(bar.Titles[1].X + 3, 5);
        Move(Row(0, 1), 1);
        bar.Tick(TimeSpan.FromSeconds(1.1));
        Assert.Single(bar.Open);
        bar.Tick(TimeSpan.FromSeconds(1.3));
        Assert.Equal(2, bar.Open.Count);

        // Across another line on the way in, quickly.
        Move(Row(0, 2), 2);
        Move(Row(1, 0), 2.1);
        bar.Tick(TimeSpan.FromSeconds(3));
        Assert.Equal((2, "Deep"), (bar.Open.Count, Lit));

        // And resting on it.
        Move(Row(0, 2), 4);
        bar.Tick(TimeSpan.FromSeconds(5));
        Assert.Equal((1, "Date"), (bar.Open.Count, Lit));
    }

    [Fact]
    public void WithAMenuOpenTheMouseOpensTheNextTitle()
    {
        Move((bar.Titles[1].X + 3, 5), 1);
        Assert.False(bar.IsOpen);

        bar.OpenFirst();
        Move((bar.Titles[1].X + 3, 5), 1);
        Assert.Equal(1, bar.OpenIndex);
    }

    [Fact]
    public void MenusStayOnTheScreen()
    {
        MenuBar narrow = new(new FakeTypeface(), new DesktopRoom(500, 100));
        narrow.Show([new("A title that takes up most of the bar", BarTitle.Plain, []), new("Another title that's long", BarTitle.Plain,
            [new("Any") { Submenu = [.. Enumerable.Repeat(new MenuLine("Line"), 4)] }])]);
        narrow.PointerDown(narrow.Titles[1].X + 30, 5);
        narrow.Press(new KeyPress(DesktopKey.Down));
        narrow.Press(new KeyPress(DesktopKey.Right));

        Assert.Equal(2, narrow.Open.Count);
        Assert.All(narrow.Open, menu => Assert.InRange(menu.Area.X, 0, 500 - menu.Area.Width));
        Assert.True(narrow.Open[1].Area.Right <= narrow.Open[0].Area.X);
        Assert.InRange(narrow.Open[1].Area.Y, DesktopLook.MenuBarHeight, 100);
    }

    [Fact]
    public void AShortcutFindsItsLineWhateverItsCase()
    {
        bar.Show([new("One", BarTitle.Plain, [new("New") { Shortcut = new Shortcut('n', true, true, false) }])]);

        Assert.Equal("New", bar.Find(new KeyPress(DesktopKey.Character, 'N', Control: true, Shift: true))?.Title);
        Assert.Null(bar.Find(new KeyPress(DesktopKey.Character, 'n', Control: true)));
        Assert.Null(bar.Find(new KeyPress(DesktopKey.Character, 'n', Shift: true)));
    }
}
