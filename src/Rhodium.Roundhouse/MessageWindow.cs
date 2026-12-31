using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Rhodium.Roundhouse.Look;
using Rhodium.Roundhouse.Panes;

namespace Rhodium.Roundhouse;

/// <summary>A small window that says one thing, and may ask about it. Escape always leaves things as they are.</summary>
internal sealed class MessageWindow : SmallWindow
{
    /// <param name="details">The rest of it, or <see langword="null"/> when the heading says it all.</param>
    /// <param name="action">What the button that goes ahead says, or <see langword="null"/> when there's nothing to ask.</param>
    public MessageWindow(string title, string heading, string? details, string? action, WindowParts parts)
        : base(title, 340)
    {
        Keep = Keys.Make(action is null ? Words.Of("close") : Words.Of("cancel"), () => Close(false));
        StackPanel says = new() { Children = { new StrongText { Text = heading, FontSize = details is null ? 13 : 17, TextWrapping = TextWrapping.Wrap } } };
        if (details is not null)
            says.Children.Add(new TextBlock { Text = details, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 5, 0, 0) });
        if (action is not null)
            GoAhead = Keys.Make(action, () => Close(true));
        Assemble(says, parts, GoAhead is null ? [Keep] : [Keep, GoAhead]);
        Opened += (_, _) => Keep.Focus();
    }

    /// <summary>The button that leaves things as they are.</summary>
    public Button Keep { get; }

    public Button? GoAhead { get; }
}
