using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Primitives.PopupPositioning;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Rhodium.Roundhouse.Menus;

namespace Rhodium.Roundhouse.Panes;

/// <summary>A button that says what's chosen, and opens the rest as a menu.</summary>
internal sealed class PopupKey
{
    private const double RowHeight = 22;

    // As many as show at once. The menu's own height is in Parts.axaml.
    private const int MostRows = 16;

    // Between a menu's top and its first row.
    private const double EdgeAndRoom = 5;

    private readonly string name;
    private readonly Action<int> choose;
    private readonly TextBlock says = new() { TextTrimming = TextTrimming.CharacterEllipsis };
    private IReadOnlyList<string> words = [];
    private int chosen = -1;

    /// <param name="name">What it's for, for a screen reader.</param>
    /// <param name="choose">Hears which was chosen, counting from 0, when it's someone who chose it.</param>
    public PopupKey(string name, Action<int> choose)
    {
        (this.name, this.choose) = (name, choose);
        Avalonia.Controls.Shapes.Path arrows = new()
        {
            Data = StreamGeometry.Parse("M0,4 L3.5,0 L7,4 Z M0,7 L3.5,11 L7,7 Z"),
            Width = 7,
            Height = 11,
            Margin = new(6, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        DockPanel.SetDock(arrows, Dock.Right);
        Button = Keys.Dress(new Button { Content = new DockPanel { Children = { arrows, says } }, Padding = new(8, 0) });
        arrows[!Avalonia.Controls.Shapes.Shape.FillProperty] = Button[!TemplatedControl.ForegroundProperty];
        Button.Click += (_, _) => Open();
        Button.KeyDown += (_, e) =>
        {
            if (e.Key is not (Key.Up or Key.Down) || e.KeyModifiers != KeyModifiers.None)
                return;
            Open();
            e.Handled = true;
        };
    }

    public Button Button { get; }

    /// <summary>What it says now.</summary>
    public string Says => says.Text ?? "";

    public void Show(IReadOnlyList<string> words, int chosen, string? otherwise = null)
    {
        (this.words, this.chosen) = (words, chosen);
        says.Text = chosen >= 0 && chosen < words.Count ? words[chosen] : otherwise ?? "";
        AutomationProperties.SetName(Button, $"{name}, {Says}");
    }

    private void Open()
    {
        if (words.Count == 0)
            return;

        // The chosen one is over the button, so what's near it is a short way off.
        MenuFlyout menu = new()
        {
            Placement = PlacementMode.AnchorAndGravity,
            PlacementAnchor = PopupAnchor.TopLeft,
            PlacementGravity = PopupGravity.BottomRight,
            VerticalOffset = ((Button.Bounds.Height - RowHeight) / 2) - EdgeAndRoom - (Math.Clamp(chosen, 0, MostRows - 1) * RowHeight),
        };
        for (var index = 0; index < words.Count; index++)
        {
            var one = index;
            MenuItem item = new()
            {
                Header = new TextBlock { Text = words[index], VerticalAlignment = VerticalAlignment.Center },
                ToggleType = MenuItemToggleType.Radio,
                IsChecked = index == chosen,
                Command = new Runner(() => choose(one)),
                MinWidth = Button.Bounds.Width - 2,
            };
            AutomationProperties.SetName(item, words[index]);
            menu.Items.Add(item);
        }

        // The keys start from what's chosen.
        menu.Opened += (_, _) => Dispatcher.UIThread.Post(() => ((MenuItem)menu.Items[Math.Max(0, chosen)]!).Focus());

        menu.ShowAt(Button);
    }
}
