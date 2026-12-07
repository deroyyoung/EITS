namespace Eits.Core;

/// <summary>Remembers a simulated UAC approval for one desktop session only. Signing out, or anyone signing in, ends it.</summary>
public sealed class ElevationGrant
{
    bool granted;
    Guid session;

    /// <summary>True when the approval was given in the device's current desktop session.</summary>
    public bool Covers(Device device) => granted && device.DesktopSessionId == session;

    public void Grant(Device device)
    {
        granted = true;
        session = device.DesktopSessionId;
    }

    public void Clear()
    {
        granted = false;
        session = Guid.Empty;
    }
}
