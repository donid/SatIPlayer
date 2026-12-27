namespace SatIpRecordingScheduler.Models;

/// <summary>
/// Appointment shown in the scheduler: either an existing recording or the draft preview.
/// </summary>
public sealed class SchedulerItem
{
    public required DateTime Start { get; init; }

    public required DateTime End { get; init; }

    public required string Text { get; init; }

    public ScheduledRecording? Recording { get; init; }

    public bool IsDraft => Recording is null;
}
