namespace Rhodium.Shell;

/// <summary>The text console a person sits at: a screen, a keyboard, and a way to interrupt what's running.</summary>
public interface IShellConsole : IShellOutput
{
    /// <summary>How much text fits on the screen.</summary>
    ScreenSize Size { get; }

    /// <summary>Shows a prompt and reads a line, or gives <see langword="null"/> when there are no more.</summary>
    string? ReadLine(string prompt);

    /// <summary>
    /// Why running code should stop, once the person has asked it to, or <see langword="null"/>. It's checked often, so it
    /// never waits.
    /// </summary>
    string? Interruption();
}

/// <summary>A text screen's size, in characters.</summary>
public readonly record struct ScreenSize(int Columns, int Rows);
