using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Rhodium.Roundhouse.Look;
using Rhodium.Roundhouse.Panes;
using Rhodium.Roundhouse.TitleBars;

namespace Rhodium.Roundhouse;

/// <summary>A window over another, with buttons along its bottom. It's as tall as what's in it, and Escape closes it.</summary>
internal abstract class SmallWindow : Window
{
    protected SmallWindow(string title, double width)
    {
        (Title, Width) = (title, width);
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
    }

    /// <summary>A window's title, for its bar.</summary>
    internal static StrongText TitleOf(string words)
    {
        StrongText title = new() { Text = words };
        title.Classes.Add("title");
        return title;
    }

    /// <summary>Puts the window together.</summary>
    /// <param name="keys">Its buttons, from left to right.</param>
    protected void Assemble(Control content, WindowParts parts, params Button[] keys)
    {
        LiveryBar bar = new() { Title = TitleOf(Title!) };
        DockPanel.SetDock(bar, Dock.Top);
        StackPanel row = new() { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
        row.Children.AddRange(keys);
        var body = Fill.With("Chrome", new Border { Padding = new Thickness(16), Child = new StackPanel { Children = { content, row } } });
        body.Classes.Add("inside");
        Content = new DockPanel { Children = { bar, body } };
        bar.Attach(this, parts.IsBarMerged);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || e.Key != Key.Escape)
            return;
        e.Handled = true;
        Close();
    }
}
