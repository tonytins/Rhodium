using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Rhodium.Roundhouse;
using Rhodium.Roundhouse.Projects;
using Rhodium.Roundhouse.Running;

namespace Rhodium.Tests;

/// <summary>Roundhouse with nothing of the person's own in it: what it remembers is in the test's folder, and quitting is only counted.</summary>
internal sealed class Bench
{
    // Nothing listens at port 1. What's in the person's own ~/.config/vdb is never touched.
    public Bench(Folder folder, bool hasMenuBar = false, int port = 1)
    {
        MemoryFile = Path.Combine(folder.Path, "memory.json");
        Memory = new Memory(MemoryFile, problem => throw new InvalidOperationException(problem));
        Work = new Workbench(Repository.System, new WindowParts(IsBarMerged: false, hasMenuBar), Memory,
            new RhodiumPlace("127.0.0.1", port, new RhodiumKeys(Path.Combine(folder.Path, "vdb"))), () => Quits++);
    }

    public string MemoryFile { get; }

    public Memory Memory { get; }

    public Workbench Work { get; }

    public int Quits { get; private set; }

    public MainWindow Main => Work.Main!;

    /// <summary>Opens something, and waits until it has been laid out.</summary>
    public async Task<MainWindow> OpenAsync(string path)
    {
        Assert.True(await Work.OpenAsync(path));
        Dispatcher.UIThread.RunJobs();
        return Main;
    }

    /// <summary>Closes whatever is showing.</summary>
    public void Close()
    {
        while (((Window?)Work.Main ?? Work.Welcome) is { IsVisible: true } window)
        {
            foreach (var over in window.OwnedWindows.ToList())
                over.Close();
            window.Close();
            Dispatcher.UIThread.RunJobs();
        }
    }

    public static void Press(Window window, Key key, KeyModifiers more = KeyModifiers.None)
    {
        window.KeyPress(key, (RawInputModifiers)(int)more, PhysicalKey.None, null);
        Dispatcher.UIThread.RunJobs();
    }

    public static void Type(Window window, string words)
    {
        window.KeyTextInput(words);
        Dispatcher.UIThread.RunJobs();
    }

    public static void Click(Button key)
    {
        key.RaiseEvent(new(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
    }
}
