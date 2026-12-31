using Avalonia.Controls;
using Avalonia.Layout;
using Rhodium.Airo.Projects;
using Rhodium.Roundhouse.Panes;
using Rhodium.Roundhouse.Projects;

namespace Rhodium.Roundhouse;

/// <summary>Asks what kind of interface to add to a project, and what it's called. A name is offered, so Enter is enough.</summary>
internal sealed class NewInterfaceWindow : NewWindow
{
    private readonly AppProject project;
    private readonly bool hasSystem;
    private InterfaceKind kind;

    /// <param name="hasSystem">Whether the app has System, which a panel needs.</param>
    public NewInterfaceWindow(AppProject project, bool hasSystem, WindowParts parts)
        : base(Words.Of("newInterface"), 400)
    {
        (this.project, this.hasSystem) = (project, hasSystem);
        NameBox = Field(Words.Of("name"));
        IReadOnlyList<string> names = [Words.Of("window"), Words.Of("shellScreen"), Words.Of("panel"), Words.Of("drawer"), Words.Of("statusItem")];
        Kinds = new PopupKey(Words.Of("kind"), chosen => Choose((InterfaceKind)chosen));
        (Kinds.Button.Width, Kinds.Button.HorizontalAlignment, Kinds.Button.HorizontalContentAlignment) = (150, HorizontalAlignment.Left, HorizontalAlignment.Stretch);
        void Choose(InterfaceKind chosen)
        {
            kind = chosen;
            Kinds!.Show(names, (int)chosen);
            Changed();
        }

        FormGrid form = new(46) { RowSpacing = 8 };
        form.AddRow(Words.Of("kind"), Kinds.Button);
        form.AddRow(Words.Of("name"), NameBox);
        form.AddRow(null, Line);
        Assemble(form, parts, Cancel, Create);
        Choose(kind);
        Opened += (_, _) => NameBox.Focus();
    }

    internal TextBox NameBox { get; }

    internal PopupKey Kinds { get; }

    private InterfaceDraft Draft => new(project, kind, NameBox.Text ?? "");

    protected override (string Words, bool IsWrong, bool CanMake) Check()
    {
        var draft = Draft;
        NameBox.PlaceholderText = draft.OfferedName;
        var problem = draft.Problem();
        NameBox.Classes.Set("mistaken", problem is not null);
        var makes = Words.With("makes", draft.Target);
        if (kind == InterfaceKind.Panel && !hasSystem)
            makes = $"{makes}. {Words.Of("panelNeedsSystem")}";
        return (problem ?? makes, problem is not null, problem is null);
    }

    protected override string Make() => Draft.Make();
}
