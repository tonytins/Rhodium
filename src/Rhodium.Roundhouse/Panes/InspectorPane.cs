using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Rhodium.Interface.Xml;
using Rhodium.Roundhouse.Designing;
using Rhodium.Roundhouse.Interfaces;
using Rhodium.Roundhouse.Look;

namespace Rhodium.Roundhouse.Panes;

/// <summary>What's chosen, and everything about it that can be changed. It changes nothing itself: it asks, and shows what comes of it.</summary>
public sealed class InspectorPane : ScrollViewer
{
    private readonly StrongText title = new() { FontSize = 17 };
    private readonly TextBlock where = new() { Margin = new Thickness(0, 2, 0, 0) };
    private readonly Grid form = new() { ColumnDefinitions = new ColumnDefinitions("72,10,*"), RowSpacing = 6 };
    private readonly List<FieldRow> rows = [];
    private PlaceRows? place;
    private Button? earlier;
    private Button? later;

    // What the form was made for. Until it changes, the same fields are filled in again, so nothing loses the keyboard.
    private (int Element, string Name, string Fields, bool HasPlace, bool IsAcross, bool CanMove)? madeFor;

    public InspectorPane()
    {
        Delete = Keys.Make(Words.Of("delete"), () => Deleted?.Invoke());
        Delete.VerticalAlignment = VerticalAlignment.Top;
        ToolTip.SetShowOnDisabled(Delete, true);
        where.Classes.Add("header");
        DockPanel.SetDock(Delete, Dock.Right);
        DockPanel header = new() { Margin = new Thickness(0, 0, 0, 8), MinHeight = 27, Children = { Delete, new StackPanel { Children = { title, where } } } };
        Content = new StackPanel { Margin = new Thickness(14, 10, 14, 12), Children = { header, form } };
        HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled;
        Focusable = false;
        Show(null, null, null);
    }

    /// <summary>Someone wants an attribute to be this, or left out. It answers whether it was made so.</summary>
    public event Func<string, string?, bool>? Asked;

    /// <summary>Someone chose what holds it across, or down when it's <see langword="false"/>. It answers whether it was made so.</summary>
    public event Func<bool, Hold, bool>? Held;

    /// <summary>Someone wants it one place later, or earlier when it's -1.</summary>
    public event Action<int>? Moved;

    public event Action? Deleted;

    public Button Delete { get; }

    internal string Heading => title.Text ?? "";

    internal string Where => where.Text ?? "";

    internal IReadOnlyList<Button> MoveKeys => earlier is null ? [] : [earlier, later!];

    /// <summary>Shows an element.</summary>
    /// <param name="canvas">Where it came out, or <see langword="null"/> when nothing can be drawn.</param>
    public void Show(InterfaceReading? reading, int? chosen, InterfaceCanvas? canvas)
    {
        if (reading is null || chosen is not { } element)
        {
            (title.Text, where.Text, where.IsVisible, Delete.IsVisible, madeFor) = (Words.Of("nothingChosen"), "", false, false, null);
            Clear();
            return;
        }

        var source = reading.Xml.Children[element];
        var fields = ElementFields.For(reading, element, canvas?.HeightOf(element));
        var holder = source.Parent >= 0 ? reading.Xml.Children[source.Parent] : null;
        var beside = reading.Xml.ChildrenOf(source.Parent);
        var at = Array.IndexOf(beside, element);
        var measures = canvas?.MeasuresOf(element);
        var isAcross = holder?.Name is "HStack" or "Toolbar";
        var canMove = holder is not null && !reading.HasPlace(element) && beside.Length > 1;

        var needed = (element, source.Name, string.Join(' ', fields.Select(field => $"{field.Attribute}:{field.Kind}")), measures is not null, isAcross, canMove);
        if (madeFor != needed)
        {
            Make(fields, measures is not null, isAcross, canMove);
            madeFor = needed;
        }

        title.Text = Words.ForElement(source.Name);
        where.IsVisible = holder is not null && !reading.HasPlace(element);
        where.Text = where.IsVisible ? Words.With("place", $"{at + 1}", $"{beside.Length}", Words.ForElement(holder!.Name).ToLowerInvariant()) : "";
        Delete.IsVisible = element != reading.KindElement;
        foreach (var (row, field) in rows.Zip(fields))
            row.Show(field);
        if (measures is { } measured)
            place!.Show(source, measured);
        if (canMove)
            (earlier!.IsEnabled, later!.IsEnabled) = (at > 0, at < beside.Length - 1);
    }

    /// <summary>Asks for what's been typed and not taken yet.</summary>
    public void Finish()
    {
        foreach (var row in Typed)
            row.Finish();
    }

    /// <summary>Puts back a field someone is typing in.</summary>
    /// <returns>Whether there was one.</returns>
    public bool PutBack() => Typed.Count(row => row.PutBack()) > 0;

    internal Control ControlFor(string attribute) => rows.Concat(place?.Rows ?? []).Single(row => row.Attribute == attribute).Control;

    internal ChoiceKeys HoldKeys(bool across) => across ? place!.Across : place!.Down;

    private List<FieldRow> Typed => [.. rows, .. place?.Rows ?? []];

    private void Clear()
    {
        rows.Clear();
        form.Children.Clear();
        form.RowDefinitions.Clear();
        (place, earlier, later) = (null, null, null);
    }

