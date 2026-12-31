using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Threading;
using AvaloniaEdit;
using AvaloniaEdit.Document;
using AvaloniaEdit.Editing;
using AvaloniaEdit.Rendering;
using Rhodium.Roundhouse.Files;
using Rhodium.Roundhouse.Documents;
using Rhodium.Roundhouse.Interfaces;
using Rhodium.Roundhouse.Look;

namespace Rhodium.Roundhouse.Panes;

/// <summary>What a marked stretch of lines is.</summary>
public enum LineMark
{
    /// <summary>The start of the chosen element.</summary>
    Chosen,

    /// <summary>Where the mistake is.</summary>
    Mistake,
}

/// <summary>
/// The interface's text, to type in. Undo isn't its own: the open file keeps that, so what's done on any pane is undone in order.
/// </summary>
public sealed class TextPane : Border
{
    /// <summary>The letters code is shown in.</summary>
    internal static readonly FontFamily Face = new("avares://Roundhouse/Fonts#Fira Code");

    private readonly Colours colours;
    private readonly MarkedLines marked;
    private readonly Numbers numbers;
    private readonly HashSet<int> flagged = [];
    private bool isFollowing;

    public TextPane()
    {
        Editor = new TextEditor
        {
            FontFamily = Face,
            FontSize = 12,
            ShowLineNumbers = true,
            Padding = new Thickness(0, 6),
            Options =
            {
                EnableHyperlinks = false,
                EnableEmailHyperlinks = false,
                AllowScrollBelowDocument = false,
                IndentationSize = 2,
                ConvertTabsToSpaces = true,
            },
        };
        AutomationProperties.SetName(Editor, Words.Of("text"));
        AutomationProperties.SetName(Editor.TextArea, Words.Of("text"));
        Editor.Document.UndoStack.SizeLimit = 0;
        Editor.TextArea.FocusAdorner = new FuncTemplate<Control>(() => new Border
        {
            BorderThickness = new Thickness(2),
            [!BorderBrushProperty] = new DynamicResourceExtension("AccentLine"),
        });
        Editor.TextArea.SelectionCornerRadius = 0;
        Editor.TextArea.SelectionForeground = null;
        Editor.TextArea.SelectionBorder = null;

        marked = new MarkedLines(this);
        colours = new Colours(this);
        // The numbers, and not the dots beside them.
        var margins = Editor.TextArea.LeftMargins;
        margins.Remove(margins.First(margin => DottedLineMargin.IsDottedLineMargin(margin)));
        margins[margins.IndexOf(margins.OfType<LineNumberMargin>().Single())] = numbers = new Numbers(this) { Margin = new Thickness(12, 0) };
        Editor.TextArea.TextView.BackgroundRenderers.Add(marked);
        Editor.TextArea.TextView.LineTransformers.Add(colours);
        Child = Editor;
        ActualThemeVariantChanged += (_, _) => Dress();
        AttachedToVisualTree += (_, _) => Dress();

        Editor.TextChanged += (_, _) =>
        {
            if (!isFollowing)
                Typed?.Invoke(Editor.Text, Editor.CaretOffset);
        };
        Editor.TextArea.Caret.PositionChanged += (_, _) =>
        {
            if (!isFollowing)
                CaretMoved?.Invoke(Editor.CaretOffset);
        };
    }

    public TextEditor Editor { get; }

    /// <summary>Someone typed. It has the whole text as it is now, and where they are in it.</summary>
    public event Action<string, int>? Typed;

    /// <summary>Someone moved the caret, or typed.</summary>
    public event Action<int>? CaretMoved;

    /// <summary>The marked lines, the first and the last, and what they are.</summary>
    public (int First, int Last, LineMark Kind)? Marked { get; private set; }

    /// <summary>The lines where something failed.</summary>
    public IReadOnlySet<int> Flagged => flagged;

    /// <summary>Shows another file's text.</summary>
    /// <param name="caret">Where to start.</param>
    public void Load(string text, int caret) => Follow(() =>
    {
        colours.Pieces.Clear();
        Marked = null;
        flagged.Clear();
        Editor.Text = text;
        Editor.ScrollToHome();
        Editor.CaretOffset = caret;
        ScrollToCaret();
    });

    /// <summary>Makes an edit that was made somewhere else, such as an undo.</summary>
    public void Apply(TextEdit edit) => Follow(() =>
    {
        Editor.Document.Replace(edit.Start, edit.Removed.Length, edit.Inserted);
        Editor.CaretOffset = edit.Start + edit.Inserted.Length;
        Editor.TextArea.ClearSelection();
        ScrollToCaret();
    });

    /// <summary>Colours the text. Until the next time, the colours stay with the words they were for.</summary>
    public void Colour(IEnumerable<TextPiece> pieces)
    {
        colours.Pieces.Clear();
        foreach (var piece in pieces)
            colours.Pieces.Add(new ColouredPiece(piece));
        Editor.TextArea.TextView.Redraw();
    }

    /// <summary>Marks lines, counting from 1, or none.</summary>
    public void Mark((int First, int Last, LineMark Kind)? lines)
    {
        if (Marked == lines)
            return;
        Marked = lines;
        Editor.TextArea.TextView.Redraw();
    }

    /// <summary>Marks the lines where something failed, counting from 1, or none.</summary>
    public void Flag(IEnumerable<int> lines)
    {
        var now = lines.ToHashSet();
        if (flagged.SetEquals(now))
            return;
        flagged.Clear();
        flagged.UnionWith(now);
        Editor.TextArea.TextView.Redraw();
        numbers.InvalidateVisual();
    }

