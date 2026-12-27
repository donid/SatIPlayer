using System.Globalization;

namespace SatIpRecordingScheduler.Services;

/// <summary>
/// Parses URL query values used to pre-fill the form.
/// </summary>
public static class QueryValueParser
{
    private static readonly string[] cDateTimeFormats =
    [
        "yyyy-MM-ddTHH:mm",
        "yyyy-MM-ddTHH:mm:ss",
        "yyyy-MM-dd HH:mm",
        "yyyy-MM-dd HH:mm:ss",
        "dd.MM.yyyy HH:mm",
        "dd.MM.yyyy HH:mm:ss",
        "yyyyMMddHHmm",
        "yyyyMMddHHmmss",
    ];

    public static DateTime? ParseDateTime(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (DateTime.TryParseExact(value.Trim(), cDateTimeFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime result))
        {
            return result;
        }

        return null;
    }

    public static int? ParseMinutes(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (int.TryParse(value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int minutes) && minutes >= 0)
        {
            return minutes;
        }

        return null;
    }
}
