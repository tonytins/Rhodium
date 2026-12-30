using Rhodium.Desktop.Views;
using Rhodium.Desktop.Views.Controls;
using Rhodium.Interface.Documents;

namespace Rhodium.Tests.Views;

/// <summary>A shelf as a person uses it, through the view that holds it.</summary>
public sealed class ShelfTests
{
    private readonly InterfaceView view = new(InterfaceReader.Parse("""<Interface><Panel/><Shelf name="shelf"/></Interface>"""), new FakeTypeface());

    private ShelfElement Element => (ShelfElement)view.Document.Find("shelf")!;

    private ShelfControl Shelf => (ShelfControl)view.ControlOf(Element)!;

    private void Put(int most, params ShelfItem[] items)
    {
        view.SetItems(Element, items);
        view.Fit(most);
        view.AreaOf(Element);
    }

    private static ShelfItem[] Many(int count) => [.. Enumerable.Range(0, count).Select(index => new ShelfItem($"{index}", $"Item {index}"))];

    private string Opened() => string.Join(' ', view.TakeEvents().Select(happened => $"{happened.Kind}={happened.Item}"));

    private void Press(DesktopKey key, char character = '\0') => view.Press(new KeyPress(key, character), TimeSpan.Zero);

    [Fact]
    public void ItsAsWideAsWhatsOnIt()
    {
        Put(1000);
        Assert.Equal((0, 0), (view.Width, view.Height));

        Put(1000, Many(3));
        Assert.Equal(((2 * 10) + (3 * 42) + (2 * 9), 56), (view.Width, view.Height));

        // A line between groups takes a gap of its own.
        var alone = view.Width;
        Put(1000, new("a", "A") { Group = "apps" }, new("b", "B") { Group = "apps" }, new("c", "C") { Group = "windows" });
        Assert.Equal(alone + 9, view.Width);
    }

    [Theory]
    [InlineData(30)]
    [InlineData(60)]
    [InlineData(500)]
    public void MoreThanFitGetSmallerUntilTheLastAreLeftOut(int count)
    {
        Put(1000, Many(count));

        Assert.InRange(view.Width, 1, 1000);
        Assert.InRange(Shelf.Icon, ShelfControl.LeastIconSize, ShelfControl.IconSize - 1);
        Assert.Equal(count == 30, Shelf.Shown == count);
        Assert.True(Shelf.PlaceOf(Shelf.Shown - 1).Right <= view.Width);
    }

    [Fact]
    public void LettingGoOnWhatWasPressedOpensIt()
    {
        Put(1000, Many(3));
        var (first, second) = (Shelf.PlaceOf(0), Shelf.PlaceOf(1));

        view.PointerDown(second.X + 1, second.Y + 1, TimeSpan.Zero);
        Assert.Equal(1, Shelf.Down);
        view.PointerMoved(first.X + 1, first.Y + 1);
        Assert.Null(Shelf.Down);
        view.PointerUp(first.X + 1, first.Y + 1);
        Assert.Equal("", Opened());

        view.PointerDown(second.X + 1, second.Y + 1, TimeSpan.Zero);
        view.PointerUp(second.X + 1, second.Y + 1);
        Assert.Equal("Opened=1", Opened());
    }

    [Fact]
    public void WhatChangesUnderTheMouseIsntOpened()
    {
        Put(1000, Many(3));
        var place = Shelf.PlaceOf(1);
        view.PointerDown(place.X + 1, place.Y + 1, TimeSpan.Zero);

        Put(1000, Many(4));
        view.PointerUp(place.X + 1, place.Y + 1);

        Assert.Equal("", Opened());
    }

    [Fact]
    public void TheKeyboardGoesAroundIt()
    {
        Put(1000, new("a", "Apple"), new("b", "Banana"), new("c", "Cherry"));
        view.Focus(Element);

        Press(DesktopKey.Enter);
        Press(DesktopKey.Left);
        Press(DesktopKey.Enter);
        Press(DesktopKey.Right);
        Press(DesktopKey.Character, 'b');
        Press(DesktopKey.Character, ' ');

        Assert.Equal("Opened=a Opened=c Opened=b", Opened());
    }

