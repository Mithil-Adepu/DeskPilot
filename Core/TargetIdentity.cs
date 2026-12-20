namespace DeskPilot;

// Local identifiers only. Do not send to the planner or persist in reports.
public sealed record TargetIdentity(long Handle, uint Process, string Title, string Document)
{
    public void Require(TargetIdentity observed)
    {
        if (this != observed) throw new TargetChanged("The active document changed. Automatic filling stopped. Refresh and reselect the intended page.");
    }
}
