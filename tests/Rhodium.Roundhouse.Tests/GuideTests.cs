using System.Text.RegularExpressions;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using Rhodium.Roundhouse;
using static Rhodium.Tests.Bench;

namespace Rhodium.Tests;

/// <summary>Someone who follows docs/roundhouse/README.md to the letter ends up with an app that passes its tests.</summary>
/// <remarks>Set RHODIUM_RECORD to a repository's root to draw the guide's picture again.</remarks>
public sealed partial class GuideTests : IDisposable
{
    private readonly Folder folder = new();

    public void Dispose() => folder.Dispose();

    [Fact]
    public Task The_first_app_works() => OnWindows.Run(async () =>
    {
        var guide = await File.ReadAllTextAsync(Path.Combine(Repository.Root, "docs/roundhouse/README.md"));
        var code = Lua().Matches(guide).Select(match => match.Groups[1].Value).ToList();
        Assert.Equal(2, code.Count);
        Bench bench = new(folder);
        await bench.Work.StartAsync(null);
        Click(bench.Work.Welcome!.NewProject);
        var asks = (NewProjectWindow)bench.Work.Welcome!.OwnedWindows[0];
        (asks.NameBox.Text, asks.FolderBox.Text) = ("Tally", folder.Path);
        Dispatcher.UIThread.RunJobs();
        Click(asks.Create);
        await Until(() => bench.Work.Main is not null);
        var window = bench.Main;

        Click(window.Palette.KeyFor("Text"));
        TypeIn(window, "text", "0");
        TypeIn(window, "name", "count");
        Click(window.Palette.KeyFor("Button"));
        TypeIn(window, "text", "Add");
        TypeIn(window, "name", "add");
        TypeIn(window, "y", "56");
        Assert.Equal("", window.Status);
        Record(window);

        Write(window, "App/Lua/main.lua", code[0]);
        Write(window, "Tests/opening.lua", code[1]);
        await window.TestAsync();
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("2 passed", window.Status);
        bench.Close();
    });

    private void Write(MainWindow window, string file, string text)
    {
        window.TurnTo(Path.Combine(folder.Path, "Tally.rproj", file));
        Dispatcher.UIThread.RunJobs();
        window.Text.Editor.TextArea.Focus();
        window.Text.Editor.CaretOffset = window.Text.Editor.Text.Length;
        Type(window, text);
    }

    private static void TypeIn(MainWindow window, string attribute, string words)
    {
        var box = (TextBox)window.Inspector.ControlFor(attribute);
        box.Focus();
        box.SelectAll();
        Type(window, words);
        Press(window, Key.Enter);
    }

    private static async Task Until(Func<bool> happened)
    {
        for (var wait = 0; wait < 200 && !happened(); wait++)
        {
            await Task.Delay(20);
            Dispatcher.UIThread.RunJobs();
        }

        Assert.True(happened());
    }

    private static void Record(MainWindow window)
    {
        if (Environment.GetEnvironmentVariable("RHODIUM_RECORD") is not { Length: > 0 } repository)
            return;
        using var file = File.Create(Path.Combine(repository, "docs/roundhouse/tally.png"));
        window.CaptureRenderedFrame()!.Save(file, new PngBitmapEncoderOptions());
    }

    [GeneratedRegex("```lua\n(.*?)```", RegexOptions.Singleline)]
    private static partial Regex Lua();
}
