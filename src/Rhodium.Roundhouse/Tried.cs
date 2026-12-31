using Rhodium.Airo.Projects;
using Rhodium.Roundhouse.Projects;

namespace Rhodium.Roundhouse;

/// <summary>Remembers the files something was tried with, and whether they've been changed since.</summary>
internal sealed class Tried
{
    private ProjectStamp? stamp;
    private bool isTried;

    public bool IsOld { get; private set; }

    public void Begin(AppProject app) => (stamp, isTried, IsOld) = (ProjectStamp.Of(app), true, false);

    public void Forget() => (stamp, isTried, IsOld) = (null, false, false);

    /// <summary>Something has been changed.</summary>
    public void Change() => IsOld = isTried;

    /// <summary>Looks at the disk, since an agent may have changed a file that isn't open.</summary>
    /// <returns>Whether that made it old.</returns>
    public bool LookAt(AppProject? app)
    {
        if (!isTried || IsOld || app is null || ProjectStamp.Of(app) is not { } now || now.Equals(stamp))
            return false;
        return IsOld = true;
    }
}
