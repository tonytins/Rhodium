using Avalonia;
using Avalonia.Headless;
using Rhodium.Roundhouse;

namespace Rhodium.Tests;

/// <summary>Runs a test on the one thread windows can be used on, with no display. Avalonia can only be started once.</summary>
internal static class OnWindows
{
    private static readonly HeadlessUnitTestSession Session = HeadlessUnitTestSession.StartNew(typeof(OnWindows));

    /// <summary>What Avalonia starts with. It draws for real, so a picture of a window is what someone would see.</summary>
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UseSkia().UseHarfBuzz().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });

    public static Task Run(Func<Task> test) =>
        Session.Dispatch(async () =>
        {
            await test();
            return true;
        }, TestContext.Current.CancellationToken);
}
