using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Rhodium.Roundhouse.Designing;
using Rhodium.Roundhouse.Interfaces;

namespace Rhodium.Roundhouse.Panes;

/// <summary>The inspector, over the palette. The palette is always all there when there's room, and the inspector scrolls over it.</summary>
internal sealed class DesignerPane : Border
{
    private OpenInterface? open;

    // What the palette was last worked out for.
    private (InterfaceReading? Reading, int? Chosen) offered;

    public DesignerPane()
    {
        var below = Fill.With("Chrome", new Border { BorderThickness = new Thickness(0, 1, 0, 0), Child = new ScrollViewer { Content = Palette, Focusable = false } });
        Grid all = new() { RowDefinitions = new RowDefinitions("*,Auto"), Children = { Inspector, below } };
        Grid.SetRow(below, 1);
        all.SizeChanged += (_, size) => below.MaxHeight = Math.Max(80, size.NewSize.Height - 170);
        BorderThickness = new Thickness(1, 0, 0, 0);
        Child = all;
        Fill.With("Chrome", this);
    }

    public InspectorPane Inspector { get; } = new();

    public PalettePane Palette { get; } = new();

    /// <param name="opened">What's being designed, or <see langword="null"/>.</param>
    /// <param name="canvas">Where it came out, or <see langword="null"/> when nothing can be drawn.</param>
    public void Show(OpenInterface? opened, InterfaceCanvas? canvas)
    {
        open = opened;
        Inspector.IsEnabled = Palette.IsEnabled = open is { Mistake: null, Reading: not null };
        Inspector.Show(open?.Reading, open?.Chosen, canvas);

        // It tries everything in the palette on Rhodium's reader, so it waits until there's time, and is only done again when it has to be.
        Dispatcher.UIThread.Post(Offer, DispatcherPriority.Background);
    }

    private void Offer()
    {
        if (open is not { Mistake: null, Reading: { } reading, Chosen: { } chosen } || offered == (reading, chosen))
            return;
        offered = (reading, chosen);
        Palette.Show(item => InterfaceEdit.Add(reading, chosen, item).Refusal);
        var stays = InterfaceEdit.Remove(reading, chosen).Refusal;
        Inspector.Delete.IsEnabled = stays is null;
        ToolTip.SetTip(Inspector.Delete, stays);
    }
}
