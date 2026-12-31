using Avalonia;
using Avalonia.Controls;
using Rhodium.Roundhouse.TitleBars;

namespace Rhodium.Tests.TitleBars;

public class TitleBarTests
{
    [Theory]
    [InlineData("KDE", null, true)]
    [InlineData("ubuntu:GNOME", null, true)]
    [InlineData("sway", null, false)]
    [InlineData("KDE:i3", null, false)]
    [InlineData("Hyprland", null, false)]
    [InlineData(null, null, false)]
    [InlineData("", null, false)]
    [InlineData("KDE", "Ubuntu", false)]
    public void The_bar_is_the_title_bar_where_the_desktop_allows_it(string? desktop, string? wsl, bool merges) =>
        Assert.Equal(merges, TitleBarRules.Merges(desktop, wsl));

    [Fact]
    public void The_title_is_in_the_middle_when_theres_room_and_beside_the_buttons_when_there_isnt()
    {
        Assert.Equal(new Rect(450, 0, 100, 38), TitleBarPanel.TitleBounds(1000, 38, 300, 100, 100));
        Assert.True(TitleBarPanel.TitleBounds(1000, 38, 500, 100, 100).X >= 500 + TitleBarPanel.Gap);
        Assert.Equal(0, TitleBarPanel.TitleBounds(200, 38, 150, 150, 80).Width);
    }

    [Fact]
    public void The_bar_keeps_clear_of_the_computers_own_buttons()
    {
        Thickness margin = new(0, 32, 138, 0);

        Assert.True(LiveryBar.SystemButtonsInset(merged: true, drawsButtons: false, macOS: true, WindowState.Normal, default).Left > 60);
        Assert.Equal(default, LiveryBar.SystemButtonsInset(merged: true, drawsButtons: false, macOS: true, WindowState.FullScreen, default));
        Assert.Equal(new Thickness(0, 0, 138, 0), LiveryBar.SystemButtonsInset(merged: true, drawsButtons: false, macOS: false, WindowState.Normal, margin));
        Assert.Equal(default, LiveryBar.SystemButtonsInset(merged: true, drawsButtons: true, macOS: false, WindowState.Normal, margin));
        Assert.Equal(default, LiveryBar.SystemButtonsInset(merged: false, drawsButtons: false, macOS: true, WindowState.Normal, margin));
    }
}
