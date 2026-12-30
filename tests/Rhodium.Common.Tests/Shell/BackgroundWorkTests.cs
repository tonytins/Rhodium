using Rhodium.Shell.Sessions;

namespace Rhodium.Tests.Shell;

public sealed class BackgroundWorkTests
{
    [Fact]
    public void TheDesktopCarriesOnWhileTheSlowPartRuns()
    {
        using ManualResetEventSlim goOn = new();
        BackgroundWork<int> work = new(() => BackgroundWork<int>.Apart(() =>
        {
            goOn.Wait(TimeSpan.FromSeconds(10));
            return 36;
        }));

        // If this waited for it, it would be done.
        Assert.False(work.Tick());
        Assert.Throws<InvalidOperationException>(() => work.Result);

        goOn.Set();
        Assert.True(SpinWait.SpinUntil(work.Tick, TimeSpan.FromSeconds(10)));
        Assert.Equal(36, work.Result);
        Assert.True(work.Tick());
    }

    [Fact]
    public void AFailureIsKeptForWhoeverAsks()
    {
        BackgroundWork<int> work = new(() => throw new IOException("It's gone."));

        Assert.True(work.Tick());
        Assert.IsType<IOException>(Assert.Throws<InvalidOperationException>(() => work.Result).InnerException);
    }

    [Fact]
    public void ApartFromAnyWorkItsOnlyDone() => Assert.Equal(36, BackgroundWork<int>.Apart(() => 36));
}
