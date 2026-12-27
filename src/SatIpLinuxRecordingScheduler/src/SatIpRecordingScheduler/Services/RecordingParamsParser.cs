using System.Globalization;
using SatIpRecordingScheduler.Models;

namespace SatIpRecordingScheduler.Services;

/// <summary>
/// Parses vlcrecordparams_*.txt files (lines KEY="value" or KEY=value).
/// </summary>
public static class RecordingParamsParser
{
    public const string cFilePrefix = "vlcrecordparams_";
    public const string cFileExtension = ".txt";
    public const string cFilePattern = cFilePrefix + "*" + cFileExtension;
    public const string cDateTimeFormat = "yyyy-MM-dd HH:mm";

    private const string cChannelKey = "CHANNELNAME";
    private const string cOutFileKey = "OUTFILENAME";
    private const string cStartKey = "STARTDATETIME";
    private const string cDurationKey = "RECORDINGTIMESECONDS";

    /// <summary>Returns null if a required value is missing or malformed.</summary>
    public static ScheduledRecording? Parse(string filePath, IEnumerable<string> lines)
    {
        Dictionary<string, string> values = new(StringComparer.OrdinalIgnoreCase);
        foreach (string rawLine in lines)
        {
            string line = rawLine.Trim();
            int separatorIndex = line.IndexOf('=');
            if (line.Length == 0 || line.StartsWith('#') || separatorIndex <= 0)
            {
                continue;
            }

            string key = line[..separatorIndex].Trim();
            string value = Unquote(line[(separatorIndex + 1)..].Trim());
            values[key] = value;
        }

        if (!values.TryGetValue(cChannelKey, out string? channel)
            || !values.TryGetValue(cStartKey, out string? startText)
            || !values.TryGetValue(cDurationKey, out string? durationText))
        {
            return null;
        }

        string[] startFormats = [cDateTimeFormat, "yyyy-MM-dd HH:mm:ss", "yyyy-MM-ddTHH:mm", "yyyy-MM-ddTHH:mm:ss"];
        if (!DateTime.TryParseExact(startText, startFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime start)
            || !int.TryParse(durationText, NumberStyles.Integer, CultureInfo.InvariantCulture, out int durationSeconds)
            || durationSeconds < 0)
        {
            return null;
        }

        values.TryGetValue(cOutFileKey, out string? outFile);
        return new ScheduledRecording(
            GetId(filePath),
            filePath,
            channel,
            outFile ?? string.Empty,
            start,
            TimeSpan.FromSeconds(durationSeconds));
    }

    public static string GetId(string filePath)
    {
        string name = Path.GetFileNameWithoutExtension(filePath);
        return name.StartsWith(cFilePrefix, StringComparison.OrdinalIgnoreCase) ? name[cFilePrefix.Length..] : name;
    }

    private static string Unquote(string value)
    {
        if (value.Length >= 2 && ((value[0] == '"' && value[^1] == '"') || (value[0] == '\'' && value[^1] == '\'')))
        {
            return value[1..^1];
        }

        return value;
    }
}
