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
}
