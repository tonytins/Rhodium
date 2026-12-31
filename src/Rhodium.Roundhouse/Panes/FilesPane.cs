using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Templates;
using Avalonia.Input;
using Avalonia.Media;
using Rhodium.Roundhouse.Projects;

namespace Rhodium.Roundhouse.Panes;

/// <summary>A project's files, under the folders they're in.</summary>
public sealed class FilesPane : DockPanel
{
    private readonly TextBlock header = new() { Margin = new Thickness(12, 9, 12, 4), TextTrimming = TextTrimming.CharacterEllipsis };
    private IReadOnlyList<ProjectFile> files = [];
    private List<Row> rows = [];
    private bool isFollowing;

    public FilesPane()
    {
        header.Classes.Add("header");
        SetDock(header, Dock.Top);
        List = new ListBox
        {
            Background = Brushes.Transparent,
            BorderThickness = default,
            Padding = new Thickness(0, 0, 0, 6),
            ItemTemplate = new FuncDataTemplate<Row>((row, _) => row is null ? null : TextFor(row)),
        };
        ScrollViewer.SetHorizontalScrollBarVisibility(List, ScrollBarVisibility.Disabled);
        List.Classes.Add("rows");
        AutomationProperties.SetName(List, Words.Of("files"));

        // A folder is only a heading, and a picture can't be worked on. The arrow keys go past both.
        List.ContainerPrepared += (_, e) => e.Container.IsEnabled = rows[e.Index].File is { IsText: true };
        List.SelectionChanged += (_, _) =>
        {
            if (!isFollowing && List.SelectedItem is Row { File: { IsText: true } file })
                Chose?.Invoke(file);
        };
        Children.AddRange([header, List]);
    }

    /// <summary>Someone chose a file here.</summary>
    public event Action<ProjectFile>? Chose;

    public ListBox List { get; }

    internal IEnumerable<string> Shown => rows.Select(row => row.Words);

    /// <summary>Gives the chosen file the keyboard.</summary>
    public void TakeKeyboard()
    {
        if (List.SelectedItem is { } row && List.ContainerFromItem(row) is { } container)
            container.Focus(NavigationMethod.Tab);
        else
            List.Focus(NavigationMethod.Tab);
    }

    /// <summary>Shows a project's files, and which is open.</summary>
    public void Show(OpenProject project)
    {
        ArgumentNullException.ThrowIfNull(project);
        header.Text = project.Name;
        isFollowing = true;
        try
        {
            if (!ReferenceEquals(files, project.Files))
            {
                var hadKeyboard = List.IsKeyboardFocusWithin;
                files = project.Files;
                rows = [.. RowsFor(files)];
                List.ItemsSource = rows;
                if (hadKeyboard)
                    List.Focus();
            }

            var chosen = project.CurrentFile is { } current ? rows.FindIndex(row => row.File == current) : -1;
            if (List.SelectedIndex == chosen)
                return;
            List.SelectedIndex = chosen;
            if (chosen >= 0)
                List.ScrollIntoView(chosen);
        }
        finally
        {
            isFollowing = false;
        }
    }

    private static IEnumerable<Row> RowsFor(IReadOnlyList<ProjectFile> files)
    {
        string? folder = null;
        foreach (var file in files)
        {
            if (file.Folder != folder)
                yield return new Row(folder = file.Folder, null);
            yield return new Row(file.Name, file);
        }
    }

    private static TextBlock TextFor(Row row)
    {
        TextBlock text = new() { Text = row.Words, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(row.File is null ? 0 : 12, 0, 0, 0) };
        if (row.File is null)
            text.Classes.Add("detail");
        else if (!row.File.IsText)
            text.Classes.Add("quiet");
        return text;
    }

    /// <param name="File">The file, or <see langword="null"/> for a folder's row.</param>
    private sealed record Row(string Words, ProjectFile? File);
}
