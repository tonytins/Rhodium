using System.Text;
using Rhodium.Interface.Documents;

namespace Rhodium.Shell;

/// <summary>
/// A <see cref="TextWriter"/> that passes complete lines to an <see cref="IShellOutput"/>.
/// </summary>
/// <remarks>
/// Lua writes text in pieces, such as <c>io.write("a")</c> then <c>print("b")</c>. This collects the pieces and
/// writes each line once it ends with <c>\n</c>. A <c>\r</c> before the <c>\n</c> is dropped. Text left without a
/// line break is written as a last line when the writer is disposed, not on <see cref="Flush"/>, so a flush in the
/// middle of a line doesn't split it.
/// </remarks>
public sealed class ShellOutputWriter(IShellOutput output) : TextWriter
{
    private readonly IShellOutput output = output ?? throw new ArgumentNullException(nameof(output));

    // The line so far: the parts that are finished, and the one still being added to.
    private readonly List<OutputPart> parts = [];
    private readonly StringBuilder part = new();
    private ColorRole? role;

    public override Encoding Encoding => Encoding.UTF8;

    public override void Write(char value)
    {
        ChangeRole(null);
        Add(value);
    }

    public override void Write(string? value) => Write(value, null);

    /// <summary>Writes text that's for something, such as a warning.</summary>
    public void Write(string? value, ColorRole? role)
    {
        if (value is null)
            return;

        foreach (var character in value)
        {
            ChangeRole(role);
            Add(character);
        }
    }

    /// <summary>
    /// Writes any text left without a line break as a line of its own, so what's written next starts on a new line.
    /// </summary>
    public void FinishLine()
    {
        if (part.Length > 0 || parts.Count > 0)
            EndLine();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            FinishLine();

        base.Dispose(disposing);
    }

    private void Add(char character)
    {
        if (character == '\n')
            EndLine();
        else
            part.Append(character);
    }

    private void ChangeRole(ColorRole? next)
    {
        if (next == role)
            return;
        FinishPart();
        role = next;
    }

    private void FinishPart()
    {
        if (part.Length == 0)
            return;
        parts.Add(new OutputPart(part.ToString(), role));
        part.Clear();
    }

    private void EndLine()
    {
        if (part.Length > 0 && part[^1] == '\r')
            part.Length--;

        // Nearly every line is one plain part.
        if (parts.Count == 0 && role is null)
        {
            output.WriteLine(part.ToString());
            part.Clear();
            return;
        }

        FinishPart();
        output.WriteParts(parts.ToArray());
        parts.Clear();
    }
}
