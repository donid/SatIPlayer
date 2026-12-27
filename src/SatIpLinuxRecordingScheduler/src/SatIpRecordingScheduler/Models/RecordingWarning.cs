namespace SatIpRecordingScheduler.Models;

/// <summary>
/// A problem with the draft. Blocking warnings disable "Create Task".
/// </summary>
public sealed record RecordingWarning(string Text, bool IsBlocking);
