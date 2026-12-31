using Avalonia.Controls;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Rhodium.Roundhouse.Files;
using Rhodium.Roundhouse.Logging;
using Rhodium.Roundhouse.Menus;
using Rhodium.Roundhouse.Projects;
using Rhodium.Roundhouse.Running;

namespace Rhodium.Roundhouse;

/// <summary>
/// Decides which window there is: the one with something open, or the welcome window when nothing is. Everything that opens or starts something
/// goes through here, and what's opened is remembered.
/// </summary>
public sealed class Workbench
{
    private readonly SystemFiles system;
    private readonly WindowParts parts;
    private readonly RhodiumPlace rhodium;
    private readonly Memory memory;
    private readonly Action quit;
    private readonly FileCommands commands;

    /// <param name="rhodium">Where apps are run.</param>
    /// <param name="quit">Closes every window, and stops if they all agree to.</param>
    public Workbench(SystemFiles system, WindowParts parts, Memory memory, RhodiumPlace rhodium, Action quit)
    {
        ArgumentNullException.ThrowIfNull(system);
        ArgumentNullException.ThrowIfNull(parts);
        ArgumentNullException.ThrowIfNull(memory);
        ArgumentNullException.ThrowIfNull(rhodium);
        ArgumentNullException.ThrowIfNull(quit);
        (this.system, this.parts, this.memory, this.rhodium, this.quit) = (system, parts, memory, rhodium, quit);
        commands = new FileCommands(this);
    }

    /// <summary>The window that's showing changed.</summary>
    public event Action<Window>? Showed;

    /// <summary>The window with something open, or <see langword="null"/>.</summary>
    public MainWindow? Main { get; private set; }

    internal WelcomeWindow? Welcome { get; private set; }

    private Window? Front => (Window?)Main ?? Welcome;

    /// <summary>Starts with something open, or the welcome window when there's nothing to open or it can't be.</summary>
    public async Task StartAsync(string? path)
    {
        if ((path is null || !await OpenAsync(path)) && Welcome is null)
            ShowWelcome();
    }

    /// <summary>Opens a project or a file in place of what's open. A file of the project that's open is only turned to.</summary>
    /// <returns>Whether it did. If it couldn't, it's been said why.</returns>
    public async Task<bool> OpenAsync(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        if (Main is not null && !await Main.CanLeaveAsync(Words.Of("openAnyway")))
            return false;

        OpenProject opened;
        try
        {
            opened = OpenProject.Open(path, system);
        }
        catch (OpenFileException exception)
        {
            RoundhouseLog.For("Files").Warn(exception, "{Path} couldn't be opened.", path);
            Say(exception.Message);
            return false;
        }

        RoundhouseLog.For("Files").Info("Opened {Path}.", opened.Location);
        memory.Add(opened.Location);
        if (Main is { } main)
        {
            if (opened.Project is not null && main.Project.Project?.Root == opened.Project.Root)
                return main.TurnTo(opened.Current.File.Path);
            main.Show(opened);
            return true;
        }

        Main = new MainWindow(opened, commands, rhodium, parts);
        Main.Closed += OnMainClosed;
        Main.Show();
        Showed?.Invoke(Main);
        var welcome = Welcome;
        Welcome = null;
        welcome?.Close();
        return true;
    }

    /// <summary>Asks about a new project, makes it, and opens it.</summary>
    public async Task NewProjectAsync()
    {
        if (Front is not { } front)
            return;
        NewProjectWindow asks = new(memory.NextProject, parts);
        if (await asks.ShowDialog<string?>(front) is not { } made)
            return;
        memory.Made(asks.Draft);
        await OpenAsync(made);
    }

    public async Task AskForProjectAsync()
    {
        if (Front is not { } front)
            return;
        var folders = await front.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = Words.Of("openProjectTitle") });
        if (folders is [var folder, ..] && folder.TryGetLocalPath() is { } path)
            await OpenAsync(path);
    }

    public async Task AskForInterfaceAsync()
    {
        if (Front is not { } front)
            return;
        var files = await front.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Words.Of("openTitle"),
            FileTypeFilter = [new FilePickerFileType(Words.Of("interfaces")) { Patterns = ["*.uix"] }],
        });
        if (files is [var file, ..] && file.TryGetLocalPath() is { } path)
            await OpenAsync(path);
    }

    public void Quit() => quit();

    public void ShowAbout()
    {
        if (Front is { } front)
            _ = new MessageWindow(Words.Of("about"), Words.With("aboutHeading", Program.Version.Number),
                    Program.Version.IsModified ? Words.With("aboutDetailsModified", Program.Version.Commit) : Words.With("aboutDetails", Program.Version.Commit), null, parts)
                .ShowDialog(front);
    }

    /// <summary>Says that something went wrong which nothing expected, and carries on.</summary>
    public void Report(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        RoundhouseLog.For("Roundhouse").Error(exception, "Nothing caught this.");
        Say(Words.With("wentWrong", exception.Message));
    }

    private void ShowWelcome()
    {
        Welcome = new WelcomeWindow(memory, OpenAsync, commands, parts);
        Welcome.Closed += (sender, _) =>
        {
            // It closes by itself when something opens. Otherwise, there's nothing left.
            if (sender is not WelcomeWindow closed || closed != Welcome)
                return;
            Welcome = null;
            if (!closed.IsQuitting)
                quit();
        };
        Welcome.Show();
        Showed?.Invoke(Welcome);
    }

    // Quitting closes every window, and goes on by itself unless one had to ask something first.
    private void OnMainClosed(object? sender, EventArgs e)
    {
        var (isQuitting, hadToAsk) = (Main!.IsQuitting, Main.HadToAsk);
        Main = null;
        if (!isQuitting)
            ShowWelcome();
        else if (hadToAsk)
            quit();
    }

    private void Say(string problem)
    {
        if (Main is not null)
        {
            Main.Say(problem);
            return;
        }

        // Given something to open that can't be, there's no window yet to say it in.
        if (Welcome is null)
            ShowWelcome();
        var welcome = Welcome!;
        Dispatcher.UIThread.Post(() =>
        {
            if (welcome.IsVisible)
                _ = new MessageWindow(Words.Of("roundhouse"), problem, null, null, parts).ShowDialog(welcome);
        }, DispatcherPriority.Loaded);
    }
}
