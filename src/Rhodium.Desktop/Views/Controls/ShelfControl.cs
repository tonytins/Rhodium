using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Views.Controls;

/// <summary>Something on a shelf.</summary>
/// <param name="Name">What code knows it by, or <see langword="null"/>.</param>
/// <param name="Text">What it's called, which shows over it.</param>
/// <param name="Icon">Where its icon is, or <see langword="null"/> for its first letter.</param>
public sealed record ShelfItem(string? Name, string Text, string? Icon = null)
{
    /// <summary>Whether it has a mark under it, as an app that's open does.</summary>
    public bool IsOpen { get; init; }

    /// <summary>Whether it's a window rather than an app, so its icon is shown in a small one.</summary>
    public bool IsWindow { get; init; }

    /// <summary>What it belongs with. A line goes between one group and the next.</summary>
    public string? Group { get; init; }
}

/// <summary>
/// A row of icons, each of which opens something. It's as wide as they are, and they get smaller when there are more than fit.
/// </summary>
/// <remarks>From VentureOS's Shelf.</remarks>
internal sealed class ShelfControl(ShelfElement element, IControlHost host) : Control(element, host)
{
    /// <summary>How far across an icon is, while they all fit.</summary>
    public const int IconSize = 42;

    /// <summary>The smallest one gets. Past that, the last ones are left out.</summary>
    public const int LeastIconSize = 20;

    private const int Sides = 10;
    private const int Ends = 7;

    private int? held;
    private bool isHeldOver;

    public IReadOnlyList<ShelfItem> Items { get; private set; } = [];

    /// <summary>How far across its icons are now.</summary>
    public int Icon { get; private set; } = IconSize;

    /// <summary>How many of its items there's room for.</summary>
    public int Shown { get; private set; }

    /// <summary>Which one the keyboard is on.</summary>
    public int? Chosen { get; private set; }

    /// <summary>Which one the mouse is over.</summary>
    public int? Pointed { get; private set; }

    /// <summary>Which one is held down with the mouse still on it.</summary>
    public int? Down => isHeldOver ? held : null;

    private int Gap => GapFor(Icon);

    public override int HeightAt(int width) => Icon + (Ends * 2);

    /// <summary>Works out how big its icons can be, and how big that makes it.</summary>
    /// <param name="most">The widest it can be.</param>
    public (int Width, int Height) Fit(int most)
    {
        Icon = IconSize;
        while (Icon > LeastIconSize && WidthOf(Items.Count) > most)
            Icon--;
        Shown = Items.Count;
        while (Shown > 0 && WidthOf(Shown) > most)
            Shown--;
        return Shown == 0 ? (0, 0) : (WidthOf(Shown), Icon + (Ends * 2));
    }

    /// <summary>Replaces what's on it. The keyboard stays on what it was on, if that's still there.</summary>
    public void SetItems(IReadOnlyList<ShelfItem> items)
    {
        var name = Chosen is { } index ? Items[index].Name : null;
        Items = items;

        // It's fitted again before the next frame, but this one can still be drawn first.
        Shown = Math.Min(Shown, items.Count);
        (held, isHeldOver, Pointed) = (null, false, null);
        if (Chosen is not { } was)
            return;
        var same = name is null ? -1 : items.ToList().FindIndex(item => item.Name == name);
        Chosen = same >= 0 ? same : items.Count == 0 ? null : Math.Min(was, items.Count - 1);
    }

    /// <summary>Where an icon is, in the view.</summary>
    public Rect PlaceOf(int index) => new(Area.X + Sides + (index * (Icon + Gap)) + (LinesBefore(index) * Gap), Area.Y + Ends, Icon, Icon);

    /// <summary>Whether a line comes before an item.</summary>
    public bool HasLineBefore(int index) => index > 0 && Items[index].Group != Items[index - 1].Group;

    /// <summary>What's at a point. The room around an icon counts as the icon, so there's nothing between them to miss on.</summary>
    public int? At(int x, int y)
    {
        if (!Area.Contains(x, y))
            return null;
        for (var index = 0; index < Shown; index++)
        {
            var place = PlaceOf(index);
            if (x >= place.X - (Gap / 2) && x <= place.Right + (Gap / 2))
                return index;
        }

        return null;
    }

    public override void PointerDown(int x, int y, int clicks)
    {
        held = At(x, y);
        isHeldOver = held is not null;
        Host.Redraw();
    }

    public override void PointerMoved(int x, int y)
    {
        var isOver = held is not null && At(x, y) == held;
        if (isOver == isHeldOver)
            return;
        isHeldOver = isOver;
        Host.Redraw();
    }

    public override void PointerUp(int x, int y)
    {
        var pressed = Down;
        PointerLost();
        if (pressed is { } index)
            ReportOpened(index);
    }

    public override void PointerLost()
    {
        if (held is not null)
            Host.Redraw();
        (held, isHeldOver) = (null, false);
    }

    public override void PointerOver(int x, int y) => Point(At(x, y));

    public override void PointerGone() => Point(null);

    public override void KeyboardCame(bool isFromKeyboard)
    {
        if (isFromKeyboard && Shown > 0)
            Chosen = Math.Min(Chosen ?? 0, Shown - 1);
    }

    public override void KeyboardLeft() => Chosen = null;

    public override bool Press(KeyPress key, TimeSpan now)
    {
        if (key.Control || Chosen is not { } from || Shown == 0)
            return false;

        switch (key.Key)
        {
            case DesktopKey.Left:
                Choose((from + Shown - 1) % Shown);
                return true;
            case DesktopKey.Right:
                Choose((from + 1) % Shown);
                return true;
            case DesktopKey.Home:
                Choose(0);
                return true;
            case DesktopKey.End:
                Choose(Shown - 1);
                return true;
            case DesktopKey.Enter:
            case DesktopKey.Character when key.Character == ' ':
                ReportOpened(from);
                return true;
            case DesktopKey.Character:
                for (var step = 1; step <= Shown; step++)
                {
                    var index = (from + step) % Shown;
                    if (!Items[index].Text.StartsWith(key.Character.ToString(), StringComparison.OrdinalIgnoreCase))
                        continue;
                    Choose(index);
                    return true;
                }

                return false;
            default:
                return false;
        }
    }

    // The gap shrinks with the icons, and keeps enough that they don't touch.
    private static int GapFor(int icon) => Math.Max(4, icon * 9 / IconSize);

    private int WidthOf(int count) =>
        count == 0 ? 0 : (Sides * 2) + (count * Icon) + ((count - 1 + LinesBefore(count - 1)) * Gap);

    // Each line takes as much room again as there is between two icons.
    private int LinesBefore(int index)
    {
        var lines = 0;
        for (var item = 1; item <= index; item++)
        {
            if (HasLineBefore(item))
                lines++;
        }

        return lines;
    }

    private void Choose(int index)
    {
        Chosen = index;
        Host.Redraw();
    }

    private void Point(int? index)
    {
        if (Pointed == index)
            return;
        Pointed = index;
        Host.Redraw();
    }

    private void ReportOpened(int index) =>
        Host.Report(new ViewEvent(Element.Name!, ViewEventKind.Opened) { Index = index, Item = Items[index].Name });
}
