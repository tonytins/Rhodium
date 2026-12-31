using Rhodium.Desktop.Drawing;
using Rhodium.Interface.Xml;

namespace Rhodium.Roundhouse.Designing;

/// <summary>Which edges of the room it's in hold an element that has a place of its own.</summary>
public enum Hold
{
    /// <summary>The left, or the top.</summary>
    Near,
    Both,

    /// <summary>The right, or the bottom.</summary>
    Far,
}

/// <summary>Where an element with a place of its own came out, and the room it's measured in, both in the canvas's picture.</summary>
public readonly record struct ElementPlace(Rect Area, Rect Room)
{
    /// <summary>What an attribute such as <c>right</c> comes to, whether or not it's written.</summary>
    public int this[string attribute] => attribute switch
    {
        "x" => Area.X - Room.X,
        "y" => Area.Y - Room.Y,
        "right" => Room.Right - Area.Right,
        "bottom" => Room.Bottom - Area.Bottom,
        "width" => Area.Width,
        "height" => Area.Height,
        _ => throw new ArgumentException($"{attribute} isn't a part of where something is.", nameof(attribute)),
    };

    /// <summary>What holds an element across. The reader has made sure it's two of left, right, and width.</summary>
    public static Hold Across(FlatXmlElement element) => HoldOf(element, "x", "right");

    /// <summary>What holds an element down the page.</summary>
    public static Hold Down(FlatXmlElement element) => HoldOf(element, "y", "bottom");

    private static Hold HoldOf(FlatXmlElement element, string near, string far)
    {
        ArgumentNullException.ThrowIfNull(element);
        return element[near] is null ? Hold.Far : element[far] is null ? Hold.Near : Hold.Both;
    }
}
