using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Views.Controls;

/// <summary>Something on a shelf.</summary>
/// <param name="Name">What code knows it by, or <see langword="null"/>.</param>
/// <param name="Text">What it's called, which shows over it, or on it in the system's bar.</param>
/// <param name="Icon">Where its icon is, or <see langword="null"/> for its first letter.</param>
public sealed record ShelfItem(string? Name, string Text, string? Icon = null)
{
    /// <summary>Whether it has a mark under it, as an app that's open does.</summary>
    public bool IsOpen { get; init; }

    /// <summary>Whether it's a window rather than an app, so its icon is shown in a small one.</summary>
    public bool IsWindow { get; init; }

    /// <summary>Whether it's the window in front.</summary>
    public bool IsFront { get; init; }

    /// <summary>Whether it's a window that's minimized.</summary>
    public bool IsMinimized { get; init; }

    /// <summary>What it belongs with. A line goes between one group and the next.</summary>
    public string? Group { get; init; }
}

/// <summary>
/// A row of icons, each of which opens something. It's as wide as they are, and they get smaller when there are more than fit. In the
/// system's bar, it's a row of buttons with names on them in the room there is, and it scrolls once they're as narrow as they go.
/// </summary>
/// <remarks>From VentureOS's Shelf.</remarks>
internal sealed class ShelfControl(ShelfElement element, IControlHost host) : Control(element, host)
{
    /// <summary>How far across an icon is, while they all fit.</summary>
    public const int IconSize = 42;

    /// <summary>The smallest one gets. Past that, the last ones are left out.</summary>
    public const int LeastIconSize = 20;

    /// <summary>How wide a button is, while they all fit, and the narrowest one gets.</summary>
    public const int ButtonWidth = 158;

    /// <inheritdoc cref="ButtonWidth"/>
    public const int LeastButtonWidth = 76;

    private const int Sides = 10;
    private const int Ends = 7;
    private const int ButtonGap = 4;
    private const int ArrowWidth = 20;

    private (int Width, int Height)? bar;
    private int across;
    private string? frontBefore;

    private int? held;
    private bool isHeldOver;

    public IReadOnlyList<ShelfItem> Items { get; private set; } = [];

    /// <summary>How far across its icons are now.</summary>
    public int Icon { get; private set; } = IconSize;

    /// <summary>Whether it's a row of buttons, in the system's bar.</summary>
    public bool IsInBar => bar is not null;

    /// <summary>How many of its items there's room for.</summary>
    public int Shown { get; private set; }

    /// <summary>The first that shows. It's only ever another one in the system's bar.</summary>
    public int First { get; private set; }

    /// <summary>Whether there are more buttons than fit, so there's an arrow at each end.</summary>
    public bool Scrolls => IsInBar && Shown < Items.Count;

    /// <summary>The arrow that brings back earlier ones, or empty.</summary>
    public Rect EarlierArrow => Scrolls ? Area with { Width = ArrowWidth } : default;

    /// <summary>The arrow that brings later ones, or empty.</summary>
    public Rect LaterArrow => Scrolls ? Area with { X = Area.Right - ArrowWidth, Width = ArrowWidth } : default;

    /// <summary>Which one the keyboard is on.</summary>
    public int? Chosen { get; private set; }

    /// <summary>Which one the mouse is over.</summary>
    public int? Pointed { get; private set; }

    /// <summary>Which one is held down with the mouse still on it.</summary>
    public int? Down => isHeldOver ? held : null;

    private int Gap => GapFor(Icon);

    public override int HeightAt(int width) => bar?.Height ?? Icon + (Ends * 2);

    /// <summary>Whether there's room for one now.</summary>
    public bool IsShown(int index) => index >= First && index < Math.Min(First + Shown, Items.Count);

    /// <summary>Works out how big its icons can be, and how big that makes it.</summary>
    /// <param name="most">The widest it can be.</param>
    public (int Width, int Height) Fit(int most)
    {
        (bar, First) = (null, 0);
        Icon = IconSize;
        while (Icon > LeastIconSize && WidthOf(Items.Count) > most)
            Icon--;
        Shown = Items.Count;
        while (Shown > 0 && WidthOf(Shown) > most)
            Shown--;
        return Shown == 0 ? (0, 0) : (WidthOf(Shown), Icon + (Ends * 2));
    }

