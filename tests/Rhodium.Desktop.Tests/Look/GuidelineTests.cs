using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Menus;
using Rhodium.Desktop.Notifications;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Views.Controls;
using Rhodium.Desktop.Windows;
using Rhodium.Interface;
using Rhodium.Interface.Documents;

namespace Rhodium.Tests.Look;

/// <summary>Holds the numbers in docs/hig to the code, and its component pages to one shape.</summary>
public sealed partial class GuidelineTests
{
    private const BindingFlags Any = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private static readonly string Root = FindRoot();

    // Every part a table gives a size for, on any page, and where the code has it.
    private static readonly Dictionary<string, int> Sizes = new()
    {
        ["Button"] = DesktopLook.ButtonHeight,
        ["Popup"] = DesktopLook.ButtonHeight,
        ["Text field"] = DesktopLook.ButtonHeight,
        ["Button with a symbol"] = InterfaceLayout.SymbolButtonWidth,
        ["Row in a list"] = DesktopLook.RowHeight,
        ["Row in a menu"] = DesktopLook.MenuRowHeight,
        ["Row in a sidebar"] = DesktopLook.SidebarRowHeight,
        ["Separator in a menu"] = OpenMenu.SeparatorHeight,
        ["Tab"] = InterfaceLayout.TabHeight,
        ["Title bar"] = DesktopLook.TitleBarHeight,
        ["Title bar with a toolbar"] = DesktopLook.ToolbarHeight,
        ["Menu bar"] = DesktopLook.MenuBarHeight,
        ["Picture in the menu bar"] = MenuBar.PictureSize,
        ["Window button"] = DesktopLook.WindowButtonSize,
        ["Toolbar symbol"] = Symbols.Size,
        ["Checkbox"] = CheckboxControl.BoxSize,
        ["Row of a checkbox"] = Constant(typeof(CheckboxControl), "Height"),
        ["Slider"] = Constant(typeof(RangeControl), "SliderHeight"),
        ["Slider's knob"] = RangeControl.KnobSize,
        ["Progress bar"] = Constant(typeof(RangeControl), "ProgressHeight"),
        ["Swatch"] = SwatchesControl.Size,
        ["Scroll bar"] = ScrollBar.Width,
        ["Shortest a scroll bar's thumb gets"] = ScrollBar.LeastThumb,
        ["Room at the sides of a field"] = TextControl.Sides,
        ["Icon in a grid"] = DesktopLook.IconSize,
        ["Icon in a list"] = DesktopLook.SmallIconSize,
        ["Icon on the dock"] = ShelfControl.IconSize,
        ["Width of a large picture in a grid"] = DesktopLook.LargeIconWidth,
        ["Height of a large picture in a grid"] = DesktopLook.LargeIconHeight,
        ["Alert"] = Constant(typeof(Dialogs), "Width"),
        ["Room around an alert"] = Constant(typeof(Dialogs), "Margin"),
        ["Narrowest button in an alert"] = Constant(typeof(Dialogs), "LeastButtonWidth"),
        ["Notification"] = CardPainter.Width,
        ["Notification history"] = HistoryDrawer.Width,
        ["Room between things in a stack"] = StackElement.DefaultSpacing,
        ["Room between rows of a form"] = FormElement.DefaultSpacing,
        ["Room between a form's names and controls"] = InterfaceLayout.FormGap,
        ["Room inside a box"] = StackElement.BoxPadding,
        ["Control corners"] = Rounded.ControlCorners.Top,
        ["Readout corners"] = Rounded.ReadoutCorners.Top,
    };

    // The tables' names for colours that the code calls something else.
    private static readonly Dictionary<string, string[]> Renamed = new()
    {
        ["Bar"] = ["TitleBar"],
        ["Neutral selection"] = ["SelectionBehind", "SelectionBehindBottom"],
    };

    private static DesktopLook Rounded => new(new Appearance());

    private static IEnumerable<string> Pages => Directory.GetFiles(Path.Combine(Root, "docs/hig"), "*.md", SearchOption.AllDirectories).Order(StringComparer.Ordinal);

    public static TheoryData<string> Components =>
        [.. Directory.GetFiles(Path.Combine(Root, "docs/hig/components"), "*.md").Select(path => Path.GetFileName(path)!).Order(StringComparer.Ordinal)];

