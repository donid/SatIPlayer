using SatIpRecordingScheduler.Services;

namespace SatIpRecordingScheduler.Tests;

public class DurationFormatterTests
{
    [Theory]
    [InlineData(140, "02:20")]
    [InlineData(5, "00:05")]
    [InlineData(-3, "00:00")]
    public void Format_ReturnsHoursAndMinutes(int minutes, string expected)
    {
        Assert.Equal(expected, DurationFormatter.Format(minutes));
    }

    [Theory]
    [InlineData("02:20", 140)]
    [InlineData("2:20", 140)]
    [InlineData(" 1:05 ", 65)]
    [InlineData("0:45", 45)]
    public void TryParse_AcceptsHoursAndMinutes(string text, int expected)
    {
        Assert.True(DurationFormatter.TryParse(text, out int minutes));
        Assert.Equal(expected, minutes);
    }

    [Theory]
    [InlineData("1:75")]
    [InlineData("abc")]
    [InlineData("120")]
    [InlineData("-1:00")]
    [InlineData("")]
    [InlineData(null)]
    public void TryParse_RejectsInvalidText(string? text)
    {
        Assert.False(DurationFormatter.TryParse(text, out _));
    }
}
