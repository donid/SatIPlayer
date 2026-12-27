using System.Globalization;

namespace SatIpRecordingScheduler.Services;

/// <summary>
/// Converts durations between minutes and the "hh:mm" text shown next to the duration field.
/// </summary>
public static class DurationFormatter
{
    public static string Format(int minutes)
    {
        int clamped = Math.Max(0, minutes);
        return $"{clamped / 60:00}:{clamped % 60:00}";
    }

    /// <summary>Accepts "h:mm" / "hh:mm" (minutes 0-59). Returns false for anything else.</summary>
    public static bool TryParse(string? text, out int minutes)
    {
        minutes = 0;
        string[] parts = (text ?? string.Empty).Trim().Split(':');
        if (parts.Length != 2
            || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int hours)
            || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int mins)
            || mins > 59)
        {
            return false;
        }

        minutes = hours * 60 + mins;
        return true;
    }
}
