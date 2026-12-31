using Rhodium.Bundles;
using Rhodium.Desktop;
using Rhodium.Desktop.Apps;
using Rhodium.Desktop.Editing;
using Rhodium.Desktop.Lock;
using Rhodium.Desktop.Look;
using Rhodium.Desktop.Vdb;
using Rhodium.Desktop.Views;
using Rhodium.Desktop.Windows;
using Rhodium.Processes;
using Rhodium.Scripting;
using Rhodium.Shell;
using Rhodium.Vdb;

namespace Rhodium.Tests.Vdb;

/// <summary>What the desktop shows of vdb, and what a computer that's connected can do with apps.</summary>
public sealed class VdbDesktopTests : IDisposable
{
    private readonly string root = Path.Combine(Path.GetTempPath(), $"rhodium-vdb-{Guid.NewGuid():N}");
    private readonly SystemPaths paths;
    private readonly HeldOutput held = new();
    private readonly WindowManager windows = new();
    private readonly VdbAccess access = new(bytes => bytes.Fill(7));
    private readonly AppManager apps;
    private readonly DesktopSession session;
    private readonly VdbQuestion question;
    private readonly VdbApps host;
    private readonly ScreenLock screenLock = new();

    public VdbDesktopTests()
    {
        paths = new SystemPaths(root);
        Directory.CreateDirectory(paths.Apps);
        Directory.CreateDirectory(paths.UserApps);
        var dialogs = TestDialogs.For(windows, problem => Assert.Fail(problem));
        AppWindows appWindows = new(windows, dialogs, held, _ => { });
        apps = new AppManager(paths.Apps, new RuntimeCommands(_ => false), new Supervisor(() => TimeSpan.Zero),
            userAppsDirectory: paths.UserApps, addToApp: appWindows.AddTo);
        appWindows.Opener = apps;
        session = new DesktopSession(1000, 800, windows, new DesktopLook(new Appearance()), dialogs, new Clipboard(), vdb: access);
        question = new VdbQuestion(access, windows, dialogs);
        host = new VdbApps(paths, appWindows, held, screenLock);
    }

    public void Dispose()
    {
        foreach (var app in apps.Running.ToList())
            apps.CloseApp(app.Bundle.Identifier, held);
        Directory.Delete(root, recursive: true);
    }

    private static void Write(string folder, string name, string script)
    {
        Directory.CreateDirectory($"{folder}/{name}.app/Contents/Lua");
        File.WriteAllText($"{folder}/{name}.app/Contents/Info.xml",
            $"""<App version="1"><Info identifier="dev.example.{name.ToLowerInvariant()}" name="{name}"/></App>""");
        File.WriteAllText($"{folder}/{name}.app/Contents/Lua/main.lua", script);
    }

    private void Press(DesktopKey key) => session.Update(new DesktopInput(0, 0, false, [new KeyPress(key)], TimeSpan.Zero));

    [Fact]
    public void NothingCanBeReachedWhileTheScreenIsLocked()
    {
        Assert.Null(host.Refusal);
        screenLock.Lock();
        Assert.Equal("the screen is locked", host.Refusal);
    }

    private VdbPairing Ask(string code = "012345")
    {
        VdbPairing pairing = new(code);
        access.Pairing = pairing;
        question.Tick();
        session.Update(new DesktopInput(0, 0, false, [], TimeSpan.Zero));
        return pairing;
    }

