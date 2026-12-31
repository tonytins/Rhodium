using Rhodium.Roundhouse.Designing;

namespace Rhodium.Tests.Designing;

/// <summary>The whole palette, at every element of every interface. It's by itself since it's slow, and classes run side by side.</summary>
public sealed class AddingTests
{
    public static TheoryData<string> Interfaces { get; } = [.. Repository.FindInterfaces()];

    [Theory]
    [MemberData(nameof(Interfaces))]
    public void Anything_added_anywhere_is_read_or_refused_and_undone(string path)
    {
        var count = Repository.OpenBuiltIn(path).Reading!.Xml.Children.Count;
        Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = 4 }, () => Repository.OpenBuiltIn(path), (element, _, open) =>
        {
            var text = open.File.Text;
            foreach (var item in PaletteItem.Controls.Concat(PaletteItem.Layout))
            {
                var edit = InterfaceEdit.Add(open.Reading!, element, item);
                Assert.Equal(edit.Refusal is null, open.Make(edit));
                if (edit.Refusal is null)
                {
                    Assert.Null(open.Mistake);
                    Assert.Equal(item.Element, open.Reading!.Xml.Children[open.Chosen!.Value].Name);
                    open.File.Undo();
                }

                Assert.Equal(text, open.File.Text);
            }

            return open;
        }, _ => { });
    }
}
