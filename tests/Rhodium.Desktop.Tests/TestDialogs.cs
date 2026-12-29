using Rhodium.Desktop;
using Rhodium.Desktop.Windows;
using Rhodium.Interface.Strings;

namespace Rhodium.Tests;

/// <summary>The system's dialogs, with its own words and a font a test can measure.</summary>
internal static class TestDialogs
{
    public static Dialogs For(WindowManager windows, Action<string>? log = null) =>
        new(windows, new FakeTypeface(), Text(log), "1.2.3");

    public static DesktopText Text(Action<string>? log = null) =>
        new(StringTables.Shared(Path.Combine(AppContext.BaseDirectory, "strings")), log ?? (_ => { }));
}
