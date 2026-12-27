namespace SatIpRecordingScheduler.Models;

/// <summary>
/// A recording that has already been scheduled, read from a vlcrecordparams_*.txt file.
/// Start and duration already include the safety margins.
/// </summary>
public sealed record ScheduledRecording(
    string Id,
    string ParamsFilePath,
    string ChannelName,
    string OutFileName,
    DateTime Start,
    TimeSpan Duration)
{
    public DateTime End => Start + Duration;
}
