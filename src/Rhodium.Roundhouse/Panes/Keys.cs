using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Styling;
using Rhodium.Roundhouse.Look;

namespace Rhodium.Roundhouse.Panes;

/// <summary>Makes Roundhouse's raised buttons, alone or joined in a row.</summary>
internal static class Keys
{
    public static Button Make(string words, Action press)
    {
        Button key = Dress(new Button { Content = new StrongText { Text = words } });
        key.Click += (_, _) => press();
        return key;
    }

    /// <summary>Changes what one says, for one that does something else for a while.</summary>
    public static void Say(Button key, string words) => ((StrongText)key.Content!).Text = words;

    /// <summary>Makes the one that Enter presses, which is blue.</summary>
    public static Button MakeDefault(string words, Action press)
    {
        var key = Make(words, press);
        key.Classes.Add("answer");
        return key;
    }

    /// <summary>Joins buttons into one, for what goes together.</summary>
    public static StackPanel Join(params Button[] keys)
    {
        StackPanel row = new() { Orientation = Orientation.Horizontal, Spacing = -1, VerticalAlignment = VerticalAlignment.Center };
        for (var index = 0; index < keys.Length; index++)
        {
            var (first, last) = (index == 0 ? 4 : 0, index == keys.Length - 1 ? 4 : 0);
            keys[index].CornerRadius = new CornerRadius(first, last, last, first);
            row.Children.Add(keys[index]);
        }

        return row;
    }

    public static T Dress<T>(T key)
        where T : Button
    {
        key.Classes.Add("key");
        key.Theme = Application.Current!.TryFindResource("Key", out var theme) ? (ControlTheme)theme! : null;
        return key;
    }
}

/// <summary>A choice of a few things, each a button, joined in a row. The chosen one is dark.</summary>
internal sealed class ChoiceKeys
{
    private readonly RadioButton[] keys;

    /// <param name="choose">Hears which was chosen, counting from 0, when it's someone who chose it.</param>
    public ChoiceKeys(Action<int> choose, params string[] words)
    {
        var group = Guid.NewGuid().ToString();
        keys = [.. words.Select(word => Keys.Dress(new RadioButton { Content = new StrongText { Text = word }, GroupName = group, Height = 23, FontSize = 12, Padding = new(10, 0) }))];
        for (var index = 0; index < keys.Length; index++)
        {
            var chosen = index;
            keys[index].Click += (_, _) => choose(chosen);
        }

        Row = Keys.Join([.. keys]);
    }

    public StackPanel Row { get; }

    public int Chosen
    {
        get => Array.FindIndex(keys, key => key.IsChecked == true);
        set
        {
            for (var index = 0; index < keys.Length; index++)
                keys[index].IsChecked = index == value;
        }
    }

    internal IReadOnlyList<ToggleButton> Buttons => keys;
}
