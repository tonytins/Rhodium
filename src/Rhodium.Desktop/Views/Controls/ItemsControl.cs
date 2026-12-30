using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Views.Controls;

/// <summary>
/// A list or a grid: things to choose one of. They differ in where each thing goes, and in how many an arrow passes. A grid that
/// flows down never scrolls: its app hears how many fit, and has to say when there are more.
/// </summary>
internal sealed class ItemsControl : ChoiceControl
{
    /// <summary>The room between an icon in a grid and the edge of what marks it as chosen.</summary>
    public const int PlateSides = 4;

    /// <inheritdoc cref="PlateSides"/>
    public const int PlateEnds = 3;

    private const int GridEnds = 8;

    // Around an icon and its plate, and the name below them.
    private int CellSides => Element is GridElement { IsLarge: true } ? 8 : 22;
    private const int CellEnds = 28;

    private int? fits;

    public ItemsControl(ItemsElement element, IControlHost host)
        : base(element, host)
    {
        HasIcons = HaveIcons(element.Items);
        StartOver();
    }

    public ItemsElement Kind => (ItemsElement)Element;

    public bool IsGrid => Element is GridElement;

    /// <summary>How many of its things there's room for, when it can't scroll to the rest. Otherwise, it's all of them.</summary>
    public int Fits => FlowsDown ? PerColumn * Columns(Room) : int.MaxValue;

    /// <summary>How big the icons in a grid are. A large one's are the shape of a screen.</summary>
    public (int Width, int Height) IconSize =>
        Element is GridElement { IsLarge: true } ? (DesktopLook.LargeIconWidth, DesktopLook.LargeIconHeight) : (DesktopLook.IconSize, DesktopLook.IconSize);

    /// <summary>Whether any of its things has an icon. In a list, the names of those that don't line up with the ones that do.</summary>
    public bool HasIcons { get; private set; }

    public override bool NeedsChoice => Items is [{ Pane: not null }, ..];

    public ScrollBar Bar { get; } = new();

    /// <summary>What's inside its edge, scroll bar and all.</summary>
    public Rect Inside => Kind.HasFrame ? Area.Inset(1) : Area;

    public override Rect KeyboardPlace => Chosen is { } index ? PlaceOf(index).Intersect(Area) : Area;

    /// <summary>The pane that shows, or <see langword="null"/> when it isn't what chooses them.</summary>
    public string? Pane => Chosen is { } index ? Items[index].Pane : null;

    /// <summary>Whether it chooses the pane, so it can't be left with nothing chosen, or given other items.</summary>
    public bool ChoosesPane => Pane is not null;

    /// <summary>The first thing that can be seen, and just past the last.</summary>
    public (int First, int End) Seen
    {
        get
        {
            if (FlowsDown)
                return (0, Math.Min(Items.Count, Fits));
            var pitch = IsGrid ? CellPitch : RowHeight;
            var first = Math.Max(0, (Bar.Offset - (IsGrid ? GridEnds : 0)) / pitch);
            var last = (Bar.Offset + Inside.Height) / pitch;
            var columns = Columns(Room);
            return (Math.Min(Items.Count, first * columns), (int)Math.Min(Items.Count, (last + 1L) * columns));
        }
    }

    private static bool HaveIcons(IReadOnlyList<InterfaceItem> items) => items.Any(item => item.Icon is not null);

    private bool FlowsDown => Element is GridElement { FlowsDown: true };

    private int PerColumn => Math.Max(1, (Inside.Height - (GridEnds * 2) + CellPitch - CellHeight) / CellPitch);

    private int CellWidth => IconSize.Width + (PlateSides * 2) + CellSides;

    private int CellHeight => IconSize.Height + (PlateEnds * 2) + CellEnds;

    // From the top of one row of cells to the next.
    private int CellPitch => CellHeight + 4;

    private int RowHeight => Element is ListElement { IsInSidebar: true } ? DesktopLook.SidebarRowHeight : DesktopLook.RowHeight;

