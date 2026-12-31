using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;

namespace Rhodium.Roundhouse.Panes;

/// <summary>Names down one side and what they're for down the other, as every form in Roundhouse is laid out.</summary>
internal sealed class FormGrid : Grid
{
    /// <param name="names">How wide the names' side is.</param>
    public FormGrid(double names)
    {
        ColumnDefinitions = [new ColumnDefinition(new GridLength(names)), new ColumnDefinition(new GridLength(10)), new ColumnDefinition(GridLength.Star)];
        RowSpacing = 6;
    }

    /// <summary>Adds a row, with no name for something that says its own.</summary>
    public void AddRow(string? name, Control control)
    {
        RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        var row = RowDefinitions.Count - 1;
        if (name is not null)
        {
            var label = Label(name);
            SetRow(label, row);
            Children.Add(label);
        }

        SetRow(control, row);
        SetColumn(control, 2);
        Children.Add(control);
    }

    public void AddLine()
    {
        RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        Border line = new() { Height = 1, Margin = new Thickness(0, 3), [!Border.BackgroundProperty] = new DynamicResourceExtension("Line") };
        SetRow(line, RowDefinitions.Count - 1);
        SetColumnSpan(line, 3);
        Children.Add(line);
    }

    public void Clear()
    {
        Children.Clear();
        RowDefinitions.Clear();
    }

    /// <summary>A name, level with a field of one line, however many this one has.</summary>
    public static TextBlock Label(string words)
    {
        TextBlock label = new() { Text = words, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 5, 0, 0) };
        label.Classes.Add("name");
        return label;
    }
}
