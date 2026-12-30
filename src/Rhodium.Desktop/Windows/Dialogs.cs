using System.Globalization;
using System.Text;
using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Views;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Windows;

/// <summary>Opens the small windows the system makes itself: alerts, and what's shown about an app or the system.</summary>
public sealed class Dialogs(WindowManager windows, ITypeface typeface, DesktopText text, string version)
{
    /// <summary>The most buttons an alert can have.</summary>
    public const int MostButtons = 3;

    /// <summary>What an alert's field is called.</summary>
    public const string FieldName = "field";

    private const int Width = 340;
    private const int Margin = 16;
    private const int TextWidth = Width - (Margin * 2);
    private const int ButtonGap = 8;
    private const int LeastButtonWidth = 76;

    // Enough to explain something, and little enough that the buttons stay on the screen.
    private const int MostHeadingLines = 3;
    private const int MostTextLines = 12;
    private const int MostCharacters = 2000;

    private readonly Dictionary<DesktopApp, DesktopWindow> abouts = [];
    private DesktopWindow? aboutSystem;

    /// <summary>The desktop's words, which everything it draws for itself uses.</summary>
    public DesktopText Text { get; } = text ?? throw new ArgumentNullException(nameof(text));

    internal ITypeface Typeface { get; } = typeface ?? throw new ArgumentNullException(nameof(typeface));

    /// <summary>Shows what this system is, or brings that forward.</summary>
    public void ShowAboutSystem()
    {
        if (aboutSystem is not null)
        {
            windows.Raise(aboutSystem);
            return;
        }

        aboutSystem = Open(
            Text["aboutSystem"], null, SystemVersion.Name, Text["systemDescription"], Text.With("version", version),
            [Text["ok"]], cancel: 0, isAlert: false, (_, _) => aboutSystem = null);
    }

    /// <summary>Shows what an app says about itself, or brings that forward.</summary>
    public void ShowAbout(DesktopApp app)
    {
        ArgumentNullException.ThrowIfNull(app);
        if (abouts.TryGetValue(app, out var about))
        {
            windows.Raise(about);
            return;
        }

        abouts[app] = Open(
            Text.With("aboutApp", app.Name), app, app.Name, app.Description ?? "",
            string.IsNullOrWhiteSpace(app.Version) ? "" : Text.With("version", app.Version),
            [Text["ok"]], cancel: 0, isAlert: false, (_, _) => abouts.Remove(app));
    }

    /// <summary>Closes what's shown about an app, such as when it has ended.</summary>
    public void CloseAbout(DesktopApp app)
    {
        ArgumentNullException.ThrowIfNull(app);
        if (abouts.TryGetValue(app, out var about))
            windows.Close(about);
    }

