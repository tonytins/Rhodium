using Rhodium.Desktop.Drawing;
using Rhodium.Desktop.Look;
using Rhodium.Interface.Documents;

namespace Rhodium.Desktop.Drawers;

/// <summary>Draws what's open beside the windows: the glass it's on, and what's on that. It changes nothing.</summary>
internal static class DrawerPainter
{
    private const int SheenHeight = 120;

    public static void Draw(IPainter painter, DesktopLook look, OpenDrawer drawer)
    {
        if ((drawer.Content ?? drawer.Leaving) is not { } content)
            return;

        var area = drawer.Area;
        var isFromBar = content.Edge is null;
        var corners = !isFromBar ? Corners.Square : content.IsUpwards ? look.WindowCorners with { Bottom = 0 } : look.WindowCorners with { Top = 0 };
        var shadow = isFromBar ? look.FrontShadow : look.DrawerShadow;
        if (look.DrawerGlass is { } glass)
        {
            glass.Draw(painter, area, corners, Math.Min(SheenHeight, area.Height * 55 / 100), shadow, drawer.Rest);
        }
        else
        {
            painter.DrawShadow(area, shadow);
            painter.Fill(area, corners, new Paint(look.Drawer));
        }

        // Only the sides that face something else have a line.
        if (isFromBar)
            painter.Outline(area.Inset(-1), corners.Outset(1), look.WindowEdge);
        else
            painter.Fill(area with { X = content.Edge == DrawerEdge.Left ? area.Right : area.X - 1, Width = 1 }, Corners.Square, new Paint(look.WindowEdge));

        var clip = painter.Clip;
        painter.Clip = clip.Intersect(area);
        content.Draw(painter, look, area);
        painter.Clip = clip;
    }
}
