using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Views.Controls;

/// <summary>
/// A button that says what's chosen. The rest open over it as a menu, which can reach past the window, so whoever has the screen
/// opens it.
/// </summary>
internal sealed class PopupControl : ChoiceControl
{
    /// <summary>How far in from its left what it says starts.</summary>
    public const int TextLeft = 10;

    public PopupControl(PopupElement element, IControlHost host)
        : base(element, host) => StartOver();

    public override bool NeedsChoice => true;

    /// <summary>What the button says.</summary>
    public string Says => Chosen is { } index ? Items[index].Text : "";

    public override Rect PlaceOf(int index) => Area;

    public override int HeightAt(int width) => DesktopLook.ButtonHeight;

    public override void PointerDown(int x, int y, int clicks) => Open();

    public override bool Press(KeyPress key, TimeSpan now)
    {
        if (key.Control || key is not ({ Key: DesktopKey.Up or DesktopKey.Down } or { Key: DesktopKey.Character, Character: ' ' }))
            return false;
        Open();
        return true;
    }

    private void Open()
    {
        if (Items.Count > 0)
            Host.OpenChoices(this);
    }
}
