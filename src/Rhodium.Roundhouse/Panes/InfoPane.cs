using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Rhodium.Bundles;
using Rhodium.Roundhouse.Designing;
using Rhodium.Roundhouse.Look;
using Rhodium.Roundhouse.Projects;
using Rhodium.Scripting;

namespace Rhodium.Roundhouse.Panes;

/// <summary>What an app is, as a form over its <c>Info.xml</c>. It changes nothing itself: it asks, and shows what the text says afterwards.</summary>
public sealed class InfoPane : ScrollViewer
{
    private readonly AppIcon icon = new(44);
    private readonly StrongText name = new() { FontSize = 17, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock description = new() { TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly FormGrid form = new(92);
    private readonly List<TypedRow> typed = [];
    private readonly ChoiceRow icons = new("icon", Words.Of("icon"));
    private readonly ChoiceRow scripts = new("main", Words.Of("startsWith"));
    private readonly List<(ScriptScopes Scope, FlagRow Row)> needs = [];
    private readonly List<FlagRow> flags = [];

    public InfoPane()
    {
        AddTyped("name", Words.Of("name"));
        AddTyped("identifier", Words.Of("identifier"));
        AddTyped("version", Words.Of("appVersion"));
        AddTyped("description", Words.Of("description"));
        AddPopup(Words.Of("icon"), icons);
        AddPopup(Words.Of("startsWith"), scripts);
        form.AddLine();
        AddNeed(Words.Of("canUse"), ScriptScopes.Files, Words.Of("files"), Words.Of("filesNeed"));
        AddNeed(null, ScriptScopes.Network, Words.Of("network"), Words.Of("networkNeed"));
        AddNeed(null, ScriptScopes.Shell, Words.Of("shell"), Words.Of("shellNeed"));
        AddNeed(null, ScriptScopes.System, Words.Of("system"), Words.Of("systemNeed"));
        form.AddLine();
        AddFlag(Words.Of("canBe"), "desktop", Words.Of("canBeDesktop"));
        AddFlag(null, "panel", Words.Of("canBePanel"));

        description.Classes.Add("detail");
        description[!TextBlock.ForegroundProperty] = new DynamicResourceExtension("SecondaryInk");
        DockPanel.SetDock(icon, Dock.Left);
        DockPanel header = new()
        {
            Margin = new Thickness(40, 0, 0, 12),
            Children = { icon, new StackPanel { Margin = new Thickness(18, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Children = { name, description } } },
        };
        AutomationProperties.SetName(this, Words.Of("appInfo"));
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        Focusable = false;
        Content = new StackPanel { MaxWidth = 520, Margin = new Thickness(20, 20, 20, 16), Children = { header, form } };
    }

    /// <summary>Someone wants something changed. It answers whether it was.</summary>
    public event Func<Func<OpenInfo, string?>, bool>? Asked;

    internal string Heading => name.Text ?? "";

    private IEnumerable<FieldRow> Rows => [.. typed, icons, scripts, .. needs.Select(need => need.Row), .. flags];

    /// <summary>Shows what the text says, or said the last time it could be read.</summary>
    public void Show(OpenInfo open, OpenProject project)
    {
        ArgumentNullException.ThrowIfNull(open);
        ArgumentNullException.ThrowIfNull(project);
        IsEnabled = !open.IsUnreadable;
        if (open.Info is not { } info)
            return;
        name.Text = info["name"] ?? "";
        description.Text = info["description"] ?? "";
        description.IsVisible = description.Text.Length > 0;
        icon.Show(info["icon"] is { } picture ? Path.Combine(project.Project!.Root, OpenInfo.FileOf(picture)) is var file && File.Exists(file) ? file : null : null, name.Text);

        foreach (var row in typed)
            row.Show(info[row.Attribute] ?? "", null, isDecided: false);
        icons.Show([new FieldChoice(null, Words.Of("leftOut")), .. Choices(project, "App/Resources/", ".png")], info["icon"]);

        // The usual isn't written.
        scripts.Show([.. Choices(project, "App/Lua/", ".lua").Select(choice => choice.Value == Bundle.DefaultMain ? choice with { Value = null } : choice)], info["main"] == Bundle.DefaultMain ? null : info["main"]);
        foreach (var (scope, row) in needs)
            row.Show(open.Needs.Contains(ScriptScopeNames.Name(scope), StringComparer.OrdinalIgnoreCase), "false");
        foreach (var row in flags)
            row.Show(info[row.Attribute] == "true", "false");
        foreach (var row in Rows)
            row.Control.Classes.Set("mistaken", row.Attribute == open.MistakenAttribute);
    }

    /// <summary>Asks for what's been typed and not taken yet.</summary>
    public void Finish()
    {
        foreach (var row in typed)
            row.Finish();
    }

    /// <summary>Puts back a field someone is typing in.</summary>
    /// <returns>Whether there was one.</returns>
    public bool PutBack() => typed.Count(row => row.PutBack()) > 0;

    internal Control ControlFor(string attribute) => Rows.Single(row => row.Attribute == attribute).Control;

    private static IEnumerable<FieldChoice> Choices(OpenProject project, string folder, string extension) => project.Files
        .Where(file => file.Path.StartsWith(folder, StringComparison.Ordinal) && file.Name.EndsWith(extension, StringComparison.OrdinalIgnoreCase))
        .Select(file => new FieldChoice(OpenInfo.PathOf(file), file.Path[folder.Length..]));

    private bool Ask(Func<OpenInfo, string?> change) => Asked?.Invoke(change) ?? false;

    private void AddTyped(string attribute, string words)
    {
        TypedRow row = new(attribute, words);
        row.Asked += (_, value) => Ask(info => info.Set(attribute, value));
        typed.Add(row);
        form.AddRow(words, row.Control);
    }

    private void AddPopup(string words, ChoiceRow row)
    {
        row.Asked += (attribute, value) => Ask(info => info.Set(attribute, value));
        (row.Popup.Button.HorizontalAlignment, row.Popup.Button.Width) = (HorizontalAlignment.Left, 200);
        form.AddRow(words, row.Control);
    }

    private void AddNeed(string? heading, ScriptScopes scope, string words, string reaches)
    {
        FlagRow row = new(ScriptScopeNames.Name(scope), words);
        row.Asked += (_, value) => Ask(info => info.SetNeed(scope, value == "true"));
        needs.Add((scope, row));
        TextBlock detail = new() { Text = reaches, VerticalAlignment = VerticalAlignment.Center, [!TextBlock.ForegroundProperty] = new DynamicResourceExtension("SecondaryInk") };
        AutomationProperties.SetHelpText(row.Control, reaches);
        Grid.SetColumn(detail, 1);
        form.AddRow(heading, new Grid { ColumnDefinitions = new ColumnDefinitions("134,*"), Children = { row.Control, detail } });
    }

    private void AddFlag(string? heading, string attribute, string words)
    {
        FlagRow row = new(attribute, words);
        row.Asked += (_, value) => Ask(info => info.Set(attribute, value));
        flags.Add(row);
        form.AddRow(heading, row.Control);
    }
}
