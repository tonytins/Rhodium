using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Rhodium.Roundhouse.Look;
using Rhodium.Roundhouse.Panes;
using Rhodium.Roundhouse.TitleBars;

namespace Rhodium.Roundhouse;

/// <summary>A small window that says one thing, and may ask about it. Escape always leaves things as they are.</summary>
internal sealed class MessageWindow : Window
{
    /// <param name="action">What the button that goes ahead says, or <see langword="null"/> when there's nothing to ask.</param>
    public MessageWindow(string title, string heading, string details, string? action, WindowParts parts)
    {
        Title = title;
        Width = 340;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        LiveryBar bar = new() { Title = TitleOf(title) };
        DockPanel.SetDock(bar, Dock.Top);
        Keep = Keys.Make(action is null ? Words.Of("close") : Words.Of("cancel"), () => Close(false));
        StackPanel keys = new() { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right, Margin = new(0, 16, 0, 0) };
        keys.Children.Add(Keep);
        if (action is not null)
            keys.Children.Add(GoAhead = Keys.Make(action, () => Close(true)));

        Border body = new()
        {
            Padding = new Thickness(16),
            Child = new StackPanel
            {
                Children =
                {
                    new StrongText { Text = heading, FontSize = 17, TextWrapping = TextWrapping.Wrap },
                    new TextBlock { Text = details, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 5, 0, 0) },
                    keys,
                },
            },
        };
        body.Classes.Add("inside");
        body[!Border.BackgroundProperty] = new Avalonia.Markup.Xaml.MarkupExtensions.DynamicResourceExtension("Chrome");
        Content = new DockPanel { Children = { bar, body } };
        bar.Attach(this, parts.IsBarMerged);
        Opened += (_, _) => Keep.Focus();
    }

    /// <summary>The button that leaves things as they are.</summary>
    public Button Keep { get; }

    public Button? GoAhead { get; }

    internal static StrongText TitleOf(string words)
    {
        StrongText title = new() { Text = words };
        title.Classes.Add("title");
        return title;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled && e.Key == Key.Escape)
        {
            e.Handled = true;
            Close(false);
        }
    }
}