    private void Make(IReadOnlyList<ElementField> fields, bool hasPlace, bool isAcross, bool canMove)
    {
        var focused = Typed.Find(row => row.Control.IsKeyboardFocusWithin)?.Attribute;
        Clear();
        var hasLine = false;
        foreach (var field in fields)
        {
            var row = FieldRow.For(field);
            row.Asked += OnAsked;
            rows.Add(row);
            if (field.IsSize && !hasLine && rows.Count > 1)
            {
                AddLine();
                hasLine = true;
            }

            AddRow(field.Kind == FieldKind.Flag ? null : Words.ForField(field.Attribute), row.Control);
        }

        if (hasPlace)
            MakePlace();
        if (canMove)
            MakeMoves(isAcross);
        if (focused is not null)
            Typed.Find(row => row.Attribute == focused)?.Control.Focus();
    }

    private void MakePlace()
    {
        if (rows.Count > 0)
            AddLine();
        place = new PlaceRows((across, hold) => Held?.Invoke(across, hold) ?? false);
        foreach (var row in place.Rows)
            row.Asked += OnAsked;
        AddRow(Words.Of("across"), place.Across.Row);
        AddPair("x", "right");
        AddRow(Words.Of("downEdges"), place.Down.Row);
        AddPair("y", "bottom");
        AddPair("width", "height");
    }

    private void MakeMoves(bool isAcross)
    {
        AddLine();
        earlier = Keys.Make(isAcross ? Words.Of("left") : Words.Of("up"), () => Moved?.Invoke(-1));
        later = Keys.Make(isAcross ? Words.Of("right") : Words.Of("down"), () => Moved?.Invoke(1));
        AddRow(Words.Of("move"), Keys.Join(earlier, later));
    }

    private bool OnAsked(string attribute, string? value) => Asked?.Invoke(attribute, value) ?? false;

    private void AddPair(string first, string second)
    {
        var (one, other) = (place!.Row(first), place.Row(second));
        TextBlock label = Label(Words.ForField(second));
        label.Margin = new Thickness(0, 5, 8, 0);
        Grid.SetColumn(label, 1);
        Grid.SetColumn(other.Control, 2);
        AddRow(Words.ForField(first), new Grid { ColumnDefinitions = new ColumnDefinitions("*,60,*"), Children = { one.Control, label, other.Control } });
    }

    private void AddRow(string? name, Control control)
    {
        form.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        var row = form.RowDefinitions.Count - 1;
        if (name is not null)
        {
            var label = Label(name);
            Grid.SetRow(label, row);
            form.Children.Add(label);
        }

        Grid.SetRow(control, row);
        Grid.SetColumn(control, 2);
        form.Children.Add(control);
    }

    private void AddLine()
    {
        form.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
        Border line = new() { Height = 1, Margin = new Thickness(0, 3), [!Border.BackgroundProperty] = new DynamicResourceExtension("Line") };
        Grid.SetRow(line, form.RowDefinitions.Count - 1);
        Grid.SetColumnSpan(line, 3);
        form.Children.Add(line);
    }

    // Level with a field of one line, however many this one has.
    private static TextBlock Label(string words)
    {
        TextBlock label = new() { Text = words, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 5, 0, 0) };
        label.Classes.Add("name");
        return label;
    }

    /// <summary>Which edges hold an element, and how far it is from each.</summary>
    private sealed class PlaceRows
    {
        private readonly TypedRow[] rows = [.. new[] { "x", "right", "y", "bottom", "width", "height" }.Select(attribute => new TypedRow(attribute))];
        private FlatXmlElement? element;

        public PlaceRows(Func<bool, Hold, bool> hold)
        {
            Across = new ChoiceKeys(chosen => Choose(true, (Hold)chosen), Words.Of("left"), Words.Of("both"), Words.Of("right"));
            Down = new ChoiceKeys(chosen => Choose(false, (Hold)chosen), Words.Of("top"), Words.Of("both"), Words.Of("bottom"));
            ToolTip.SetShowOnDisabled(Down.Buttons[1], true);

            // A button is chosen as it's pressed, so one that was refused is put back.
            void Choose(bool across, Hold to)
            {
                if (!hold(across, to))
                    ShowHolds();
            }
        }

        public ChoiceKeys Across { get; }

        public ChoiceKeys Down { get; }

        public IReadOnlyList<FieldRow> Rows => rows;

        public TypedRow Row(string attribute) => rows.Single(row => row.Attribute == attribute);

        public void Show(FlatXmlElement source, ElementPlace place)
        {
            element = source;
            ShowHolds();
            var isStack = source.Name is "VStack" or "HStack" or "Box" or "Form";
            Down.Buttons[1].IsEnabled = !isStack;
            ToolTip.SetTip(Down.Buttons[1], isStack ? Words.Of("stackHeight") : null);
            foreach (var row in rows)
            {
                // Two of the three decide the last, which is shown and can't be typed in. A height can be left to it.
                var isDecided = row.Attribute == "height" ? isStack || ElementPlace.Down(source) == Hold.Both : source[row.Attribute] is null;
                var value = source[row.Attribute] ?? (isDecided ? $"{place[row.Attribute]}" : "");
                row.Show(value, $"{place[row.Attribute]}", isDecided);
            }
        }

        private void ShowHolds() => (Across.Chosen, Down.Chosen) = ((int)ElementPlace.Across(element!), (int)ElementPlace.Down(element!));
    }
}
