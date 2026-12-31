using Rhodium.Desktop.Keyboard;
using Rhodium.Desktop.Views;

namespace Rhodium.Tests.Keyboard;

public sealed class KeyboardOwnerTests
{
    private static readonly KeyPress Leave = new(DesktopKey.Character, 'q', Control: true, Shift: true);

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public void TheWayOutComesFirst(bool isMenuOpen, bool isShortcut) =>
        Assert.Equal(KeyOwner.Exit, KeyboardOwner.Of(Leave, new(isMenuOpen, isShortcut)));

    [Fact]
    public void TheLockScreenHasEveryKeyAndNothingElseCanKeepItsOwn()
    {
        KeyPress keys = new(DesktopKey.Character, 'l', Control: true, Alt: true);

        Assert.Equal(KeyOwner.Lock, KeyboardOwner.Of(keys, new(true, true, true, true, true, IsChoosing: true, IsCovered: true)));
        foreach (var key in (KeyPress[])[Leave, keys, new(DesktopKey.Delete, Control: true, Alt: true), new(DesktopKey.F10)])
            Assert.Equal(KeyOwner.LockScreen, KeyboardOwner.Of(key, new(true, true, IsCovered: true, IsLocked: true)));
    }

    [Fact]
    public void AnOpenMenuHasEverythingElse()
    {
        foreach (var key in Enum.GetValues<DesktopKey>().Where(key => key is not (DesktopKey.Delete or DesktopKey.Backspace)))
        {
            foreach (var isHeld in (bool[])[false, true])
                Assert.Equal(KeyOwner.Menu, KeyboardOwner.Of(new KeyPress(key, 'a', isHeld, isHeld, isHeld), new(true, true)));
        }
    }

    [Fact]
    public void TheDesktopsKeysAreItsOwn()
    {
        Assert.Equal(KeyOwner.MenuBar, KeyboardOwner.Of(new KeyPress(DesktopKey.F10), new(false, false)));
        Assert.Equal(KeyOwner.Windows, KeyboardOwner.Of(new KeyPress(DesktopKey.Tab, Alt: true), new(false, false)));
        Assert.Equal(KeyOwner.Windows, KeyboardOwner.Of(new KeyPress(DesktopKey.Up, Control: true, Alt: true), new(false, false)));
        Assert.Equal(KeyOwner.Shortcut, KeyboardOwner.Of(new KeyPress(DesktopKey.Character, 'n', Control: true), new(false, true)));
    }

    [Fact]
    public void WhatHasTheKeyboardCanHaveAKeyBeforeAShortcutButNotBeforeAMenu()
    {
        KeyPress key = new(DesktopKey.Character, 'c', Control: true);

        Assert.Equal(KeyOwner.Window, KeyboardOwner.Of(key, new(false, true, IsWanted: true)));
        Assert.Equal(KeyOwner.Menu, KeyboardOwner.Of(key, new(true, true, IsWanted: true)));
        Assert.Equal(KeyOwner.Exit, KeyboardOwner.Of(Leave, new(false, true, IsWanted: true)));
    }

    [Fact]
    public void AnOpenPopupHasEveryKeyButTheWayOut()
    {
        foreach (var key in Enum.GetValues<DesktopKey>().Where(key => key is not (DesktopKey.Delete or DesktopKey.Backspace)))
            Assert.Equal(KeyOwner.Choices, KeyboardOwner.Of(new KeyPress(key, 'w', Control: true, Alt: true), new(false, true, true, IsOnDrawer: true, IsChoosing: true)));
        Assert.Equal(KeyOwner.Exit, KeyboardOwner.Of(Leave, new(false, false, IsChoosing: true)));
    }

    [Theory]
    [InlineData(DesktopKey.Delete)]
    [InlineData(DesktopKey.Backspace)]
    public void RunningAppsCanBeReachedFromAnywhere(DesktopKey pressed)
    {
        KeyPress key = new(pressed, Control: true, Alt: true);

        Assert.Equal(KeyOwner.RunningApps, KeyboardOwner.Of(key, new(true, true, true, IsOnPanel: true, IsOnDrawer: true, IsChoosing: true)));
        Assert.Equal(KeyOwner.Window, KeyboardOwner.Of(new KeyPress(pressed, Control: true), new(false, false)));
    }

    [Fact]
    public void WhatsOverEverythingHasEveryKeyButTheWayOut()
    {
        foreach (var key in Enum.GetValues<DesktopKey>().Where(key => key is not (DesktopKey.Delete or DesktopKey.Backspace)))
            Assert.Equal(KeyOwner.Window, KeyboardOwner.Of(new KeyPress(key, 'w', Control: true, Alt: true), new(true, true, IsOnDrawer: true, IsCovered: true)));
        Assert.Equal(KeyOwner.Exit, KeyboardOwner.Of(Leave, new(false, false, IsCovered: true)));
    }

    [Fact]
    public void WhateverIsLeftIsTheWindows()
    {
        foreach (var key in Enum.GetValues<DesktopKey>().Where(key => key != DesktopKey.F10))
            Assert.Equal(KeyOwner.Window, KeyboardOwner.Of(new KeyPress(key, 'a'), new(false, false)));
    }
}
