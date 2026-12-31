using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Rhodium.Roundhouse.Logging;
using Rhodium.Roundhouse.Panes;

namespace Rhodium.Roundhouse;

/// <summary>
/// Asks about something new, and makes it. One line says what it will make, or what's wrong. It gives the path of what it made, or
/// <see langword="null"/> when it was cancelled.
/// </summary>
internal abstract class NewWindow : SmallWindow
{
    private readonly TextBlock says = new() { TextWrapping = TextWrapping.Wrap, MinHeight = 15 };

    // Why it couldn't be made the last time, until something changes.
    private string? failure;

    protected NewWindow(string title, double width)
        : base(title, width)
    {
        says.Classes.Add("header");
        AutomationProperties.SetName(says, Words.Of("status"));
        AutomationProperties.SetLiveSetting(says, AutomationLiveSetting.Polite);
        Create = Keys.MakeDefault(Words.Of("create"), TryMake);
        Cancel = Keys.Make(Words.Of("cancel"), Close);
    }

    internal Button Create { get; }

    internal Button Cancel { get; }

    internal string Says => says.Text ?? "";

    /// <summary>The line about it, for the form to put where it belongs.</summary>
    protected Control Line => says;

    /// <summary>What the line says, whether it's something wrong, and whether it can be made.</summary>
    protected abstract (string Words, bool IsWrong, bool CanMake) Check();

    /// <summary>Someone pressed Enter, so nothing is unfinished any more.</summary>
    protected virtual void FinishAll()
    {
    }

    /// <summary>Makes it.</summary>
    /// <returns>Its path.</returns>
    protected abstract string Make();

    /// <summary>Something was typed or chosen.</summary>
    protected void Changed()
    {
        failure = null;
        Refresh();
    }

    protected void Refresh()
    {
        var (words, isWrong, canMake) = Check();
        says.Text = failure ?? words;
        says.Classes.Set("warning", isWrong || failure is not null);
        Create.IsEnabled = canMake;
    }

    /// <summary>A field to type in, which says when it changes.</summary>
    protected TextBox Field(string name)
    {
        TextBox box = new() { TextWrapping = TextWrapping.NoWrap };
        box.Classes.Add("field");
        AutomationProperties.SetName(box, name);
        box.TextChanged += (_, _) => Changed();
        return box;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || e.Key != Key.Enter)
            return;
        e.Handled = true;
        TryMake();
    }

    private void TryMake()
    {
        FinishAll();
        Refresh();
        if (!Create.IsEnabled)
            return;
        try
        {
            Close(Make());
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            // What was typed stays, to try again with.
            RoundhouseLog.For("Files").Warn(exception, "Something new couldn't be made.");
            failure = Words.With("notMade", exception.Message.TrimEnd('.'));
            Refresh();
        }
    }
}
