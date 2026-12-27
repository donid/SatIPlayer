namespace SatIpRecordingScheduler.Services;

public enum ChannelMapStatus
{
    Mapped,
    Unavailable,
    Unknown,
}

public sealed record ChannelMapResult(ChannelMapStatus Status, string? RecordingChannel);

/// <summary>An entry of the channel drop-down.</summary>
public sealed record ChannelOption(string RecordingChannel, string IncomingChannel)
{
    public string Display => string.IsNullOrEmpty(IncomingChannel) ? RecordingChannel : $"{RecordingChannel}|{IncomingChannel}";
}

/// <summary>
/// Maps incoming channel names (e.g. from an EPG) to the channel names the recording helper knows,
/// using the "incoming;recording" entries of SatIpChannelMapping.
/// </summary>
public sealed class ChannelMappingService
{
    public const string cUnavailableMarker = "NOT_AVAILABLE";

    private readonly Dictionary<string, string> _incomingToRecording = new(StringComparer.OrdinalIgnoreCase);

	// TODO: do we really need a separate _options member?
	private readonly List<ChannelOption> _options = [];

    public ChannelMappingService(IEnumerable<string> mappingEntries)
    {
        HashSet<string> knownRecordingChannels = new(StringComparer.OrdinalIgnoreCase);
        foreach (string entry in mappingEntries)
        {
			// TODO: use string.Split instead?
            int separatorIndex = entry.IndexOf(';');
            if (separatorIndex <= 0)
            {
                continue;
            }

            string incoming = entry[..separatorIndex].Trim();
            string recording = entry[(separatorIndex + 1)..].Trim();
            if (incoming.Length == 0 || recording.Length == 0)
            {
                continue;
            }

            _incomingToRecording.TryAdd(incoming, recording);
            if (!IsUnavailable(recording) && knownRecordingChannels.Add(recording))
            {
                _options.Add(new ChannelOption(recording, incoming));
            }
        }
    }

    /// <summary>All recording channels, in configuration order.</summary>
    public IReadOnlyList<ChannelOption> Options => _options;

    public static bool IsUnavailable(string recordingChannel)
    {
        return string.Equals(recordingChannel, cUnavailableMarker, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Maps an incoming channel name. A name that already is a recording channel is accepted as well.
    /// </summary>
    public ChannelMapResult Map(string? channel)
    {
        if (string.IsNullOrWhiteSpace(channel))
        {
            return new ChannelMapResult(ChannelMapStatus.Unknown, null);
        }

        string trimmed = channel.Trim();
        if (_incomingToRecording.TryGetValue(trimmed, out string? recording))
        {
            return IsUnavailable(recording)
                ? new ChannelMapResult(ChannelMapStatus.Unavailable, null)
                : new ChannelMapResult(ChannelMapStatus.Mapped, recording);
        }

        ChannelOption? direct = _options.FirstOrDefault(o => string.Equals(o.RecordingChannel, trimmed, StringComparison.OrdinalIgnoreCase));
        return direct is not null
            ? new ChannelMapResult(ChannelMapStatus.Mapped, direct.RecordingChannel)
            : new ChannelMapResult(ChannelMapStatus.Unknown, null);
    }
}
