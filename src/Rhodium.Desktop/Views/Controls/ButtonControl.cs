using Rhodium.Desktop.Look;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Views.Controls;

/// <summary>A button. Letting go of the mouse on it presses it, and letting go anywhere else doesn't.</summary>
internal sealed class ButtonControl(ButtonElement element, IControlHost host) : Control(element, host)
{
    private bool isHeld;
    private bool isPointerOn;
    private TimeSpan? flashEnds;

    public ButtonElement Button => (ButtonElement)Element;

    public bool IsChecked { get; private set; }

    /// <summary>Whether it looks pushed in.</summary>
    public bool IsDown => (isHeld && isPointerOn) || flashEnds is not null;

    /// <returns>Whether that's different.</returns>
    public bool SetChecked(bool value)
    {
        var isDifferent = IsChecked != value;
        IsChecked = value;
        return isDifferent;
    }

    public override int HeightAt(int width) => DesktopLook.ButtonHeight;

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
        var isPressed = isHeld && isPointerOn;
        PointerLost();
        if (isPressed)
            Press();
    }

    public override void PointerLost()
    {
        if (isHeld)
            Host.Redraw();
        isHeld = isPointerOn = false;
    }

    public override bool Press(KeyPress key, TimeSpan now)
    {
        if (key is not ({ Key: DesktopKey.Enter } or { Key: DesktopKey.Character, Character: ' ' }))
            return false;
        PressFromKey(now);
        return true;
    }

    /// <summary>Presses it, and shows it pushed in for a moment.</summary>
    public void PressFromKey(TimeSpan now)
    {
        flashEnds = now + InterfaceView.KeyFlash;
        Host.Redraw();
        Press();
    }

    public override void Tick(TimeSpan now)
    {
        if (flashEnds is not { } ends || now < ends)
            return;
        flashEnds = null;
        Host.Redraw();
    }

    private void Press()
    {
        if (Button.Pane is not null)
            Host.ShowPane(this);
        Report(ViewEventKind.Pressed);
    }
}
