using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Views.Controls;

/// <summary>
/// A list or a grid: things to choose one of. They differ in where each thing goes, and in how many an arrow passes.
/// </summary>
internal sealed class ItemsControl(ItemsElement element, IControlHost host) : Control(element, host)
{
    public const int CellWidth = 78;
    public const int CellHeight = 82;

    // From the top of one row of cells to the next.
    private const int CellPitch = CellHeight + 4;
    private const int GridEnds = 8;

    public ItemsElement Kind => (ItemsElement)Element;

    public bool IsGrid => Element is GridElement;

    public IReadOnlyList<InterfaceItem> Items { get; private set; } = element.Items;

    /// <summary>Which is chosen, counting from 0, or <see langword="null"/>. One that chooses a pane always has one.</summary>
    public int? Chosen { get; private set; } = element.Items.Any(item => item.Pane is not null) ? 0 : null;

    public ScrollBar Bar { get; } = new();

    /// <summary>What's inside its edge, scroll bar and all.</summary>
    public Rect Inside => Kind.HasFrame ? Area.Inset(1) : Area;

    /// <summary>The pane that shows, or <see langword="null"/> when it isn't what chooses them.</summary>
    public string? Pane => Chosen is { } index ? Items[index].Pane : null;

    /// <summary>Whether it chooses the pane, so it can't be left with nothing chosen, or given other items.</summary>
    public bool ChoosesPane => Pane is not null;

    /// <summary>The first thing that can be seen, and just past the last.</summary>
    public (int First, int End) Seen
    {
        get
        {
            var pitch = IsGrid ? CellPitch : RowHeight;
            var first = Math.Max(0, (Bar.Offset - (IsGrid ? GridEnds : 0)) / pitch);
            var last = (Bar.Offset + Inside.Height) / pitch;
            var columns = Columns(Room);
            return (Math.Min(Items.Count, first * columns), (int)Math.Min(Items.Count, (last + 1L) * columns));
        }
    }

    private int RowHeight => Element is ListElement { IsInSidebar: true } ? DesktopLook.SidebarRowHeight : DesktopLook.RowHeight;

    // How wide things can be, beside the bar.
    private int Room => Inside.Width - (Bar.IsShown ? ScrollBar.Width : 0);

    public override int HeightAt(int width)
    {
        var edges = Kind.HasFrame ? 2 : 0;
        return ContentHeight(width - edges) + edges;
    }

    /// <summary>Replaces what it holds. Nothing is chosen afterwards, and it starts at the top.</summary>
    public void SetItems(IReadOnlyList<InterfaceItem> items)
    {
        Items = items;
        Chosen = null;
        Bar.ScrollTo(0);
    }

    /// <summary>Chooses from code, which reports nothing.</summary>
    /// <returns>Whether that's different.</returns>
    public bool SetChosen(int? index)
    {
        var isDifferent = Chosen != index;
        Chosen = index;
        if (index is { } shown)
            Reveal(shown);
        return isDifferent;
    }

    /// <summary>Where one of its things is in the view, which can be past its edge.</summary>
    public Rect PlaceOf(int index)
    {
        var inside = Inside;
        if (!IsGrid)
            return new Rect(inside.X, inside.Y + (index * RowHeight) - Bar.Offset, Room, RowHeight);

        // What's left over goes evenly between the columns, and at both ends.
        var columns = Columns(Room);
        var column = index % columns;
        var spare = Math.Max(0, Room - (columns * CellWidth));
        return new Rect(
            inside.X + (column * CellWidth) + (spare * (column + 1) / (columns + 1)),
            inside.Y + GridEnds + (index / columns * CellPitch) - Bar.Offset,
            Math.Min(CellWidth, Room),
            CellHeight);
    }

    /// <summary>What's at a point in the view, or <see langword="null"/>.</summary>
    public int? At(int x, int y)
    {
        if (!Inside.Contains(x, y) || Bar.Track.Contains(x, y))
            return null;

        var (first, end) = Seen;
        for (var index = first; index < end; index++)
        {
            if (PlaceOf(index).Contains(x, y))
                return index;
        }

        return null;
    }

    /// <summary>Scrolls until one can be seen.</summary>
    public void Reveal(int index)
    {
        var place = PlaceOf(index).Offset(0, Bar.Offset - Inside.Y);
        if (!Area.IsEmpty && Bar.Reveal(IsGrid && index < Columns(Room) ? 0 : place.Y, place.Height))
            Host.Redraw();
    }