    [Fact]
    public void EverySizeIsTheCodes()
    {
        HashSet<string> seen = [];
        foreach (var page in Pages)
        {
            foreach (var row in Rows(page, "| Part | Pixels |"))
            {
                Assert.True(Sizes.TryGetValue(row[0], out var size), $"{Path.GetFileName(page)} gives a size for {row[0]}, which this test doesn't know.");
                Assert.True(row[1] == Number(size), $"{Path.GetFileName(page)} says {row[0]} is {row[1]}, and the code {size}.");
                seen.Add(row[0]);
            }
        }

        Assert.Equal(Sizes.Keys.Order(StringComparer.Ordinal), seen.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void EveryColourIsTheCodes()
    {
        var rows = Rows(Page("foundations/colour.md"), "| Colour | Light | Dark |");
        Assert.True(rows.Count > 20);
        foreach (var row in rows)
        {
            Assert.Equal($"{row[0]}: {Colors(Palette.Light, row[0])}", $"{row[0]}: {row[1]}");
            Assert.Equal($"{row[0]}: {Colors(Palette.Dark, row[0])}", $"{row[0]}: {row[2]}");
        }
    }

    [Fact]
    public void EveryFaceIsTheCodes()
    {
        var rows = Rows(Page("foundations/colour.md"), "| Face | Light: top, bottom, edge, text | Dark: top, bottom, edge, text |");
        Assert.Equal(["Standard", "Alternate", "Checked", "Disabled"], rows.Select(row => row[0]));
        foreach (var row in rows)
        {
            Assert.Equal(Hex(Palette.Light, row[0]), row[1]);
            Assert.Equal(Hex(Palette.Dark, row[0]), row[2]);
        }

        static string Hex(Palette palette, string name)
        {
            var face = (Face)Value(palette, name);
            return Join(face.Paint.Top, face.Paint.Bottom, face.Edge, face.Text);
        }
    }

    [Fact]
    public void CornersTextAndContrastAreTheCodes()
    {
        var look = Rounded;
        Assert.Equal(
            [("Dock", look.PanelCorners.Top), ("Window", look.WindowCorners.Top), ("Card", look.CardCorners.Top), ("Menu", look.MenuCorners.Top),
                ("Control", look.ControlCorners.Top), ("Readout", look.ReadoutCorners.Top)],
            Rows(Page("foundations/layout.md"), "| Corners | Pixels |").Select(row => (row[0], int.Parse(row[1], CultureInfo.InvariantCulture))));

        Assert.Equal(
            ((ReadOnlySpan<SizeRole>)[SizeRole.Caption, SizeRole.Body, SizeRole.Title, SizeRole.LargeTitle]).ToArray().Select(role => Number(DesktopLook.Size(role))),
            Rows(Page("foundations/type.md"), "| Size | Pixels | For |").Select(row => row[1]));

        var contrast = Rows(Page("foundations/colour.md"), "| What | At least |").Select(row => row[1]);
        Assert.Equal([$"{Contrast.ForText.ToString(CultureInfo.InvariantCulture)} to 1", $"{Contrast.ForShapes.ToString(CultureInfo.InvariantCulture)} to 1"], contrast);
    }

    [Theory]
    [MemberData(nameof(Components))]
    public void AComponentsPageHasTheSameParts(string page)
    {
        var text = File.ReadAllLines(Page($"components/{page}"));
        Assert.Equal(["When to use it", "Best practices", "States and keyboard", "Sizes and colours"], text.Where(line => line.StartsWith("## ", StringComparison.Ordinal)).Select(line => line[3..]));
        Assert.Contains(text, line => line.StartsWith("![", StringComparison.Ordinal));
        Assert.Contains($"(components/{page})", File.ReadAllText(Page("README.md")), StringComparison.Ordinal);
    }

    [Fact]
    public void EveryLinkGoesSomewhere()
    {
        foreach (var page in Pages)
        {
            foreach (var target in Links().Matches(File.ReadAllText(page)).Select(match => match.Groups[1].Value).Where(target => !target.StartsWith("http", StringComparison.Ordinal)))
            {
                var parts = target.Split('#');
                var path = parts[0].Length == 0 ? page : Path.GetFullPath(Path.Combine(Path.GetDirectoryName(page)!, parts[0]));
                Assert.True(File.Exists(path) || Directory.Exists(path), $"{Path.GetFileName(page)} links to {target}, which isn't there.");
                if (parts.Length > 1)
                    Assert.Contains(parts[1], File.ReadLines(path).Where(line => line.StartsWith('#')).Select(Anchor));
            }
        }

        static string Anchor(string heading) =>
            new([.. heading.TrimStart('#', ' ').ToLowerInvariant().Replace(' ', '-').Where(letter => char.IsLetterOrDigit(letter) || letter == '-')]);
    }

    [GeneratedRegex(@"\]\(([^)]+)\)")]
    private static partial Regex Links();

    private static string Page(string name) => Path.Combine(Root, "docs/hig", name);

    // The rows of every table on a page with this heading, without the marks around what's in them.
    private static List<string[]> Rows(string page, string heading)
    {
        List<string[]> rows = [];
        var isInTable = false;
        foreach (var line in File.ReadLines(page))
        {
            if (line == heading)
                isInTable = true;
            else if (!line.StartsWith('|'))
                isInTable = false;
            else if (isInTable && !line.StartsWith("| ---", StringComparison.Ordinal))
                rows.Add([.. line.Trim('|').Split('|').Select(cell => cell.Replace("`", "", StringComparison.Ordinal).Trim())]);
        }

        return rows;
    }

    private static string Colors(Palette palette, string name)
    {
        var keys = Renamed.GetValueOrDefault(name) ?? [string.Concat(name.Split(' ').Select(word => char.ToUpperInvariant(word[0]) + word[1..]))];
        return Join([.. keys.SelectMany(key => Value(palette, key) is Paint paint ? new[] { paint.Top, paint.Bottom } : [(Color)Value(palette, key)])]);
    }

    private static object Value(Palette palette, string name) =>
        (typeof(Palette).GetProperty(name, Any) ?? throw new InvalidOperationException($"The code has no colour called {name}.")).GetValue(palette)!;

    private static int Constant(Type type, string name) => (int)type.GetField(name, Any)!.GetRawConstantValue()!;

    private static string Join(params Color[] colors) => string.Join(' ', colors.Select(color => $"#{color.Red:X2}{color.Green:X2}{color.Blue:X2}"));

    private static string Number(int value) => value.ToString(CultureInfo.InvariantCulture);

    private static string FindRoot([CallerFilePath] string file = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(file)!, "../../.."));
}