    /// <summary>Works out how wide its buttons are in a part of the system's bar, and which show. The window in front does, when it changes.</summary>
    public void FitInBar(int width, int height)
    {
        bar = (width, height);
        Shown = Items.Count;
        across = ButtonWidth;
        if (Items.Count > 0)
            across = Math.Min(ButtonWidth, ((width + ButtonGap) / Items.Count) - ButtonGap);
        if (across < LeastButtonWidth)
        {
            var room = Math.Max(0, width - ((ArrowWidth + ButtonGap) * 2)) + ButtonGap;
            Shown = Math.Clamp(room / (LeastButtonWidth + ButtonGap), 1, Items.Count);
            across = Math.Max(1, (room / Shown) - ButtonGap);

            // Everything might fit without the arrows, and not with them.
            if (Shown == Items.Count)
                (Shown, across) = (Items.Count, Math.Max(1, ((width + ButtonGap) / Items.Count) - ButtonGap));
        }

        First = Math.Clamp(First, 0, Items.Count - Shown);
        var front = Items.ToList().FindIndex(item => item.IsFront);
        var name = front < 0 ? null : Items[front].Name;
        if (name != frontBefore && front >= 0)
            Reveal(front);
        frontBefore = name;
    }

    /// <summary>Replaces what's on it. The keyboard stays on what it was on, if that's still there.</summary>
    public void SetItems(IReadOnlyList<ShelfItem> items)
    {
        var name = Chosen is { } index ? Items[index].Name : null;
        Items = items;

        // It can be drawn before the panel is next given its place. Icons that don't fit yet wait for that, and buttons don't have to.
        Shown = Math.Min(Shown, items.Count);
        if (bar is var (width, height))
            FitInBar(width, height);
        (held, isHeldOver, Pointed) = (null, false, null);
        if (Chosen is not { } was)
            return;
        var same = name is null ? -1 : items.ToList().FindIndex(item => item.Name == name);
        Chosen = same >= 0 ? same : items.Count == 0 ? null : Math.Min(was, items.Count - 1);
    }

    /// <summary>Where an icon is, in the view.</summary>
    public Rect PlaceOf(int index) => IsInBar
        ? new(Area.X + (Scrolls ? ArrowWidth + ButtonGap : 0) + ((index - First) * (across + ButtonGap)), Area.Y, across, Area.Height)
        : new(Area.X + Sides + (index * (Icon + Gap)) + (LinesBefore(index) * Gap), Area.Y + Ends, Icon, Icon);

    /// <summary>Whether a line comes before an item.</summary>
    public bool HasLineBefore(int index) => index > 0 && Items[index].Group != Items[index - 1].Group;

    /// <summary>What's at a point. The room around an icon counts as the icon, so there's nothing between them to miss on.</summary>
    public int? At(int x, int y)
    {
        if (!Area.Contains(x, y))
            return null;
        var around = (IsInBar ? ButtonGap : Gap) / 2;
        for (var index = First; IsShown(index); index++)
        {
            var place = PlaceOf(index);
            if (x >= place.X - around && x <= place.Right + around)
                return index;
        }

        return null;
    }

    public override void PointerDown(int x, int y, int clicks)
    {
        if (EarlierArrow.Contains(x, y) || LaterArrow.Contains(x, y))
        {
            // The one at the end stays in sight, so it's plain where this went.
            ScrollBy(Math.Max(1, Shown - 1) * (EarlierArrow.Contains(x, y) ? -1 : 1));
            return;
        }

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

    /// <summary>A notch of the wheel is one button.</summary>
    public override bool Scroll(int distance)
    {
        if (Scrolls)
            ScrollBy(Math.Sign(distance));
        return Scrolls;
    }

    public override void KeyboardCame(bool isFromKeyboard)
    {
        if (!isFromKeyboard || Shown == 0)
            return;

        // The one in front is where someone is now. Icons have none.
        var front = Items.ToList().FindIndex(item => item.IsFront);
        Choose(Math.Min(Chosen ?? Math.Max(0, front), Last));
    }

    public override void KeyboardLeft() => Chosen = null;

    public override bool Press(KeyPress key, TimeSpan now)
    {
        if (key.Control || Chosen is not { } from || Shown == 0)
            return false;

        switch (key.Key)
        {
            case DesktopKey.Left:
                Choose(from == 0 ? Last : from - 1);
                return true;
            case DesktopKey.Right:
                Choose(from == Last ? 0 : from + 1);
                return true;
            case DesktopKey.Home:
                Choose(0);
                return true;
            case DesktopKey.End:
                Choose(Last);
                return true;
            case DesktopKey.Enter:
            case DesktopKey.Character when key.Character == ' ':
                ReportOpened(from);
                return true;
            case DesktopKey.Character:
                for (var step = 1; step <= Last + 1; step++)
                {
                    var index = (from + step) % (Last + 1);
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

    // The last one the keyboard can get to. Icons that there's no room for are out of reach, and buttons aren't.
    private int Last => (IsInBar ? Items.Count : Shown) - 1;

    private void ScrollBy(int buttons)
    {
        var first = Math.Clamp(First + buttons, 0, Items.Count - Shown);
        if (first == First)
            return;
        First = first;
        Host.Redraw();
    }

    private void Reveal(int index) =>
        First = Math.Clamp(index < First ? index : index >= First + Shown ? index - Shown + 1 : First, 0, Items.Count - Shown);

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
        if (IsInBar)
            Reveal(index);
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
