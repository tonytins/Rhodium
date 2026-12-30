using Rhodium.Desktop.Drawing;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Views.Controls;

/// <summary>A row of colours to choose one of. What doesn't fit goes onto another row.</summary>
internal sealed class SwatchesControl(SwatchesElement element, IControlHost host) : ChoiceControl(element, host)
{
    /// <summary>How far across each is.</summary>
    public const int Size = 19;

    // From one to the next, both ways. Half of the room between them is around the outside, where the mark goes.
    private const int Pitch = 27;
    private const int Ends = (Pitch - Size) / 2;

    /// <summary>The one a ring goes around when the keyboard is here.</summary>
    public int Marked => Chosen ?? 0;

    public override Rect KeyboardPlace => Items.Count > 0 ? PlaceOf(Marked) : Area;

    public override Rect PlaceOf(int index)
    {
        var columns = Columns(Area.Width);
        return new Rect(Area.X + Ends + (index % columns * Pitch), Area.Y + Ends + (index / columns * Pitch), Size, Size);
    }

    public override int HeightAt(int width) => Math.Max(1, (Items.Count + Columns(width) - 1) / Columns(width)) * Pitch;

    public override void PointerDown(int x, int y, int clicks)
    {
        for (var index = 0; index < Items.Count; index++)
        {
            // Next to one is near enough.
            if (PlaceOf(index).Inset(-Ends).Contains(x, y))
                Choose(index);
        }
    }

    public override bool Press(KeyPress key, TimeSpan now)
    {
        if (key.Control || Items.Count == 0)
            return false;
        var last = Items.Count - 1;
        var columns = Columns(Area.Width);
        var isOneRow = Items.Count <= columns;
        var target = key.Key switch
        {
            DesktopKey.Left => Marked - 1,
            DesktopKey.Right => Marked + 1,
            DesktopKey.Up => Marked - (isOneRow ? 1 : columns),
            DesktopKey.Down => Marked + (isOneRow ? 1 : columns),
            DesktopKey.Home => 0,
            DesktopKey.End => last,
            DesktopKey.Character when key.Character == ' ' => Marked,
            DesktopKey.Character => StartingWith(key.Character, Chosen),
            _ => null,
        };
        if (target is not { } index)
            return false;

        // With none chosen, the first arrow chooses the one the ring is on. A step off the end stays put.
        if (Chosen is null && key.Key != DesktopKey.Character && key.Key != DesktopKey.End)
            index = 0;
        if (index >= 0 && index <= last)
            Choose(index);
        return true;
    }

    private static int Columns(int width) => Math.Max(1, width / Pitch);
}
