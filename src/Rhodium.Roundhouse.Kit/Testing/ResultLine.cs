using Rhodium.Roundhouse.Projects;

namespace Rhodium.Roundhouse.Testing;

/// <summary>What a line of the results is, which is how it's shown.</summary>
public enum ResultKind
{
    FailedTest,

    /// <summary>What an app printed on Rhodium, in its own words.</summary>
    Printed,

    /// <summary>What went wrong in an app on Rhodium.</summary>
    Error,
}

/// <summary>One thing to know about a run, and where in the project it came from.</summary>
/// <param name="Heading">What it's about, such as a test's name.</param>
/// <param name="Words">What happened.</param>
/// <param name="Place">The line to look at, or <see langword="null"/> when nothing says.</param>
public sealed record ResultLine(string Heading, string Words, FilePlace? Place)
{
    public ResultKind Kind { get; init; }

    /// <summary>Tells apart lines that say the same, where that can happen.</summary>
    public long Number { get; init; }

    /// <summary>Makes one from why airo says a test failed: the reason alone, with where it was taken out of it.</summary>
    internal static ResultLine Of(string heading, string file, string failure)
    {
        var found = FilePlace.FindIn(failure);

        // How the code got there is for whoever has nothing to choose.
        var trace = failure.IndexOf("stack traceback:", StringComparison.Ordinal);
        var words = (trace < 0 ? failure : failure[..trace]).ReplaceLineEndings(" ").Trim();
        if (found is not null)
            words = Without(words, found.Value.Words);
        words = Without(words, "Lua error: ");
        return new ResultLine(heading, words.Length == 0 ? failure : Capitalized(words), found?.Place ?? new FilePlace(file, 1));
    }

    // A name from the code, such as app:text, stays as it's written.
    private static string Capitalized(string words) =>
        words.Split(' ')[0].All(letter => char.IsLetter(letter) || letter is '\'') ? char.ToUpperInvariant(words[0]) + words[1..] : words;

    private static string Without(string words, string part) =>
        words.IndexOf(part, StringComparison.Ordinal) is >= 0 and var at ? words.Remove(at, part.Length) : words;
}
