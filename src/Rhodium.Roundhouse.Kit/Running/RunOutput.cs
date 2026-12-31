using System.Collections.Concurrent;
using System.Collections.ObjectModel;
using Rhodium.Airo.Projects;
using Rhodium.Bundles;
using Rhodium.Roundhouse.Projects;
using Rhodium.Roundhouse.Testing;

namespace Rhodium.Roundhouse.Running;

/// <summary>
/// What an app has printed since it was run, and what went wrong in it. Lines can be heard on any thread, and show in <see cref="Lines"/> once
/// they're taken in, so a list can show that as it is.
/// </summary>
public sealed class RunOutput
{
    /// <summary>How many lines are kept. The oldest go first.</summary>
    public const int Most = 1000;

    private const string Error = "Lua error: ";
    private const string Traceback = "stack traceback:";

    private readonly AppProject project;
    private readonly Bundle bundle;
    private readonly bool knowsApps;
    private readonly ConcurrentQueue<(string Text, string? App)> heard = new();
    private long count;

    /// <param name="knowsApps">Whether a line comes with the app it's from. If it doesn't, every line is taken to be this one's.</param>
    internal RunOutput(AppProject project, Bundle bundle, bool knowsApps) => (this.project, this.bundle, this.knowsApps) = (project, bundle, knowsApps);

    /// <summary>The lines, oldest first.</summary>
    public ObservableCollection<ResultLine> Lines { get; } = [];

    /// <summary>Hears a line, on any thread.</summary>
    internal void Hear(string text, string? app)
    {
        if (!IsFromApp(text, app))
            return;
        heard.Enqueue((text, app));

        // There's no use in more than are kept.
        while (heard.Count > Most * 2)
            heard.TryDequeue(out _);
    }

    /// <summary>Takes in what's been heard. Whoever shows <see cref="Lines"/> calls it.</summary>
    /// <returns>Whether there was anything.</returns>
    public bool TakeIn()
    {
        var isAny = false;
        while (heard.TryDequeue(out var line))
        {
            isAny = true;
            Take(project.WithFilesNamed(line.Text), line.App);
        }

        while (Lines.Count > Most)
            Lines.RemoveAt(0);
        return isAny;
    }

    // What the system says about it has no app, so it goes by the name.
    private bool IsFromApp(string text, string? app) =>
        !knowsApps || (app is null ? text.StartsWith(bundle.Name + " ", StringComparison.Ordinal) || text.Contains($"{project.Name}{Bundle.Extension}/", StringComparison.Ordinal)
            : app == bundle.Identifier);

    private void Take(string text, string? app)
    {
        // How the code got there comes after the error, and only counts when the error doesn't say where it was.
        if (text.StartsWith(Traceback, StringComparison.Ordinal) && Lines is [.., { Kind: ResultKind.Error } last])
        {
            if (last.Place is null && FilePlace.FindIn(text) is { } from)
                Lines[^1] = last with { Place = from.Place };
            return;
        }

        var isError = text.StartsWith(Error, StringComparison.Ordinal) || (app is null && text.StartsWith($"{bundle.Name} crashed: ", StringComparison.Ordinal));
        FilePlace? place = null;
        if (isError && FilePlace.FindIn(text) is var (found, words))
        {
            place = found;
            text = text.Remove(text.IndexOf(words, StringComparison.Ordinal), words.Length);
        }

        Lines.Add(new ResultLine("", text, place) { Kind = isError ? ResultKind.Error : ResultKind.Printed, Number = ++count });
    }
}
