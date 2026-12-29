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
        Assert.Equal(KeyOwner.Exit, KeyboardOwner.Of(Leave, isMenuOpen, isShortcut));

    [Fact]
    public void AnOpenMenuHasEverythingElse()
    {
        foreach (var key in Enum.GetValues<DesktopKey>())
        {
            foreach (var isHeld in (bool[])[false, true])
                Assert.Equal(KeyOwner.Menu, KeyboardOwner.Of(new KeyPress(key, 'a', isHeld, isHeld, isHeld), true, true));
        }
    }

    [Fact]
    public void TheDesktopsKeysAreItsOwn()
    {
        Assert.Equal(KeyOwner.MenuBar, KeyboardOwner.Of(new KeyPress(DesktopKey.F10), false, false));
        Assert.Equal(KeyOwner.Windows, KeyboardOwner.Of(new KeyPress(DesktopKey.Tab, Alt: true), false, false));
        Assert.Equal(KeyOwner.Windows, KeyboardOwner.Of(new KeyPress(DesktopKey.Up, Control: true, Alt: true), false, false));
        Assert.Equal(KeyOwner.Shortcut, KeyboardOwner.Of(new KeyPress(DesktopKey.Character, 'n', Control: true), false, true));
    }

    [Fact]
    public void WhatHasTheKeyboardCanHaveAKeyBeforeAShortcutButNotBeforeAMenu()
    {
        KeyPress key = new(DesktopKey.Character, 'c', Control: true);

        Assert.Equal(KeyOwner.Window, KeyboardOwner.Of(key, false, true, isWanted: true));
        Assert.Equal(KeyOwner.Menu, KeyboardOwner.Of(key, true, true, isWanted: true));
        Assert.Equal(KeyOwner.Exit, KeyboardOwner.Of(Leave, false, true, isWanted: true));
    }

    [Fact]
    public void WhateverIsLeftIsTheWindows()
    {
        foreach (var key in Enum.GetValues<DesktopKey>().Where(key => key != DesktopKey.F10))
            Assert.Equal(KeyOwner.Window, KeyboardOwner.Of(new KeyPress(key, 'a'), false, false));
    }
}
