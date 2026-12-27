namespace SatIpRecordingScheduler.Options;

/// <summary>
/// Settings bound from the root of appsettings.json.
/// </summary>
public sealed class SchedulerOptions
{
    /// <summary>Path of the helper that schedules a recording (relative paths are resolved against <see cref="HelperWorkingDirectory"/>).</summary>
    public string HelperPath { get; set; } = "./SatIpLinuxRecordingHelper";

    /// <summary>Working directory for the helper. Empty means the application directory.</summary>
    public string HelperWorkingDirectory { get; set; } = string.Empty;

    /// <summary>Maximum time to wait for the helper to finish.</summary>
    public int HelperTimeoutSeconds { get; set; } = 30;

    /// <summary>Directory that contains the vlcrecordparams_*.txt files of scheduled recordings.</summary>
    public string ParamsDirectory { get; set; } = "/tmp/SatIpLinuxRecordingHelper/";

    /// <summary>Extension of the recording output file, e.g. ".mp4".</summary>
    public string OutputFileExtension { get; set; } = ".mp4";

    /// <summary>Output profile preselected in the form; passed to the helper as its last argument.</summary>
    public string OutputProfileDefault { get; set; } = string.Empty;

    /// <summary>Output profiles offered in the form. Any other text can be typed as well.</summary>
    public List<string> OutputProfiles { get; set; } = [];

    /// <summary>Default safety margin in minutes before the programme start.</summary>
    public int DefaultSafetyMarginStart { get; set; } = 10;

    /// <summary>Default safety margin in minutes after the programme end.</summary>
    public int DefaultSafetyMarginEnd { get; set; } = 10;

    /// <summary>Culture used to display dates, e.g. "de-DE".</summary>
    public string Culture { get; set; } = "de-DE";

    /// <summary>Entries "incoming channel name;recording channel name".</summary>
    public List<string> SatIpChannelMapping { get; set; } = [];
}
