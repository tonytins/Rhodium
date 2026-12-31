using Avalonia;
using Avalonia.Controls;
using Rhodium.Roundhouse.Documents;
using Rhodium.Roundhouse.Interfaces;
using Rhodium.Roundhouse.Projects;

namespace Rhodium.Roundhouse.Panes;

/// <summary>
/// Where the panes are, and which of them a file has. An interface has them all. Code and other text have the middle and the right to themselves,
/// and an <c>Info.xml</c> has its form over its text. Each keeps the height it was given.
/// </summary>
internal sealed class EditorLayout
{
    private const double DesignerWidth = 272;

    private readonly FilesPane files;
    private readonly Border outline;
    private readonly CanvasPane canvas;
    private readonly InfoPane info;
    private readonly DesignerPane designer;
    private readonly GridSplitter betweenLists = Fill.Splitter(GridResizeDirection.Rows);
    private readonly GridSplitter overText = Fill.Splitter(GridResizeDirection.Rows);
    private readonly Border formLine = Fill.With("Chrome", new Border { Height = 1, BorderThickness = new Thickness(0, 1, 0, 0) });
    private readonly Grid left = new() { RowDefinitions = new RowDefinitions("Auto,Auto,*") };
    private readonly Grid middle = new() { RowDefinitions = new RowDefinitions("*,Auto,*,Auto") };

    private GridLength canvasText = new(250);
    private GridLength formText = new(130);
    private GridLength filesHeight = GridLength.Auto;
    private Kind kind = Kind.Text;

    public EditorLayout(FilesPane files, OutlinePane outline, CanvasPane canvas, InfoPane info, TextPane text, DesignerPane designer, ResultsPane results)
    {
        (this.files, this.canvas, this.info, this.designer) = (files, canvas, info, designer);
        this.outline = Fill.With("Sidebar", new Border { Child = outline });
        Grid.SetRow(this.outline, 2);
        Grid.SetRow(betweenLists, 1);
        left.Children.AddRange([files, this.outline, betweenLists]);

        // Until someone drags it, the files take the room they need, up to half.
        left.SizeChanged += (_, _) => LimitFiles();
        betweenLists.DragStarted += (_, _) =>
        {
            filesHeight = new GridLength(files.Bounds.Height);
            left.RowDefinitions[0].Height = filesHeight;
            LimitFiles();
        };

        Grid.SetRow(canvas.Strip, 1);
        Grid.SetRow(formLine, 1);
        Grid.SetRow(overText, 1);
        Grid.SetRow(text, 2);
        Grid.SetRow(results, 3);
        var form = Fill.With("Chrome", new Border { Child = info });
        middle.Children.AddRange([canvas.Room, form, canvas.Strip, formLine, text, results, overText]);

        var side = Fill.With("Sidebar", new Border { BorderThickness = new Thickness(0, 0, 1, 0), Child = left });
        All = new Grid { ColumnDefinitions = new ColumnDefinitions("208,*,Auto") };
        All.ColumnDefinitions[0].MinWidth = 140;
        All.ColumnDefinitions[1].MinWidth = 460;
        designer.Width = DesignerWidth;
        Grid.SetColumn(middle, 1);
        Grid.SetColumn(designer, 2);
        All.Children.AddRange([side, middle, designer, Fill.Splitter(GridResizeDirection.Columns)]);
    }

    private enum Kind
    {
        Text,
        Interface,
        Info,
    }

    public Grid All { get; }

    /// <summary>Shows the panes this file has.</summary>
    /// <param name="hasFiles">Whether it's in a project, whose files are listed.</param>
    public void Arrange(OpenDocument shown, bool hasFiles)
    {
        Keep();
        kind = shown switch
        {
            OpenInterface => Kind.Interface,
            OpenInfo => Kind.Info,
            _ => Kind.Text,
        };
        canvas.Room.IsVisible = canvas.Strip.IsVisible = designer.IsVisible = kind == Kind.Interface;
        info.IsVisible = ((Control)info.Parent!).IsVisible = formLine.IsVisible = kind == Kind.Info;
        overText.IsVisible = kind != Kind.Text;
        var rows = middle.RowDefinitions;
        (rows[0].Height, rows[0].MinHeight) = kind == Kind.Text ? (new GridLength(0), 0) : (GridLength.Star, 120);
        rows[2].Height = kind switch
        {
            Kind.Interface => canvasText,
            Kind.Info => formText,
            _ => GridLength.Star,
        };
        rows[2].MinHeight = 60;
        ArrangeLists(hasFiles, shown.Outline is not null);
    }

    private void ArrangeLists(bool hasFiles, bool hasOutline)
    {
        files.IsVisible = hasFiles;
        outline.IsVisible = hasOutline;
        betweenLists.IsVisible = hasFiles && hasOutline;
        outline.BorderThickness = new Thickness(0, hasFiles ? 1 : 0, 0, 0);
        left.RowDefinitions[0].Height = !hasFiles ? new GridLength(0) : hasOutline ? filesHeight : GridLength.Star;
        left.RowDefinitions[2].Height = hasOutline ? GridLength.Star : new GridLength(0);
        LimitFiles();
    }

    private void LimitFiles() =>
        left.RowDefinitions[0].MaxHeight = betweenLists.IsVisible && filesHeight.IsAuto ? Math.Max(80, left.Bounds.Height / 2) : double.PositiveInfinity;

    // What someone dragged stays as they left it.
    private void Keep()
    {
        var text = middle.RowDefinitions[2].Height;
        if (kind == Kind.Interface)
            canvasText = text;
        else if (kind == Kind.Info)
            formText = text;
        if (betweenLists.IsVisible)
            filesHeight = left.RowDefinitions[0].Height;
    }
}
