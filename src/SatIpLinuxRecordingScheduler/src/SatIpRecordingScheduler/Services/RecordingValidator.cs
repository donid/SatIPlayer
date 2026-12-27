using SatIpRecordingScheduler.Models;

namespace SatIpRecordingScheduler.Services;

/// <summary>
/// Checks a draft against the existing recordings.
/// </summary>
public static class RecordingValidator
{
    public static IReadOnlyList<RecordingWarning> Validate(
        RecordingDraft draft,
        string outFileName,
        IEnumerable<ScheduledRecording> existing,
        ChannelMapResult? incomingChannelResult,
        DateTime now)
    {
        List<RecordingWarning> warnings = [];

        if (string.IsNullOrWhiteSpace(draft.Title))
        {
            warnings.Add(new RecordingWarning("Title is empty.", true));
        }

        if (incomingChannelResult is { Status: ChannelMapStatus.Unknown } && !string.IsNullOrWhiteSpace(draft.IncomingChannel))
        {
            warnings.Add(new RecordingWarning($"Channel '{draft.IncomingChannel}' is not in SatIpChannelMapping.", false));
        }
        else if (incomingChannelResult is { Status: ChannelMapStatus.Unavailable })
        {
            warnings.Add(new RecordingWarning($"Channel '{draft.IncomingChannel}' is not available ({ChannelMappingService.cUnavailableMarker}).", false));
        }

        if (string.IsNullOrWhiteSpace(draft.RecordingChannel))
        {
            warnings.Add(new RecordingWarning("No recording channel selected.", true));
        }

        if (string.IsNullOrWhiteSpace(draft.OutputProfile))
        {
            warnings.Add(new RecordingWarning("Output profile is empty.", false));
        }

        if (draft.End <= draft.Start)
        {
            warnings.Add(new RecordingWarning("End must be after start.", true));
        }
        else if (draft.ProgramDurationMinutes < 1)
        {
            warnings.Add(new RecordingWarning("Duration without safety margins must be at least 1 minute.", true));
        }
        else if (draft.End <= now)
        {
            warnings.Add(new RecordingWarning("Recording ends in the past.", true));
        }
        else if (draft.Start < now)
        {
            warnings.Add(new RecordingWarning("Recording start is in the past.", false));
        }

        foreach (ScheduledRecording recording in existing)
        {
            if (string.Equals(recording.OutFileName, outFileName, StringComparison.OrdinalIgnoreCase))
            {
                warnings.Add(new RecordingWarning($"File name '{outFileName}' is already used by a scheduled recording.", true));
            }

            if (draft.End > draft.Start && recording.Start < draft.End && draft.Start < recording.End)
            {
                warnings.Add(new RecordingWarning(
                    $"Overlaps with '{recording.OutFileName}' on {recording.ChannelName} ({recording.Start:g} - {recording.End:t}).", false));
            }
        }

        return warnings;
    }
}
