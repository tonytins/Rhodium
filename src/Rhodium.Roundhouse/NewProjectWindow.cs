using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Platform.Storage;
using Rhodium.Roundhouse.Panes;
using Rhodium.Roundhouse.Projects;

namespace Rhodium.Roundhouse;

/// <summary>Asks what a new project is called and where it goes. Only the name has to be typed.</summary>
internal sealed class NewProjectWindow : NewWindow
{
    private readonly string identifierStart;
    private readonly PopupKey kinds;

    // The fields someone has been in and left, so what's in them isn't unfinished.
    private readonly HashSet<DraftField> left = [];
    private StartsWith kind;

    /// <param name="first">What it begins with.</param>
    public NewProjectWindow(ProjectDraft first, WindowParts parts)
        : base(Words.Of("newProject"), 460)
    {
        (identifierStart, kind) = (first.IdentifierStart, first.Kind);
        NameBox = Field(DraftField.Name, Words.Of("name"));
        IdentifierBox = Field(DraftField.Identifier, Words.Of("identifier"));
        FolderBox = Field(DraftField.Folder, Words.Of("folder"));
        FolderBox.Text = first.Folder;
        IReadOnlyList<string> names = [Words.Of("window"), Words.Of("shellScreen"), Words.Of("desktop"), Words.Of("panel")];
        kinds = new PopupKey(Words.Of("startsWith"), chosen => Choose((StartsWith)chosen));
        (kinds.Button.Width, kinds.Button.HorizontalAlignment, kinds.Button.HorizontalContentAlignment) = (150, HorizontalAlignment.Left, HorizontalAlignment.Stretch);
        void Choose(StartsWith chosen)
        {
            kind = chosen;
            kinds!.Show(names, (int)chosen);
            Changed();
        }

        var choose = Keys.Make(Words.Of("chooseFolder"), () => _ = ChooseFolderAsync());
        choose.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(choose, Dock.Right);
        FormGrid form = new(82) { RowSpacing = 8 };
        form.AddRow(Words.Of("name"), NameBox);
        form.AddRow(Words.Of("startsWith"), kinds.Button);
        form.AddRow(Words.Of("identifier"), IdentifierBox);
        form.AddRow(Words.Of("folder"), new DockPanel { Children = { choose, FolderBox } });
        form.AddRow(null, Line);
        Assemble(form, parts, Cancel, Create);
        Choose(kind);
        Opened += (_, _) => NameBox.Focus();
    }

    /// <summary>What's been asked for so far.</summary>
    public ProjectDraft Draft => new(NameBox.Text ?? "", kind, IdentifierBox.Text ?? "", FolderBox.Text ?? "", identifierStart);

    internal TextBox NameBox { get; }

    internal TextBox IdentifierBox { get; }

    internal TextBox FolderBox { get; }

    internal PopupKey Kinds => kinds;

    protected override (string Words, bool IsWrong, bool CanMake) Check()
    {
        var draft = Draft;
        IdentifierBox.PlaceholderText = draft.OfferedIdentifier;
        var problem = draft.Problem();

        // What may only be half typed isn't a mistake yet. It can't be made either.
        var isSaid = problem is { MayBeUnfinished: false } || (problem is not null && left.Contains(problem.Field));
        foreach (var (field, box) in ((DraftField, TextBox)[])[(DraftField.Name, NameBox), (DraftField.Identifier, IdentifierBox), (DraftField.Folder, FolderBox)])
            box.Classes.Set("mistaken", isSaid && problem!.Field == field);
        var hasName = draft.Name.Trim().Length > 0;
        return (isSaid ? problem!.Reason : hasName ? Words.With("makes", draft.Target) : "", isSaid, hasName && problem is null);
    }

    protected override void FinishAll() => left.UnionWith(Enum.GetValues<DraftField>());

    protected override string Make() => Draft.Make();

    private TextBox Field(DraftField field, string name)
    {
        var box = Field(name);
        box.TextChanged += (_, _) =>
        {
            if (left.Remove(field))
                Refresh();
        };
        box.LostFocus += (_, _) =>
        {
            if (left.Add(field))
                Refresh();
        };
        return box;
    }

    private async Task ChooseFolderAsync()
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
        {
            Title = Words.Of("chooseFolderTitle"),
            SuggestedStartLocation = HomePath.Full(Draft.Folder) is { } now && Directory.Exists(now) ? await StorageProvider.TryGetFolderFromPathAsync(now) : null,
        });
        if (folders is [var folder, ..] && folder.TryGetLocalPath() is { } path)
            FolderBox.Text = HomePath.Short(Path.TrimEndingDirectorySeparator(path));
    }
}