    /// <summary>Asks or tells something. Enter presses the last button.</summary>
    /// <param name="app">Whose windows wait for the answer, or <see langword="null"/> when the system is asking.</param>
    /// <param name="cancel">The button that Escape, and closing it, press.</param>
    /// <param name="answered">
    /// Told which button was pressed, counting from 0, and what the field says, once it has closed.
    /// </param>
    /// <param name="field">What a field under the words says at first, or <see langword="null"/> for no field.</param>
    /// <param name="isAboveAll">Whether it comes before everything until it's answered, which only the system can ask for.</param>
    public DesktopWindow ShowAlert(
        DesktopApp? app, string heading, string message, IReadOnlyList<string> buttons, int cancel,
        Action<int, string?>? answered = null, string? field = null, bool isAboveAll = false)
    {
        ArgumentNullException.ThrowIfNull(heading);
        ArgumentNullException.ThrowIfNull(message);
        ArgumentNullException.ThrowIfNull(buttons);
        ArgumentOutOfRangeException.ThrowIfZero(buttons.Count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(buttons.Count, MostButtons);
        ArgumentOutOfRangeException.ThrowIfNegative(cancel);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(cancel, buttons.Count);
        return Open(app?.Name ?? SystemVersion.Name, app, heading, message, "", buttons, cancel, isAlert: true, answered, field, isAboveAll);
    }

    /// <summary>Changes what an alert says under its heading. The alert stays the size it is, so the words should take as many lines.</summary>
    internal void ChangeMessage(DesktopWindow alert, string message)
    {
        ArgumentNullException.ThrowIfNull(alert);
        alert.View.SetText((LabelledElement)alert.View.Document.Find("message")!, Fit(message, MostTextLines, 13));
    }

    private DesktopWindow Open(
        string title, DesktopApp? app, string heading, string message, string detail, IReadOnlyList<string> buttons,
        int cancel, bool isAlert, Action<int, string?>? answered, string? field = null, bool isAboveAll = false)
    {
        InterfaceView view = new(InterfaceReader.Parse(Document(message, detail, buttons, cancel, field is not null)), Typeface);
        Say("heading", heading, MostHeadingLines, 17);
        Say("message", message, MostTextLines, 13);
        Say("detail", detail, MostTextLines, 13);
        for (var index = 0; index < buttons.Count; index++)
            view.SetText((LabelledElement)view.Document.Find($"button{index}")!, buttons[index]);

        // The buttons are held to the bottom, so the window is as tall as the words, the buttons, and the room around them.
        var words = view.AreaOf(view.Document.Find("words")!);
        var row = view.AreaOf(view.Document.Find("buttons")!);
        view.Resize(Width, words.Bottom + 14 + row.Height + Margin);

        // What's in the field is all selected, so typing replaces it.
        var entry = view.Document.Find(FieldName) as TextFieldElement;
        if (entry is not null)
        {
            view.SetText(entry, field!);
            view.Focus(entry);
        }

        var answer = cancel;
        DesktopWindow? window = null;
        window = new DesktopWindow(title, view)
        {
            App = app,
            IsAlert = isAlert,
            IsDialog = true,
            Reported = pressed =>
            {
                if (pressed.Kind != ViewEventKind.Pressed)
                    return;
                answer = pressed.Name[^1] - '0';
                windows.Close(window!);
            },
            Closed = () => answered?.Invoke(answer, entry is null ? null : view.TextOf(entry)),
        };
        if (isAboveAll)
            windows.OpenAbove(window);
        else
            windows.Open(window);
        return window;

        void Say(string name, string words, int mostLines, int size)
        {
            if (view.Document.Find(name) is LabelledElement element)
                view.SetText(element, Fit(words, mostLines, size));
        }
    }

    // The words are set afterwards, so nothing in them can be taken for part of the document.
    private string Document(string message, string detail, IReadOnlyList<string> buttons, int cancel, bool hasField)
    {
        var widths = buttons.Select(button => Math.Max(LeastButtonWidth, Typeface.Measure(button, 13) + (Margin * 2) + 1)).ToArray();
        var total = widths.Sum() + (ButtonGap * (widths.Length - 1));

        StringBuilder document = new();
        document.Append(CultureInfo.InvariantCulture, $"""
            <Interface><Window width="{Width}" height="1"/>
            <VStack name="words" x="{Margin}" y="{Margin}" width="{TextWidth}" spacing="5">
            <Text name="heading" style="heading" overflow="wrap"/>
            """);
        if (message.Length > 0)
            document.Append("""<Text name="message" overflow="wrap"/>""");
        if (detail.Length > 0)
            document.Append("""<Text name="detail" style="dim" overflow="wrap"/>""");
        if (hasField)
            document.Append(CultureInfo.InvariantCulture, $"""<TextField name="{FieldName}"/>""");
        document.Append(CultureInfo.InvariantCulture, $"""
            </VStack><HStack name="buttons" right="{Margin}" bottom="{Margin}" width="{Math.Min(total, TextWidth)}" spacing="{ButtonGap}">
            """);
        for (var index = 0; index < widths.Length; index++)
        {
            // Labels too long for the row share it, and are shortened.
            var width = total <= TextWidth ? $"width=\"{widths[index]}\"" : "";
            var keys = index == cancel ? "keys=\"Escape\"" : "";
            var isDefault = index == widths.Length - 1 ? "default=\"true\"" : "";
            document.Append(CultureInfo.InvariantCulture, $"<Button name=\"button{index}\" {width} {keys} {isDefault}/>");
        }

        return document.Append("</HStack></Interface>").ToString();
    }

    private string Fit(string words, int mostLines, int size)
    {
        if (words.Length > MostCharacters)
            words = words[..(char.IsHighSurrogate(words[MostCharacters - 1]) ? MostCharacters - 1 : MostCharacters)];
        var lines = TextLines.Break(words, TextWidth - 1, size, TextOverflow.Wrap, Typeface);
        return lines.Count <= mostLines
            ? words
            : string.Join('\n', lines.Take(mostLines)) + "…";
    }
}
