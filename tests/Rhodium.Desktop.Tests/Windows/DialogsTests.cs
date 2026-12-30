using Rhodium.Desktop.Editing;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Menus;
using Rhodium.Desktop.Windows;
using Rhodium.Interface.Documents;

namespace Rhodium.Tests.Windows;

public sealed class DialogsTests
{
    private readonly WindowManager windows = new();
    private readonly List<string> log = [];
    private readonly Dialogs dialogs;

    public DialogsTests() => dialogs = TestDialogs.For(windows, log.Add);

    private static Rect Area(DesktopWindow window, string name) => window.View.AreaOf(window.View.Document.Find(name)!);

    [Fact]
    public void ButtonsAreAtTheBottomRightUnderTheWords()
    {
        var alert = dialogs.ShowAlert(null, "Heading", "Some words", ["No", "A longer label"], 0);

        var last = Area(alert, "button1");
        Assert.Equal((340 - 16, alert.View.Height - 16), (last.Right, last.Bottom));
        Assert.Equal(76, Area(alert, "button0").Width);
        Assert.True(last.Width > 76);
        Assert.Equal(last.Y - 14, Area(alert, "words").Bottom);
    }

    [Fact]
    public void HoweverMuchItSaysItFitsOnTheScreen()
    {
        var alert = dialogs.ShowAlert(null, new string('W', 5000), string.Concat(Enumerable.Repeat("words\n", 50_000)),
            [new string('A', 500), new string('B', 500), "<&\">"], 0);

        Assert.InRange(alert.View.Height, 100, 500);
        Assert.All(["button0", "button1", "button2"], name => Assert.InRange(Area(alert, name).Right, 16, 324));
        Assert.EndsWith("…", alert.View.TextOf((LabelledElement)alert.View.Document.Find("message")!), StringComparison.Ordinal);
    }

    [Fact]
    public void AboutOpensOnceAndAgainAfterItsClosed()
    {
        dialogs.ShowAboutSystem();
        dialogs.ShowAboutSystem();
        var about = Assert.Single(windows.Windows);

        about.Reported!(new ViewEvent("button0", ViewEventKind.Pressed));
        Assert.Empty(windows.Windows);
        dialogs.ShowAboutSystem();
        Assert.Single(windows.Windows);
    }

    [Fact]
    public void TheSystemHasAllItsWords()
    {
        DesktopApp app = new("Any") { Version = "1", Description = "Words", Quit = () => { } };
        OpenWithEveryMenu(app);
        dialogs.ShowAbout(app);
        dialogs.ShowAboutSystem();
        foreach (var window in windows.Windows)
        {
            StandardMenus.InBar(window, windows, dialogs, new Clipboard());
            StandardMenus.InWindow(window, windows, dialogs, new Clipboard());
        }

        SystemMenu system = new(() => { }, ("Files", () => { }), _ => { }, () => { });
        StandardMenus.ForSystem(system, dialogs);
        StandardMenus.ForSystem(system with { Apps = () => [.. Enumerable.Repeat(new ListedApp("Any", null, () => { }), 50)] }, dialogs).Listed!();
        foreach (var key in (string[])["appCrashed", "appCrashedWhy", "appNotOpened", "appNotOpenedWhy"])
            _ = dialogs.Text[key];

        Assert.Empty(log);
        Assert.Equal("101:gone", dialogs.Text["gone"]);
        _ = dialogs.Text["gone"];
        Assert.Single(log);
    }

    private void OpenWithEveryMenu(DesktopApp app) => windows.Open(new DesktopWindow("Any", new(InterfaceReader.Parse("""
        <Interface><Window width="9" height="9"/><Menu role="file"><MenuItem name="a" title="A"/></Menu><Menu role="edit"><MenuItem name="b" title="B"/></Menu>
        <Menu role="view"><MenuItem name="c" title="C"/></Menu><Menu role="help"><MenuItem name="d" title="D"/></Menu></Interface>
        """), new FakeTypeface())) { App = app });
}
