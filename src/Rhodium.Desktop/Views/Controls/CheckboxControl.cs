using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Views.Controls;

/// <summary>Something that's on or off. Letting go of the mouse on it, or on its label, changes it.</summary>
internal sealed class CheckboxControl(CheckboxElement element, IControlHost host) : Control(element, host)
{
    /// <summary>How far across the box is.</summary>
    public const int BoxSize = 15;

    /// <summary>The room between the box and its label.</summary>
    public const int Gap = 8;

    private const int Height = 18;

    private bool isHeld;
    private bool isPointerOn;

    public bool IsChecked { get; private set; } = element.IsChecked;

    /// <summary>Whether it looks pushed in.</summary>
    public bool IsDown => isHeld && isPointerOn;

    /// <returns>Whether that's different.</returns>
    public bool SetChecked(bool value)
    {
        var isDifferent = IsChecked != value;
        IsChecked = value;
        return isDifferent;
    }

    public override int HeightAt(int width) => Height;

    public override void PointerDown(int x, int y, int clicks)
    {
        isHeld = isPointerOn = true;
        Host.Redraw();
    }

    public override void PointerMoved(int x, int y)
    {
        var isOn = Area.Contains(x, y);
        if (isOn != isPointerOn)
            Host.Redraw();
        isPointerOn = isOn;
    }

    public override void PointerUp(int x, int y)
    {
        var isPressed = IsDown;
        PointerLost();
        if (isPressed)
            Change();
    }

    public override void PointerLost()
    {
        if (isHeld)
            Host.Redraw();
        isHeld = isPointerOn = false;
    }

    // Enter is left for the button that answers.
    public override bool Press(KeyPress key, TimeSpan now)
    {
        if (key is not { Key: DesktopKey.Character, Character: ' ', Control: false })
            return false;
        Change();
        return true;
    }

    private void Change()
    {
        IsChecked = !IsChecked;
        Host.Redraw();
        Host.Report(new ViewEvent(Element.Name!, ViewEventKind.Changed) { IsChecked = IsChecked });
    }
}