    /// <summary>Puts the caret somewhere and scrolls there, for something chosen on another pane.</summary>
    public void GoTo(int offset) => Follow(() =>
    {
        Editor.TextArea.ClearSelection();
        Editor.CaretOffset = Math.Clamp(offset, 0, Editor.Document.TextLength);
        ScrollToCaret();
    });

    // A text that was only just shown has no height yet, so it's scrolled again once it has.
    private void ScrollToCaret()
    {
        Editor.ScrollToLine(Editor.TextArea.Caret.Line);
        Dispatcher.UIThread.Post(() => Editor.ScrollToLine(Editor.TextArea.Caret.Line), DispatcherPriority.Loaded);
    }

    private void Follow(Action change)
    {
        isFollowing = true;
        try
        {
            change();
        }
        finally
        {
            isFollowing = false;
        }
    }

    // The colours are the application's, so there are none until it's in a window.
    private void Dress()
    {
        if (TopLevel.GetTopLevel(this) is null)
            return;
        Background = Skin.Brush(this, "Pane");
        Editor.Background = Brushes.Transparent;
        Editor.Foreground = Skin.Brush(this, "Ink");
        Editor.LineNumbersForeground = Skin.Brush(this, "QuietInk");
        Editor.TextArea.SelectionBrush = Skin.Brush(this, "TextSelection");
        Editor.TextArea.CaretBrush = Skin.Brush(this, "Ink");
        Editor.TextArea.TextView.Redraw();
    }

    private sealed class ColouredPiece : TextSegment
    {
        public ColouredPiece(TextPiece piece)
        {
            Kind = piece.Kind;
            (StartOffset, Length) = (piece.Span.Start, piece.Span.Length);
        }

        public TextPieceKind Kind { get; }
    }

    private sealed class Colours(TextPane pane) : DocumentColorizingTransformer
    {
        /// <summary>The pieces, which move with the text as it's typed in.</summary>
        public TextSegmentCollection<ColouredPiece> Pieces { get; } = new(pane.Editor.Document);

        protected override void ColorizeLine(DocumentLine line)
        {
            KeepApart(line);

            // A marked line goes without, so it reads as one thing.
            if (pane.Marked is { } marked && line.LineNumber >= marked.First && line.LineNumber <= marked.Last)
            {
                if (marked.Kind == LineMark.Mistake)
                    Paint(line.Offset, line.EndOffset, "WarningInk");
                return;
            }

            foreach (var piece in Pieces.FindOverlappingSegments(line))
            {
                var (start, end) = (Math.Max(piece.StartOffset, line.Offset), Math.Min(piece.EndOffset, line.EndOffset));
                Paint(start, end, piece.Kind.ToString());
            }
        }

        // Fira Code draws marks such as <!-- as one arrow, which isn't what was typed. The editor can't be asked not to. Letters of
        // different sizes are never joined, so every second mark is bigger by less than can be seen.
        private void KeepApart(DocumentLine line)
        {
            var text = CurrentContext.GetText(line.Offset, line.Length);
            for (var index = 1; index < text.Count; index += 2)
            {
                if (IsMark(index) && (IsMark(index - 1) || (index + 1 < text.Count && IsMark(index + 1))))
                    ChangeLinePart(line.Offset + index, line.Offset + index + 1, part => part.TextRunProperties.SetFontRenderingEmSize(part.TextRunProperties.FontRenderingEmSize + 0.001));
            }

            bool IsMark(int index) => text.Text![text.Offset + index] is var one && (char.IsPunctuation(one) || char.IsSymbol(one));
        }

        private void Paint(int start, int end, string name)
        {
            if (start < end)
                ChangeLinePart(start, end, part => part.TextRunProperties.SetForegroundBrush(Skin.Brush(pane, name)));
        }
    }

    private sealed class MarkedLines(TextPane pane) : IBackgroundRenderer
    {
        public KnownLayer Layer => KnownLayer.Background;

        public void Draw(TextView textView, DrawingContext drawingContext)
        {
            if (!textView.VisualLinesValid)
                return;
            foreach (var line in textView.VisualLines)
            {
                var number = line.FirstDocumentLine.LineNumber;
                var color = pane.Marked is { } marked && number >= marked.First && number <= marked.Last
                    ? marked.Kind == LineMark.Mistake ? "MistakeLine" : "ChosenLine"
                    : pane.flagged.Contains(number) ? "MistakeLine" : null;
                if (color is not null)
                    drawingContext.FillRectangle(Skin.Brush(pane, color), new Rect(0, line.VisualTop - textView.VerticalOffset, textView.Bounds.Width, line.Height));
            }
        }
    }

    /// <summary>The line numbers. One where something failed has the warning colour.</summary>
    private sealed class Numbers(TextPane pane) : LineNumberMargin
    {
        public override void Render(DrawingContext drawingContext)
        {
            if (TextView is not { VisualLinesValid: true } view)
                return;
            foreach (var line in view.VisualLines)
            {
                var number = line.FirstDocumentLine.LineNumber;
                var isFlagged = pane.flagged.Contains(number);
                FormattedText words = new($"{number}", CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface(Typeface.FontFamily, weight: isFlagged ? FontWeight.Bold : FontWeight.Normal), EmSize,
                    isFlagged ? Skin.Brush(pane, "WarningInk") : pane.Editor.LineNumbersForeground);
                var top = line.GetTextLineVisualYPosition(line.TextLines[0], VisualYPosition.TextTop);
                drawingContext.DrawText(words, new Point(Bounds.Width - words.Width, top - view.VerticalOffset));
            }
        }
    }
}
