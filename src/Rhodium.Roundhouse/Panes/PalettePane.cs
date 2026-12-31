using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Rhodium.Roundhouse.Designing;
using Rhodium.Roundhouse.Look;

namespace Rhodium.Roundhouse.Panes;

/// <summary>Every control and layout, each a button that adds one.</summary>
public sealed class PalettePane : StackPanel
{
    private readonly List<(PaletteItem Item, Button Key)> keys = [];

    public PalettePane()
    {
        Margin = new Thickness(14, 0, 14, 12);
        AddPart(Words.Of("controls"), PaletteItem.Controls);
        AddPart(Words.Of("layout"), PaletteItem.Layout);
    }

    /// <summary>Someone asked for one.</summary>
    public event Action<PaletteItem>? Added;

    /// <summary>Turns off what can't go where it would, and says why on it.</summary>
    /// <param name="whyNot">Why one can't be added, or <see langword="null"/> when it can.</param>
    public void Show(Func<PaletteItem, string?> whyNot)
    {
        ArgumentNullException.ThrowIfNull(whyNot);
        foreach (var (item, key) in keys)
        {
            var refusal = whyNot(item);
            key.IsEnabled = refusal is null;
            ToolTip.SetTip(key, refusal);
        }
    }

    internal Button KeyFor(string element) => keys.Single(one => one.Item.Element == element).Key;

    private void AddPart(string name, IReadOnlyList<PaletteItem> items)
    {
        TextBlock header = new() { Text = name, Margin = new Thickness(0, 7, 0, 3) };
        header.Classes.Add("header");
        Avalonia.Controls.Primitives.UniformGrid grid = new() { Columns = 2, ColumnSpacing = 4, RowSpacing = 3 };
        foreach (var item in items)
        {
            var key = Keys.Dress(new Button { Content = Words.ForElement(item.Element), Height = 23, FontSize = 12, Padding = new Thickness(4, 0), HorizontalAlignment = HorizontalAlignment.Stretch });
            ToolTip.SetShowOnDisabled(key, true);
            key.Click += (_, _) => Added?.Invoke(item);
            grid.Children.Add(key);
            keys.Add((item, key));
        }

        Children.AddRange([header, grid]);
    }
}
