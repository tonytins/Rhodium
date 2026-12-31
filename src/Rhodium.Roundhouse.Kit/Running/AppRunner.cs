using Rhodium.Airo.Projects;

namespace Rhodium.Roundhouse.Running;

/// <summary>How far a run has got.</summary>
public enum RunStep
{
    None,

    /// <summary>Building the app, and reaching Rhodium.</summary>
    Connecting,

    /// <summary>Someone is comparing the codes, or has to press Trust.</summary>
    Pairing,

    Sending,
}

/// <summary>
/// Runs a project's app on Rhodium: builds it, pairs if that's needed, sends it, and opens it. The connection stays, to hear what the app
/// prints, until <see cref="Close"/>.
/// </summary>
/// <remarks>Only one run goes on at a time. The events come on any thread.</remarks>
public sealed class AppRunner(RhodiumPlace place) : IDisposable
{
    private readonly Lock gate = new();
    private RhodiumLink? link;

    /// <summary>The step it's on, or something was printed.</summary>
    public event Action? Changed;

    /// <summary>The connection ended by itself, between runs. It comes with why.</summary>
    public event Action<string>? Ended;

    public RunStep Step { get; private set; }

    /// <summary>What the app has printed, or <see langword="null"/> before the first run.</summary>
    public RunOutput? Output { get; private set; }

    /// <summary>Runs the app, in place of a copy that's there.</summary>
    /// <param name="compare">Shows someone this computer's code, and gives whether Rhodium shows the same one.</param>
    /// <returns>Why the app didn't open, or <see langword="null"/> when it did.</returns>
    /// <exception cref="RhodiumException">It couldn't be sent.</exception>
    /// <exception cref="ProjectException">It couldn't be built.</exception>
    /// <exception cref="OperationCanceledException">It was stopped, or someone said the codes aren't the same.</exception>
    /// <exception cref="IOException">Its files couldn't be read.</exception>
    /// <exception cref="UnauthorizedAccessException">Its files couldn't be read.</exception>
    public async Task<string?> RunAsync(AppProject project, Func<string, Task<bool>> compare, CancellationToken stop)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(compare);
        try
        {
            MoveTo(RunStep.Connecting);
            Output = null;
            var app = await Task.Run(() => AppFiles.From(project), stop).ConfigureAwait(false);
            var open = await ReachAsync(compare, stop).ConfigureAwait(false);
            MoveTo(RunStep.Sending);
            await open.InstallAsync(app, stop).ConfigureAwait(false);

            // From here on, so the copy that was open has had its last word.
            Output = new RunOutput(project, app.Bundle, open.KnowsApps);
            try
            {
                await open.LaunchAsync(app.FileName, stop).ConfigureAwait(false);
                return null;
            }
            catch (RhodiumException exception) when (exception.Fault == RhodiumFault.Refused)
            {
                return exception.Message;
            }
        }
        catch (RhodiumException exception) when (exception.Fault == RhodiumFault.Refused)
        {
            throw new RhodiumException(RhodiumFault.Refused, Words.With("rhodiumRefused", exception.Message.TrimEnd('.')), exception);
        }
        catch (Exception exception) when (exception is OperationCanceledException or RhodiumException)
        {
            // Part of an app may be on its way, or an answer to something nobody is waiting for any more.
            Close();
            throw;
        }
        finally
        {
            MoveTo(RunStep.None);
        }
    }

    /// <summary>Lets Rhodium go. The app stays open there.</summary>
    public void Close()
    {
        RhodiumLink? had;
        lock (gate)
            (had, link) = (link, null);
        had?.Dispose();
    }

    public void Dispose() => Close();

    private async Task<RhodiumLink> ReachAsync(Func<string, Task<bool>> compare, CancellationToken stop)
    {
        if (link is { Ended.IsCompleted: false } still)
            return still;
        Close();

        RhodiumLink made;
        try
        {
            made = await BeginAsync(open => open.ConnectAsync(stop), stop).ConfigureAwait(false);
        }
        catch (RhodiumException exception) when (exception.Fault == RhodiumFault.Unpaired)
        {
            made = await BeginAsync(open => open.PairAsync(code =>
            {
                MoveTo(RunStep.Pairing);
                return compare(code);
            }, stop), stop).ConfigureAwait(false);
        }

        lock (gate)
            link = made;
        _ = WatchAsync(made);
        return made;
    }

    private async Task<RhodiumLink> BeginAsync(Func<RhodiumLink, Task> begin, CancellationToken stop)
    {
        var open = await RhodiumLink.OpenAsync(place, Hear, stop).ConfigureAwait(false);
        try
        {
            await begin(open).ConfigureAwait(false);
            await open.ListenAsync(stop).ConfigureAwait(false);
            return open;
        }
        catch
        {
            open.Dispose();
            throw;
        }
    }

    // While something is being sent, whoever is sending it hears.
    private async Task WatchAsync(RhodiumLink open)
    {
        if (await open.Ended.ConfigureAwait(false) is { } why && Step == RunStep.None)
            Ended?.Invoke(why.Message);
    }

    private void Hear(string text, string? app)
    {
        if (Output is not { } output)
            return;
        output.Hear(text, app);
        Changed?.Invoke();
    }

    private void MoveTo(RunStep step)
    {
        Step = step;
        Changed?.Invoke();
    }
}
