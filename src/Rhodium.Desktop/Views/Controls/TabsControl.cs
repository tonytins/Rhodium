using Rhodium.Desktop.Drawing;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Views.Controls;

/// <summary>The joined buttons on the edge of a box, which choose what's in it.</summary>
internal sealed class TabsControl : ChoiceControl
{
    private const int LabelSize = 13;
    private int? held;
    private bool isPointerOn;

    public TabsControl(TabsElement element, IControlHost host)
        : base(element, host) => StartOver();

    public override bool NeedsChoice => true;

    public override bool ChangesWhatShows => true;

    public override Rect KeyboardPlace => PlaceOf(Chosen ?? 0);

    public TabElement Shown => ((TabsElement)Element).Tabs[Chosen ?? 0];

    /// <summary>The box, whose top edge runs behind the middle of the buttons.</summary>
    public Rect Box => InterfaceLayout.BoxOf(Area);

    // The reader has made sure it has a height of its own.
    public override int HeightAt(int width) => 0;

    /// <summary>Only its buttons are its own. The rest is for what's in the tab.</summary>
    public override bool Covers(int x, int y) => At(x, y) is not null;

    /// <summary>Whether a button looks pushed in.</summary>
    public bool IsDown(int index) => held == index && isPointerOn;

    // They're as wide as what they say, and shrink together when that's too much. Neighbours share the edge between them.
    public override Rect PlaceOf(int index)
    {
        var all = 1;
        for (var other = 0; other < Items.Count; other++)
            all += WidthOf(other) - 1;
        var room = Math.Min(all, Area.Width);
        var left = Area.X + ((Area.Width - room) / 2);
        var before = 0;
        for (var other = 0; other < index; other++)
            before += WidthOf(other) - 1;
        var (from, to) = (Scaled(before), Scaled(before + WidthOf(index) - 1));
        return new Rect(left + from, Area.Y, to - from + 1, Math.Min(InterfaceLayout.TabHeight, Area.Height));

        int Scaled(int x) => (int)((long)x * (room - 1) / Math.Max(1, all - 1));
    }

    public override void PointerDown(int x, int y, int clicks)
    {
        held = At(x, y);
        isPointerOn = held is not null;
        Host.Redraw();
    }

    public override void PointerMoved(int x, int y)
    {
        var isOn = held is not null && At(x, y) == held;
        if (isOn != isPointerOn)
            Host.Redraw();
        isPointerOn = isOn;
    }

    // As with any button, it's letting go that counts.
    public override void PointerUp(int x, int y)
    {
        var pressed = isPointerOn ? held : null;
        PointerLost();
        if (pressed is not null)
            Choose(pressed);
    }

    public override void PointerLost()
    {
        if (held is not null)
            Host.Redraw();
        held = null;
        isPointerOn = false;
    }

    public override bool Press(KeyPress key, TimeSpan now)
    {
        if (key.Control)
            return false;
        var from = Chosen ?? 0;
        var last = Items.Count - 1;
        var target = key.Key switch
        {
            DesktopKey.Left => Math.Max(0, from - 1),
            DesktopKey.Right => Math.Min(last, from + 1),
            DesktopKey.Home => 0,
            DesktopKey.End => last,
            DesktopKey.Character => StartingWith(key.Character, Chosen),
            _ => null,
        };
        if (target is null)
            return false;
        Choose(target);
        return true;
    }

    protected override void ChoiceMade() => Host.Rearrange();

    private int WidthOf(int index) => Host.Typeface.Measure(Items[index].Text, LabelSize) + 1 + (InterfaceLayout.TabSides * 2);

    private int? At(int x, int y)
    {
        for (var index = 0; index < Items.Count; index++)
        {
            if (PlaceOf(index).Contains(x, y))
                return index;
        }

        return null;
    }
}
