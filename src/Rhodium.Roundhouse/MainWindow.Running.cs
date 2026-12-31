using System.Diagnostics.CodeAnalysis;
using Avalonia.Threading;
using Rhodium.Airo.Projects;
using Rhodium.Roundhouse.Logging;
using Rhodium.Roundhouse.Projects;
using Rhodium.Roundhouse.Running;

namespace Rhodium.Roundhouse;

/// <summary>Running the app on Rhodium, and showing what it prints there.</summary>
public sealed partial class MainWindow
{
    // What was run, and how that went.
    private readonly Tried ran = new();
    private readonly AppRunner runner;
    private CancellationTokenSource? running;
    private string runWords = "";
    private PairWindow? pairing;
    private int isCatchingUp;

    internal Avalonia.Controls.Button Run { get; }

    internal PairWindow? Pairing => pairing;

    [MemberNotNullWhen(true, nameof(running))]
    private bool IsRunning => running is not null;

    /// <summary>Runs the app on Rhodium, or stops it from being sent.</summary>
    internal async Task RunAsync()
    {
        if (IsRunning)
        {
            running.Cancel();
            return;
        }

        if (isTesting || !IsReady(out var app))
            return;
        using CancellationTokenSource stop = new();
        (running, runWords, showsRun) = (stop, "", true);
        ran.Begin(app);
        Results.IsVisible = false;
        var (name, log) = (project.Name, RoundhouseLog.For("Rhodium"));
        Refresh();
        string? problem = null;
        try
        {
            var refused = await runner.RunAsync(app, code => Dispatcher.UIThread.Invoke(() => AskAboutCode(code)), stop.Token);
            CatchUp();
            if (refused is null)
                runWords = Words.With("openedOnRhodium", name);
            else if (runner.Output?.Lines.Count > 0)
                runWords = Words.With("notOpenedOnRhodium", name);
            else
                problem = Words.With("rhodiumRefused", refused.TrimEnd('.'));
            log.Info("Ran {Name}: {Outcome}", name, refused ?? "it opened.");
        }
        catch (OperationCanceledException)
        {
            problem = Words.With("notSent", name);
        }
        catch (RhodiumException exception)
        {
            log.Warn(exception, "{Name} couldn't be run.", name);
            problem = exception.Message;
        }
        catch (Exception exception) when (exception is ProjectException or IOException or UnauthorizedAccessException)
        {
            log.Warn(exception, "{Name} couldn't be built.", name);
            problem = Words.With("notBuilt", name, exception.Message.TrimEnd('.'));
        }
        catch (Exception exception)
        {
            // A fault in here mustn't leave Roundhouse sending for good.
            log.Error(exception, "Running {Name} stopped.", name);
            problem = Words.With("wentWrong", exception.Message);
        }

        // Another project may have been opened meanwhile.
        if (running != stop)
            return;
        running = null;
        ClosePairing();
        if (problem is not null)
            Refuse(problem);
        Results.IsVisible = runWords.Length > 0 && runner.Output?.Lines.Count > 0;
        Refresh();
    }

    // The window stays until Trust has been pressed there, or it's come to nothing.
    private Task<bool> AskAboutCode(string code)
    {
        if (!IsRunning)
            return Task.FromResult(false);
        var stop = running;
        PairWindow asks = new(code, parts);
        pairing = asks;
        asks.Closed += (_, _) =>
        {
            if (pairing != asks)
                return;
            pairing = null;
            stop.Cancel();
        };
        _ = asks.ShowDialog(this);
        return asks.Answer;
    }

    private void ClosePairing()
    {
        var asks = pairing;
        pairing = null;
        asks?.Close();
    }

    // It's one at a time, however much is printed.
    private void OnRunnerChanged()
    {
        if (Interlocked.Exchange(ref isCatchingUp, 1) == 0)
            Dispatcher.UIThread.Post(CatchUp, DispatcherPriority.Background);
    }

    private void CatchUp()
    {
        Interlocked.Exchange(ref isCatchingUp, 0);
        if (pairing is not null && runner.Step is not RunStep.Pairing)
            ClosePairing();
        var hadNone = runner.Output is not { Lines.Count: > 0 };
        var isNew = false;
        Results.KeepAtEnd(() => isNew = runner.Output?.TakeIn() == true);

        // The first line opens the list. Once it's been closed, it stays closed.
        if (isNew && hadNone && showsRun && !IsRunning)
            Results.IsVisible = true;
        RefreshResults();
    }

    private void OnRunnerEnded(string why) => Dispatcher.UIThread.Post(() =>
    {
        RoundhouseLog.For("Rhodium").Info("The connection ended: {Why}", why);
        Say(why);
    });

    private void ForgetRun()
    {
        running?.Cancel();
        running = null;
        ClosePairing();
        runner.Close();
        runWords = "";
        showsRun = false;
        ran.Forget();
        Results.IsVisible = false;
    }

    // Nothing, while there's nothing to say.
    private string RunWords()
    {
        if (IsRunning)
        {
            return runner.Step switch
            {
                RunStep.Sending => Words.With("sending", project.Name),
                RunStep.Pairing => "",
                _ => Words.Of("connecting"),
            };
        }

        return runWords.Length > 0 && ran.IsOld ? Words.With("beforeChange", runWords) : runWords;
    }
}