    [Fact]
    public void TheKeyboardStaysOnWhatItWasOn()
    {
        Put(1000, new("a", "Apple"), new("b", "Banana"));
        view.Focus(Element);
        Press(DesktopKey.Right);

        Put(1000, new("c", "Cherry"), new("a", "Apple"), new("b", "Banana"));
        Assert.Equal(2, Shelf.Chosen);

        Put(1000, new ShelfItem("a", "Apple"));
        Assert.Equal(0, Shelf.Chosen);

        Put(1000);
        Assert.Null(Shelf.Chosen);
    }

    private void PutInBar(int width, params ShelfItem[] items)
    {
        view.SetItems(Element, items);
        view.FitInBar(width, 26);
        view.AreaOf(Element);
    }

    [Theory]
    [InlineData(3, 158, false)]
    [InlineData(8, 121, false)]
    [InlineData(12, 79, false)]
    [InlineData(13, 0, true)]
    [InlineData(200, 0, true)]
    public void ButtonsInTheBarGetNarrowerAndThenScroll(int count, int across, bool scrolls)
    {
        PutInBar(1000, Many(count));

        Assert.Equal(scrolls, Shelf.Scrolls);
        var widths = Enumerable.Range(0, Shelf.Shown).Select(index => Shelf.PlaceOf(index).Width).Distinct();
        if (!scrolls)
            Assert.Equal([across], widths);
        Assert.All(widths, width => Assert.InRange(width, ShelfControl.LeastButtonWidth, ShelfControl.ButtonWidth));
        Assert.True(Shelf.PlaceOf(Shelf.Shown - 1).Right <= (scrolls ? Shelf.LaterArrow.X : 1000));
        Assert.Equal((1000, 26), (view.Width, view.Height));
    }

    [Fact]
    public void EveryButtonInTheBarCanBeReachedByMouseAndByKeyboard()
    {
        PutInBar(400, Many(20));
        HashSet<string> clicked = [], pressed = [];
        for (var turn = 0; turn < 20; turn++)
        {
            for (var index = Shelf.First; Shelf.IsShown(index); index++)
            {
                var place = Shelf.PlaceOf(index);
                view.PointerDown(place.X + 5, 5, TimeSpan.FromSeconds(turn));
                view.PointerUp(place.X + 5, 5);
                clicked.Add(Assert.Single(view.TakeEvents()).Item!);
            }

            view.PointerDown(Shelf.LaterArrow.X + 5, 5, TimeSpan.FromSeconds(turn));
            view.PointerUp(Shelf.LaterArrow.X + 5, 5);
            Assert.Empty(view.TakeEvents());
        }

        Assert.Equal(20, clicked.Count);
        Assert.False(Shelf.IsShown(0));

        view.Unfocus();
        view.Focus(Element);
        for (var turn = 0; turn < 20; turn++)
        {
            Press(DesktopKey.Right);
            Assert.True(Shelf.IsShown(Shelf.Chosen!.Value));
            Press(DesktopKey.Enter);
            pressed.Add(Assert.Single(view.TakeEvents()).Item!);
        }

        Assert.Equal(20, pressed.Count);
    }

    [Fact]
    public void TheWindowInFrontShowsWhenItChangesAndNotOtherwise()
    {
        var items = Many(20);
        items[15] = items[15] with { IsFront = true };
        PutInBar(400, items);
        Assert.True(Shelf.IsShown(15));

        view.PointerDown(Shelf.EarlierArrow.X + 5, 5, TimeSpan.Zero);
        view.PointerUp(Shelf.EarlierArrow.X + 5, 5);
        var first = Shelf.First;
        Assert.False(Shelf.IsShown(15));

        // Another opening leaves someone where they've scrolled to.
        PutInBar(400, [.. items, new ShelfItem("new", "New")]);
        Assert.Equal(first, Shelf.First);

        // With fewer, there's nothing to scroll past.
        PutInBar(400, Many(2));
        Assert.Equal(0, Shelf.First);
    }

    [Fact]
    public void AButtonAddedToTheBarFitsAtOnce()
    {
        PutInBar(1000, Many(2));
        view.SetItems(Element, Many(3));

        Assert.False(Shelf.Scrolls);
        Assert.Equal(3, Shelf.Shown);
    }

    [Fact]
    public void AShelfInTheBarIsIconsAgainOutOfIt()
    {
        PutInBar(400, Many(20));
        Press(DesktopKey.End);
        Put(1000, Many(3));

        Assert.False(Shelf.IsInBar);
        Assert.Equal(3, Shelf.Shown);
        Assert.Equal(ShelfControl.IconSize, Shelf.PlaceOf(0).Width);
    }
}
