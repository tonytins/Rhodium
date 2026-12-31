using Rhodium.Interface.Documents;
using Rhodium.Roundhouse.Designing;
using Rhodium.Roundhouse.Interfaces;

namespace Rhodium.Tests.Designing;

/// <summary>Every way every element can be held. It's by itself since it's slow, and classes run side by side.</summary>
public sealed class HoldingTests
{
    public static TheoryData<string> Interfaces { get; } = [.. Repository.FindInterfaces()];

    [Theory]
    [MemberData(nameof(Interfaces))]
    public void Changing_what_holds_an_element_leaves_it_where_it_is(string path)
    {
        var open = Repository.OpenBuiltIn(path);
        for (var element = 0; element < open.Reading!.Xml.Children.Count; element++)
        {
            if (!open.Reading.HasPlace(element))
                continue;
            open.Choose(element);
            if (open.Draw(new CanvasOptions()).Canvas!.MeasuresOf(element) is not { } place)
                throw new InvalidOperationException("What's chosen is always shown.");
            foreach (var hold in (Hold[])[Hold.Both, Hold.Far, Hold.Near, Hold.Far, Hold.Both, Hold.Near])
            {
                Assert.True(open.Make(InterfaceEdit.HoldAcross(open.Reading, element, place, hold)));
                Assert.Equal(hold, ElementPlace.Across(open.Reading.Xml.Children[element]));
                Assert.Equal(place, open.Draw(new CanvasOptions()).Canvas!.MeasuresOf(element));

                // A stack or a form is as tall as what it holds.
                var down = InterfaceEdit.HoldDown(open.Reading, element, place, hold);
                Assert.Equal(open.Make(down), down.Refusal is null);
                Assert.True(down.Refusal is null || (hold == Hold.Both && open.Reading.ShownAs(element) is StackElement or FormElement));
                Assert.Equal(place, open.Draw(new CanvasOptions()).Canvas!.MeasuresOf(element));
            }
        }
    }
}