    public override void PointerDown(int x, int y, int clicks)
    {
        if (Bar.Track.Contains(x, y))
        {
            Bar.PointerDown(y);
            Host.Redraw();
            return;
        }

        var at = At(x, y);
        if (at is null && ChoosesPane)
            return;

        // The first click of the two may have been on something else.
        var isSame = at == Chosen;
        Choose(at);
        if (clicks == 2 && isSame && at is not null)
            ReportChosen(ViewEventKind.Opened);
    }

    public override void PointerMoved(int x, int y)
    {
        if (Bar.PointerMoved(y))
            Host.Redraw();
    }

    public override void PointerLost()
    {
        if (Bar.IsHeld)
            Host.Redraw();
        Bar.Release();
    }

    public override void Scroll(int distance)
    {
        if (Bar.ScrollBy(distance))
            Host.Redraw();
    }

    public override bool Press(KeyPress key, TimeSpan now)
    {
        if (key.Control || Items.Count == 0)
            return false;

        if (key.Key == DesktopKey.Enter)
        {
            if (Chosen is null)
                return false;
            ReportChosen(ViewEventKind.Opened);
            return true;
        }

        var target = key.Key == DesktopKey.Character ? StartingWith(key.Character) : Target(key.Key);
        if (target is not { } index)
            return false;
        Choose(index);
        return true;
    }

    protected override void Arranged(Rect corner)
    {
        // Fewer columns only make it taller, so a grid that needs the bar still does once the bar has taken its room.
        var inside = Inside;
        var height = ContentHeight(inside.Width);
        if (height > inside.Height)
            height = ContentHeight(inside.Width - ScrollBar.Width);
        Bar.Arrange(inside, height, inside.Height, corner);
    }

    private static int Columns(bool isGrid, int width) => isGrid ? Math.Max(1, width / CellWidth) : 1;

    private int Columns(int width) => Columns(IsGrid, width);

    private int ContentHeight(int width)
    {
        if (!IsGrid)
            return Items.Count * RowHeight;
        var columns = Columns(width);
        var rows = (Items.Count + columns - 1) / columns;
        return rows == 0 ? 0 : (rows * CellPitch) - (CellPitch - CellHeight) + (GridEnds * 2);
    }

    private int? Target(DesktopKey key)
    {
        var last = Items.Count - 1;
        var columns = Columns(Room);
        var page = Math.Max(1, Inside.Height / (IsGrid ? CellPitch : RowHeight)) * columns;
        int? step = key switch
        {
            DesktopKey.Up => -columns,
            DesktopKey.Down => columns,
            DesktopKey.Left when IsGrid => -1,
            DesktopKey.Right when IsGrid => 1,
            DesktopKey.PageUp => -page,
            DesktopKey.PageDown => page,
            _ => null,
        };
        if (step is null)
            return key switch { DesktopKey.Home => 0, DesktopKey.End => last, _ => null };
        if (Chosen is not { } from)
            return 0;

        // Going down from above a row that's cut short comes to its last one. Otherwise, a step off the end stays put.
        var to = from + step.Value;
        if (key is DesktopKey.PageUp or DesktopKey.PageDown)
            return Math.Clamp(to, 0, last);
        if (key == DesktopKey.Down && to > last && from / columns < last / columns)
            return last;
        return to < 0 || to > last ? from : to;
    }

    // The next one that starts with it, going around, so pressing it again moves on.
    private int? StartingWith(char character)
    {
        if (char.IsControl(character) || character == ' ')
            return null;
        var from = Chosen ?? -1;
        for (var step = 1; step <= Items.Count; step++)
        {
            var index = (from + step) % Items.Count;
            if (Items[index].Text.StartsWith(character.ToString(), StringComparison.OrdinalIgnoreCase))
                return index;
        }

        return null;
    }

    private void Choose(int? index)
    {
        if (index is { } shown)
            Reveal(shown);
        if (index == Chosen)
            return;

        Chosen = index;
        Host.Redraw();
        if (ChoosesPane)
            Host.Rearrange();
        ReportChosen(ViewEventKind.Chosen);
    }

    private void ReportChosen(ViewEventKind kind) => Host.Report(new ViewEvent(Element.Name!, kind)
    {
        Index = Chosen,
        Item = Chosen is { } index ? Items[index].Name : null,
    });
}
