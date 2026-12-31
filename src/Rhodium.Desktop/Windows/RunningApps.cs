using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Views;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Windows;

/// <summary>An app that's open, as the list of them has it.</summary>
/// <param name="Icon">Where its icon is, or <see langword="null"/>.</param>
/// <param name="Part">Which part of the desktop it is, in words, or nothing.</param>
/// <param name="Note">What ending it means.</param>
internal sealed record RunningApp(string Identifier, string Name, string? Icon, string Part, string Note);

/// <summary>
/// The way out when something is stuck: a window of the system's, over everything, that ends an app or starts the desktop's own parts
/// over. Its document is here rather than on the disk, since it has to open whatever has gone wrong.
/// </summary>
/// <param name="pictures">Reads an icon from its full path.</param>
/// <param name="list">Gives what's open now.</param>
/// <param name="quit">Ends an app, by its identifier.</param>
/// <param name="startOver">Starts the desktop's own parts over.</param>
/// <param name="wayBack">Gives what goes back to the shell the system starts with, or <see langword="null"/> when it's there already.</param>
/// <param name="lockScreen">Locks the screen, or <see langword="null"/> when nothing can.</param>
internal sealed class RunningApps(
    WindowManager windows, Dialogs dialogs, Func<string, Picture?>? pictures, Func<IReadOnlyList<RunningApp>> list, Action<string> quit, Action startOver,
    Func<Action?> wayBack, Action? lockScreen = null)
{
    // How much taller the way back makes it.
    private const int WayBackHeight = 50;

    private const string WayBack = """
          <HStack x="16" right="16" y="266" spacing="12" align="center">
            <Text name="goBackNote" style="dim" overflow="wrap"/>
            <Button name="goBack" width="136"/>
          </HStack>
        """;

    private const string Lock = """<Button name="lock" x="16" bottom="16" width="136"/>""";

    private static string Document(bool hasWayBack, bool hasLock) => $"""
        <Interface>
          <Window width="376" height="{318 + (hasWayBack ? WayBackHeight : 0)}"/>
          <List name="apps" x="16" right="16" y="14" height="142"/>
          <HStack x="16" right="16" y="166" spacing="12" align="center">
            <Text name="note" style="dim" overflow="wrap"/>
            <Button name="quit" width="104"/>
          </HStack>
          <HStack x="16" right="16" y="216" spacing="12" align="center">
            <Text name="restartNote" style="dim" overflow="wrap"/>
            <Button name="restart" width="136"/>
          </HStack>
          {(hasWayBack ? WayBack : "")}
          {(hasLock ? Lock : "")}
          <Button name="close" right="16" bottom="16" width="92" keys="Escape" default="true"/>
        </Interface>
        """;

    private DesktopWindow? window;
    private IReadOnlyList<RunningApp> shown = [];

    /// <summary>Opens it, unless it's open.</summary>
    /// <param name="chosen">The app to start on, by its identifier, or <see langword="null"/> for the first.</param>
    public void Show(string? chosen)
    {
        if (window is not null)
            return;

        var text = dialogs.Text;
        InterfaceView view = new(InterfaceReader.Parse(Document(hasWayBack: wayBack() is not null, hasLock: lockScreen is not null)), dialogs.Typeface, pictures);
        Say("quit", text["quitRunning"]);
        Say("restart", text["restartDesktop"]);
        Say("restartNote", text["restartDesktopWhat"]);
        Say("goBack", text.With("goBackToDock", text["dockShell"]));
        Say("goBackNote", text["goBackToDockWhat"]);
        Say("lock", text["lockScreen"]);
        Say("close", text["close"]);
        window = new DesktopWindow(text["runningApps"], view)
        {
            IsAlert = true,
            Reported = Report,
            Closed = () => window = null,
        };
        shown = [];
        Fill(chosen);
        view.Focus(view.Document.Find("apps")!);
        windows.OpenAbove(window);

        void Say(string name, string words)
        {
            if (view.Document.Find(name) is LabelledElement element)
                view.SetText(element, words);
        }
    }

    /// <summary>Keeps the list to what's open now.</summary>
    public void Tick()
    {
        if (window is not null)
            Fill(Chosen?.Identifier);
    }

    private ListElement Apps => (ListElement)window!.View.Document.Find("apps")!;

    private RunningApp? Chosen => window!.View.ChosenIn(Apps) is { } index && index < shown.Count ? shown[index] : null;

    private void Fill(string? chosen)
    {
        var now = list();
        if (now.SequenceEqual(shown))
            return;

        shown = now;
        var view = window!.View;
        view.SetItems(Apps, [.. now.Select(app => new InterfaceItem(app.Identifier, app.Name, app.Part, app.Icon))]);
        if (now.Count > 0)
            view.SetChosen(Apps, Math.Max(0, now.ToList().FindIndex(app => app.Identifier == chosen)));
        Describe();
    }

    private void Describe()
    {
        var view = window!.View;
        view.SetText((LabelledElement)view.Document.Find("note")!, Chosen?.Note ?? "");
        view.SetDisabled(view.Document.Find("quit")!, Chosen is null);
    }

    private void Report(ViewEvent happened)
    {
        switch (happened.Name)
        {
            case "apps" when happened.Kind == ViewEventKind.Chosen:
                Describe();
                break;
            case "quit" when Chosen is { } app:
                quit(app.Identifier);
                break;
            case "restart":
                startOver();
                break;

            // The windows are about to move, and there's nothing left here to go back from.
            case "goBack":
                var goBack = wayBack();
                windows.Close(window!);
                goBack?.Invoke();
                break;

            case "lock":
                windows.Close(window!);
                lockScreen?.Invoke();
                break;

            // Enter in the list presses the default button, as it does everywhere else.
            case "apps" or "close":
                windows.Close(window!);
                break;
        }
    }
}
