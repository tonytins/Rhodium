using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Rhodium.Roundhouse.Look;
using Rhodium.Roundhouse.Panes;

namespace Rhodium.Roundhouse;

/// <summary>
/// Asks whether Rhodium shows the same code, then waits for someone to press Trust there. Not pairing is what Enter and Escape do, since pressing a
/// key without looking would give up what the code is for.
/// </summary>
internal sealed class PairWindow : SmallWindow
{
    private readonly TaskCompletionSource<bool> answer = new();
    private readonly StrongText heading;
    private readonly TextBlock details;
    private readonly string code;

    /// <param name="code">This computer's six digits.</param>
    public PairWindow(string code, WindowParts parts)
        : base(Words.Of("pair"), 340)
    {
        // In two halves, as Rhodium shows it.
        this.code = $"{code[..3]} {code[3..]}";
        heading = new StrongText { Text = Words.With("sameCode", this.code), FontSize = 17, TextWrapping = TextWrapping.Wrap };
        details = new TextBlock { Text = Words.Of("otherCode"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 5, 0, 0) };
        Keep = Keys.Make(Words.Of("dontPair"), Close);
        Pair = Keys.Make(Words.Of("pair"), Agree);
        Assemble(new StackPanel { Children = { heading, details } }, parts, Keep, Pair);
        Opened += (_, _) => Keep.Focus();
    }

    /// <summary>Whether someone said the codes are the same.</summary>
    public Task<bool> Answer => answer.Task;

    /// <summary>The button that leaves things as they are.</summary>
    public Button Keep { get; }

    public Button Pair { get; }

    internal string Says => $"{heading.Text} {details.Text}";

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        answer.TrySetResult(false);
    }

    private void Agree()
    {
        heading.Text = Words.Of("waitingForTrust");
        details.Text = Words.With("thisCode", code);
        Keys.Say(Keep, Words.Of("cancel"));
        Pair.IsVisible = false;
        Keep.Focus();
        answer.TrySetResult(true);
    }
}
