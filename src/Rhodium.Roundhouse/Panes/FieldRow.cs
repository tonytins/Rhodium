using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using Avalonia.Media;
using Rhodium.Roundhouse.Designing;

namespace Rhodium.Roundhouse.Panes;

/// <summary>One attribute in the form, and the control that changes it. It only asks: what the text says afterwards is what it shows.</summary>
internal abstract class FieldRow(string attribute)
{
    public string Attribute { get; } = attribute;

    public abstract Control Control { get; }

    /// <summary>Someone wants it to be this, or left out.</summary>
    public event Func<string, string?, bool>? Asked;

    /// <summary>Shows what the text says.</summary>
    public abstract void Show(ElementField field);

    /// <summary>Asks for what's been typed and not taken yet, if anything.</summary>
    public virtual void Finish()
    {
    }

    /// <summary>Puts back what the text says.</summary>
    /// <returns>Whether anything had been typed.</returns>
    public virtual bool PutBack() => false;

    /// <returns>Whether it was made.</returns>
    protected bool Ask(string? value) => Asked?.Invoke(Attribute, value) ?? false;

    public static FieldRow For(ElementField field) => field.Kind switch
    {
        FieldKind.Flag => new FlagRow(field.Attribute, Words.ForField(field.Attribute)),
        FieldKind.Choice => new ChoiceRow(field.Attribute, Words.ForField(field.Attribute)),
        _ => new TypedRow(field.Attribute, Words.ForField(field.Attribute), field.Kind == FieldKind.Lines),
    };
}

/// <summary>
/// A field to type in. It counts once Enter is pressed or something else is chosen. Escape puts back what it said.
/// </summary>
internal sealed class TypedRow : FieldRow
{
    private readonly TextBox box = new();
    private string shown = "";

    public TypedRow(string attribute, string name, bool hasLines = false)
        : base(attribute)
    {
        box.Classes.Add("field");
        box.AcceptsReturn = hasLines;
        box.TextWrapping = hasLines ? TextWrapping.Wrap : TextWrapping.NoWrap;
        if (hasLines)
            ToolTip.SetTip(box, Words.Of("newLineHint"));
        AutomationProperties.SetName(box, name);
        box.AddHandler(InputElement.KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
        box.LostFocus += (_, _) =>
        {
            // A menu that opens over it, such as the one to paste with, isn't leaving it.
            if (box.ContextFlyout is not { IsOpen: true })
                Finish();
        };
    }

    public override Control Control => box;

    public TextBox Box => box;

    private bool IsTyped => (box.Text ?? "") != shown;

    public override void Show(ElementField field) => Show(field.Value ?? "", field.Otherwise, isDecided: false);

    /// <param name="isDecided">Whether something else decides it, so it's only shown.</param>
    public void Show(string value, string? otherwise, bool isDecided)
    {
        // What someone is in the middle of typing is theirs, whatever changes around it.
        if (!(IsTyped && box.IsKeyboardFocusWithin && value == shown))
        {
            shown = value;
            box.Text = value;
        }

        box.PlaceholderText = otherwise;
        box.IsEnabled = !isDecided;
    }

    public override void Finish()
    {
        if (!IsTyped || Take())
            return;

        // Nobody is in it any more to put it right, so it goes back to what's so. The status line says why.
        PutBack();
    }

    public override bool PutBack()
    {
        var wasTyped = IsTyped;
        box.Text = shown;
        return wasTyped;
    }

    private bool Take()
    {
        var typed = (box.Text ?? "").ReplaceLineEndings("\n");
        var before = shown;

        // It has been asked for, whatever comes of it, so nothing asks again on the way.
        shown = box.Text ?? "";
        if (Ask(typed.Length == 0 ? null : typed))
            return true;
        shown = before;
        return false;
    }

    private void OnKey(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && e.KeyModifiers == KeyModifiers.None)
        {
            if (IsTyped && Take())
                box.SelectAll();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && PutBack())
        {
            box.SelectAll();
            e.Handled = true;
        }
    }
}

/// <summary>A box to check.</summary>
internal sealed class FlagRow : FieldRow
{
    private readonly CheckBox box;
    private string? otherwise;

    public FlagRow(string attribute, string name)
        : base(attribute)
    {
        box = new CheckBox { Content = name };
        box.Classes.Add("field");
        box.Click += (_, _) =>
        {
            // The usual isn't written.
            var value = box.IsChecked == true ? "true" : "false";
            var isMade = Ask(value == otherwise ? null : value);
            if (!isMade)
                box.IsChecked = box.IsChecked != true;
        };
    }

    public override Control Control => box;

    public override void Show(ElementField field) => Show(field.IsOn, field.Otherwise);

    /// <param name="otherwise">What it is when it's left out: <c>true</c> or <c>false</c>.</param>
    public void Show(bool isOn, string? otherwise) => (this.otherwise, box.IsChecked) = (otherwise, isOn);
}

/// <summary>A few values to choose from.</summary>
internal sealed class ChoiceRow : FieldRow
{
    private readonly PopupKey popup;
    private IReadOnlyList<FieldChoice> choices = [];

    public ChoiceRow(string attribute, string name)
        : base(attribute)
    {
        popup = new PopupKey(name, index => Ask(choices[index].Value));
        popup.Button.HorizontalAlignment = HorizontalAlignment.Stretch;
        popup.Button.HorizontalContentAlignment = HorizontalAlignment.Stretch;
    }

    public override Control Control => popup.Button;

    public PopupKey Popup => popup;

    // The usual can be written out too, such as align="top".
    public override void Show(ElementField field) => Show(field.Choices, field.Choices.Any(choice => choice.Value == field.Value) ? field.Value : null);

    /// <param name="value">What's written, or <see langword="null"/> when it's left out.</param>
    public void Show(IReadOnlyList<FieldChoice> choices, string? value)
    {
        this.choices = choices;

        // Something that isn't one of them is shown as it's written.
        var chosen = choices.ToList().FindIndex(choice => choice.Value == value);
        popup.Show([.. choices.Select(choice => choice.Words)], chosen, value);
    }
}
