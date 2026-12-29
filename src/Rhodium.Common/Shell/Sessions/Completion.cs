using System.Text;
using Rhodium.Interface.Documents;
using Rhodium.Scripting;

namespace Rhodium.Shell.Sessions;

/// <summary>Finishes what someone is typing: a command's name for the first word, and a file's or a folder's for the rest.</summary>
internal static class Completion
{
    /// <inheritdoc cref="ShellSession.Complete"/>
    public static (string Line, IReadOnlyList<OutputPart> Choices) Complete(
        string line, string directory, CommandRegistry commands, FileRoot? root)
    {
        ArgumentNullException.ThrowIfNull(line);
        var (start, word, isFirst) = LastWord(line);
        var isCommand = isFirst && !word.Contains('/');
        var cut = isCommand ? 0 : word.LastIndexOf('/') + 1;
        var typed = word[cut..];
        var names = isCommand
            ? commands.Commands.Select(command => (command.Name, IsFolder: false))
            : NamesIn(ShellPaths.Resolve(directory, cut == 0 ? "." : word[..cut]), root);

        // The disk ignores case, and so do commands.
        var found = names.Where(name => name.Name.StartsWith(typed, StringComparison.OrdinalIgnoreCase))
            .OrderBy(name => name.Name, StringComparer.OrdinalIgnoreCase).ToArray();
        if (found.Length == 0)
            return (line, []);

        var shared = found[0].Name;
        foreach (var (name, _) in found)
        {
            while (!name.StartsWith(shared, StringComparison.OrdinalIgnoreCase))
                shared = shared[..^1];
        }

        if (found.Length > 1 && shared.Length == typed.Length)
            return (line, [.. found.Select(name => name.IsFolder ? new OutputPart(name.Name + "/", ColorRole.Folder) : new OutputPart(name.Name))]);

        var isWhole = found.Length == 1;
        var finished = word[..cut] + shared + (isWhole && found[0].IsFolder ? "/" : "");
        var ends = isWhole && !found[0].IsFolder;
        return (line[..start] + Quoted(finished, ends) + (ends ? " " : ""), []);
    }

    // Where the last word starts, and what it says, read as the shell reads words, though its quote may still be open.
    private static (int Start, string Word, bool IsFirst) LastWord(string line)
    {
        StringBuilder word = new();
        var (start, isFirst, inWord, quote) = (line.Length, true, false, '\0');
        for (var index = 0; index < line.Length; index++)
        {
            var character = line[index];
            if (quote == '\0' && character is (' ' or '\t'))
            {
                isFirst &= !inWord;
                inWord = false;
                word.Clear();
                start = line.Length;
                continue;
            }

            if (!inWord)
                (inWord, start) = (true, index);
            var next = index + 1 < line.Length ? line[index + 1] : '\0';
            if (character == quote)
                quote = '\0';
            else if (quote == '\0' && character is ('"' or '\''))
                quote = character;
            else if (character == '\\' && next != '\0' && (quote == '\0' || (quote == '"' && next is ('"' or '\\'))))
                word.Append(line[++index]);
            else
                word.Append(character);
        }

        return (start, word.ToString(), isFirst);
    }

    private static IEnumerable<(string Name, bool IsFolder)> NamesIn(string folder, FileRoot? root)
    {
        try
        {
            var path = FileRoot.Host(root, folder);
            if (!Directory.Exists(path))
                return [];
            return [
                .. Directory.GetDirectories(path).Select(name => (Path.GetFileName(name), true)),
                .. Directory.GetFiles(path).Select(name => (Path.GetFileName(name), false)),
            ];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Not being able to look is the same to whoever pressed Tab as there being nothing to find.
            return [];
        }
    }

    // A quote is left open while there's more to type.
    private static string Quoted(string word, bool isFinished) =>
        word.AsSpan().ContainsAny(" \t\"'\\")
            ? $"\"{word.Replace("\\", "\\\\").Replace("\"", "\\\"")}{(isFinished ? "\"" : "")}"
            : word;
}