    [Fact]
    public void TheAlertShowsTheCode()
    {
        Ask();
        RecordingPainter painter = new();
        session.Draw(painter);
        Assert.Contains("012 345", string.Join(' ', painter.Texts.Select(text => text.Text)), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(DesktopKey.Escape)]
    [InlineData(DesktopKey.Enter)]
    public void NeitherEnterNorEscapeTrusts(DesktopKey key)
    {
        var pairing = Ask();
        Press(key);
        Assert.False(pairing.Answer);
        Assert.Empty(windows.Windows);
    }

    [Fact]
    public void TrustHasToBeChosen()
    {
        var pairing = Ask();
        windows.Front!.Reported!(new ViewEvent("button0", ViewEventKind.Pressed));
        Assert.True(pairing.Answer);

        // It isn't asked again while the computer answers.
        question.Tick();
        Assert.Empty(windows.Windows);
    }

    [Fact]
    public void TheAlertGoesWhenThePairingDoes()
    {
        Ask();
        access.Pairing = null;
        question.Tick();
        Assert.Empty(windows.Windows);
    }

    [Fact]
    public void AnotherPairingHasAnAlertOfItsOwn()
    {
        var first = Ask();
        var second = Ask("543210");
        Assert.Single(windows.Windows);
        Assert.False(first.Answer);
        Assert.Null(second.Answer);
    }

    [Fact]
    public void TheMenuBarSaysWhoIsConnectedAndLetsThemGo()
    {
        session.Update(new DesktopInput(0, 0, false, [], TimeSpan.Zero));
        var before = session.Menus.Items.Count;
        var computer = access.Trust(new string('a', 64));
        access.Add(computer);
        session.Update(new DesktopInput(0, 0, false, [], TimeSpan.Zero));
        Assert.Equal(before + 1, session.Menus.Items.Count);

        var item = session.Menus.Items[^2];
        Assert.Equal("Computer 1 is connected", item.Lines[0].Title);
        Assert.False(item.Lines[0].CanChoose);
        Assert.Equal("Disconnect", item.Lines[^1].Title);
        item.Lines[^1].Chosen!();
        Assert.Equal(1, access.Disconnections);

        access.Remove(computer);
        session.Update(new DesktopInput(0, 0, false, [], TimeSpan.Zero));
        Assert.Equal(before, session.Menus.Items.Count);
    }

    [Fact]
    public void OneMenuNamesEveryoneWhosConnected()
    {
        var computer = access.Trust(new string('a', 64));
        access.Add(computer);
        access.Add(computer);
        access.Add(access.Trust(new string('b', 64)));
        session.Update(new DesktopInput(0, 0, false, [], TimeSpan.Zero));

        var item = session.Menus.Items[^2];
        Assert.Equal(["Computer 1 is connected twice", "Computer 2 is connected"], item.Lines.Take(2).Select(line => line.Title));
        Assert.Single(item.Lines, line => line.Title == "Disconnect");
    }

    [Fact]
    public void ALineComesWithTheAppWhoseCodeWasRunning()
    {
        Write(paths.UserApps, "Dice", "print('dice')");
        Write(paths.UserApps, "Cards", "print('cards')");
        held.RunningApp = () => apps.Supervisor.Current?.Bundle.Identifier;
        List<string> printed = [];
        held.Written += (text, app) => printed.Add($"{app}: {text}");

        Assert.Null(host.Launch("Dice.app"));
        held.WriteLine("the system's");
        Assert.Null(host.Launch("Cards.app"));
        Assert.Equal(["dev.example.dice: dice", ": the system's", "dev.example.cards: cards"], printed);
    }

    [Fact]
    public void TheUsersCopyOpensBeforeTheSystems()
    {
        Write(paths.Apps, "Dice", "print('system')");
        Write(paths.UserApps, "Dice", "print('user')");
        List<string> printed = [];
        held.Written += (text, _) => printed.Add(text);

        Assert.Null(host.Launch("Dice.app"));
        Assert.Equal(["user"], printed);

        // It's open, so asking again only brings it forward.
        Assert.Null(host.Launch("Dice.app"));
        Assert.Single(printed);
    }

    [Fact]
    public void WhyAnAppDidNotOpenIsPassedOn()
    {
        Assert.Equal("there's no Dice.app", host.Launch("Dice.app"));
        Write(paths.UserApps, "Dice", "print('hello') error('no luck')");
        var reason = host.Launch("Dice.app")!;
        Assert.StartsWith("Lua error: ", reason, StringComparison.Ordinal);
        Assert.EndsWith("no luck", reason, StringComparison.Ordinal);
        Assert.False(apps.IsOpen("dev.example.dice"));
    }

    [Fact]
    public void AnOpenAppIsClosedToBeReplaced()
    {
        Assert.Null(host.CloseApp("dev.example.dice"));
        Write(paths.UserApps, "Dice", "");
        host.Launch("Dice.app");
        Assert.Null(host.CloseApp("dev.example.dice"));
        Assert.False(apps.IsOpen("dev.example.dice"));
    }

    [Fact]
    public void OnlyTheSystemsAppsAreTheSystems()
    {
        Write(paths.Apps, "Files", "");
        Write(paths.UserApps, "Dice", "");
        Assert.True(host.IsSystemApp("dev.example.Files"));
        Assert.False(host.IsSystemApp("dev.example.dice"));
    }
}
