using Rhodium.Desktop.Windows;
using Rhodium.Vdb;

namespace Rhodium.Desktop.Vdb;

/// <summary>Asks whoever is here to compare the codes while a computer is pairing. The alert goes when the pairing does.</summary>
public sealed class VdbQuestion(VdbAccess access, WindowManager windows, Dialogs dialogs)
{
    private VdbPairing? asked;
    private DesktopWindow? alert;

    /// <summary>Shows the alert, or takes it away. It's for between frames.</summary>
    public void Tick()
    {
        if (access.Pairing == asked)
            return;

        if (alert is not null)
            windows.Close(alert);
        asked = access.Pairing;
        if (asked is not { } pairing)
            return;

        // Enter and Escape both refuse, so nothing is trusted by accident.
        var text = dialogs.Text;
        alert = dialogs.ShowAlert(
            null, text.With("trustComputer", pairing.Code), text["trustComputerWhy"], [text["trust"], text["dontTrust"]], cancel: 1,
            (button, _) =>
            {
                alert = null;
                pairing.Choose(button == 0);
            });
    }
}
