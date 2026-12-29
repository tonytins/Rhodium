using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Views.Controls;

/// <summary>A slider, or a progress bar, which is one that nobody can move.</summary>
internal sealed class RangeControl(RangeElement element, IControlHost host) : Control(element, host)
{
    public const int KnobSize = 15;
    private const int SliderHeight = 18;
    private const int ProgressHeight = 10;

    // Where the mouse took hold of the knob, from its middle.
    private int? held;
    private double valueBefore;

    public RangeElement Range => (RangeElement)Element;

    public double Value { get; private set; } = element.Value;

    /// <summary>How far along it is, from 0 to 1.</summary>
    public double Share => ShareOf(Value);

    public bool IsHeld => held is not null;

    /// <summary>The middle of a slider's knob, across the view.</summary>
    public int KnobX => KnobAt(Value);

    public override bool TakesKeyboard => Element is SliderElement;

    private int Travel => Math.Max(1, Area.Width - KnobSize);

    public override int HeightAt(int width) => Element is SliderElement ? SliderHeight : ProgressHeight;

    /// <summary>Where the middle of the knob is when it's at a value.</summary>
    public int KnobAt(double value) => Area.X + (KnobSize / 2) + (int)Math.Round(ShareOf(value) * Travel);

    /// <summary>Moves it from code, as near as it goes, which reports nothing.</summary>
    /// <returns>Whether that's different.</returns>
    public bool SetValue(double value)
    {
        value = Nearest(value);
        var isDifferent = value != Value;
        Value = value;
        return isDifferent;
    }

    public override void PointerDown(int x, int y, int clicks)
    {
        if (Element is not SliderElement)
            return;

        // Taking hold of the knob doesn't move it. Clicking anywhere else brings it there.
        valueBefore = Value;
        held = Math.Abs(x - KnobX) <= KnobSize / 2 ? x - KnobX : 0;
        Host.Redraw();
        PointerMoved(x, y);
    }

    public override void PointerMoved(int x, int y)
    {
        if (held is { } from && x - from != KnobX)
            Move(Range.Minimum + ((double)(x - from - Area.X - (KnobSize / 2)) / Travel * (Range.Maximum - Range.Minimum)));
    }

    public override void PointerLost()
    {
        if (held is null)
            return;
        held = null;
        Host.Redraw();
        if (Value != valueBefore)
            ReportValue(ViewEventKind.Settled);
    }

    public override bool Press(KeyPress key, TimeSpan now)
    {
        if (Element is not SliderElement slider || key.Control)
            return false;

        var step = slider.Step ?? (Range.Maximum - Range.Minimum) / 10;
        double? target = key.Key switch
        {
            DesktopKey.Left or DesktopKey.Down => Value - step,
            DesktopKey.Right or DesktopKey.Up => Value + step,
            DesktopKey.Home => Range.Minimum,
            DesktopKey.End => Range.Maximum,
            _ => null,
        };
        if (target is null)
            return false;
        if (Move(target.Value))
            ReportValue(ViewEventKind.Settled);
        return true;
    }

    private double ShareOf(double value) => (value - Range.Minimum) / (Range.Maximum - Range.Minimum);

    private bool Move(double value)
    {
        if (!SetValue(value))
            return false;
        Host.Redraw();
        ReportValue(ViewEventKind.Changed);
        return true;
    }

    private double Nearest(double value)
    {
        value = Math.Clamp(value, Range.Minimum, Range.Maximum);
        if (Element is not SliderElement { Step: { } step })
            return value;

        // The last step may stop short of the most.
        var steps = Math.Min(Math.Round((value - Range.Minimum) / step), Math.Floor(((Range.Maximum - Range.Minimum) / step) + 1e-9));
        return Math.Min(Range.Maximum, Range.Minimum + (steps * step));
    }

    private void ReportValue(ViewEventKind kind) => Host.Report(new ViewEvent(Element.Name!, kind) { Value = Value });
}
