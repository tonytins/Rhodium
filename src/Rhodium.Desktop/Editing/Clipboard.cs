namespace Rhodium.Desktop.Editing;

/// <summary>What was cut or copied last. There's one, which every app shares, and it lasts as long as the system does.</summary>
public sealed class Clipboard
{
    public string Text { get; internal set; } = "";
}

/// <summary>What the Edit menu can do with the text the keyboard is on.</summary>
internal enum EditCommand
{
    Undo,
    Redo,
    Cut,
    Copy,
    Paste,
    SelectAll,
}