    // How wide things can be, beside the bar.
    private int Room => Inside.Width - (Bar.IsShown ? ScrollBar.Width : 0);

    public override int HeightAt(int width)
    {
        var edges = Kind.HasFrame ? 2 : 0;
        return ContentHeight(width - edges) + edges;
    }

    /// <summary>Replaces what it holds, and starts at the top.</summary>
    public override void SetItems(IReadOnlyList<InterfaceItem> items)
    {
        HasIcons = HaveIcons(items);
        base.SetItems(items);
        Bar.ScrollTo(0);
    }

    public override Rect PlaceOf(int index)
    {
        var inside = Inside;
        if (!IsGrid)
            return new Rect(inside.X, inside.Y + (index * RowHeight) - Bar.Offset, Room, RowHeight);

        if (FlowsDown)
            return new Rect(inside.X + (index / PerColumn * CellWidth), inside.Y + GridEnds + (index % PerColumn * CellPitch), Math.Min(CellWidth, Room), CellHeight);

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

    public override void Reveal(int index)
    {
        if (FlowsDown)
            return;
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

    public override bool Scroll(int distance)
    {
        if (Bar.ScrollBy(distance))
            Host.Redraw();
        return Bar.IsShown;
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

        var target = key.Key == DesktopKey.Character ? StartingWith(key.Character, Chosen) : FlowsDown ? TargetFlowingDown(key.Key) : Target(key.Key);
        if (target is not { } index || index >= Fits)
            return false;
        Choose(index);
        return true;
    }

    protected override void Arranged(Rect corner)
    {
        if (FlowsDown)
        {
            HearHowManyFit();
            return;
        }

        // Fewer columns only make it taller, so a grid that needs the bar still does once the bar has taken its room.
        var inside = Inside;
        var height = ContentHeight(inside.Width);
        if (height > inside.Height)
            height = ContentHeight(inside.Width - ScrollBar.Width);
        Bar.Arrange(inside, height, inside.Height, corner);
    }

    /// <summary>Tells the app how many fit has changed, unless it's hidden.</summary>
    public void ReportFits()
    {
        if (fits is not null)
            Report(ViewEventKind.Resized);
    }

    // As a region does, it says nothing about its first size, or about being hidden.
    private void HearHowManyFit()
    {
        if (Area.IsEmpty)
            return;
        var isNew = fits is { } known && known != Fits;
        fits = Fits;
        if (isNew)
            ReportFits();
    }

    private int Columns(int width) => IsGrid ? Math.Max(1, width / CellWidth) : 1;

    private int ContentHeight(int width)
    {
        if (!IsGrid)
            return Items.Count * RowHeight;
        var columns = Columns(width);
        var rows = (Items.Count + columns - 1) / columns;
        return rows == 0 ? 0 : (rows * CellPitch) - (CellPitch - CellHeight) + (GridEnds * 2);
    }

    private int? TargetFlowingDown(DesktopKey key)
    {
        var last = Seen.End - 1;
        int? step = key switch
        {
            DesktopKey.Up => -1,
            DesktopKey.Down => 1,
            DesktopKey.Left => -PerColumn,
            DesktopKey.Right => PerColumn,
            _ => null,
        };
        if (step is null)
            return key switch { DesktopKey.Home or DesktopKey.PageUp => 0, DesktopKey.End or DesktopKey.PageDown => last, _ => null };
        if (Chosen is not { } from)
            return 0;

        // Going right from beside a column that's cut short comes to its last one.
        var to = from + step.Value;
        if (key == DesktopKey.Right && to > last && from / PerColumn < last / PerColumn)
            return last;
        return to < 0 || to > last ? from : to;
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

    public override bool ChangesWhatShows => ChoosesPane;

    protected override void ChoiceMade()
    {
        if (ChoosesPane)
            Host.Rearrange();
    }
}
