using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Rhodium.Roundhouse.Menus;

namespace Rhodium.Roundhouse.Panes;

/// <summary>A button that says what's chosen, and opens the rest as a menu.</summary>
internal sealed class PopupKey
{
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
        TextBlock arrow = new() { Text = "▾", Margin = new(6, 0, 0, 0) };
        DockPanel.SetDock(arrow, Dock.Right);
        Button = Keys.Dress(new Button { Content = new DockPanel { Children = { arrow, says } }, Padding = new(8, 0) });
        Button.Click += (_, _) => Open();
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
        MenuFlyout menu = new() { Placement = PlacementMode.BottomEdgeAlignedLeft };
        for (var index = 0; index < words.Count; index++)
        {
            var one = index;
            menu.Items.Add(new MenuItem
            {
                Header = new TextBlock { Text = words[index], VerticalAlignment = VerticalAlignment.Center },
                ToggleType = MenuItemToggleType.Radio,
                IsChecked = index == chosen,
                Command = new Runner(() => choose(one)),
            });
        }

        menu.ShowAt(Button);
    }
}
