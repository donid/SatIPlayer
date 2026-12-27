using SatIpRecordingScheduler.Services;

namespace SatIpRecordingScheduler.Tests;

public class FileNameSanitizerTests
{
    [Theory]
    [InlineData("Wonka", ".mp4", "Wonka.mp4")]
    [InlineData("Charlie und die Schokoladenfabrik", "mp4", "Charlie_und_die_Schokoladenfabrik.mp4")]
    [InlineData("Tatort: Wer/was? \"Folge\" 3", ".ts", "Tatort_Wer_was_Folge_3.ts")]
    [InlineData("  ../../etc/passwd ", ".mp4", "etc_passwd.mp4")]
    [InlineData("", ".mp4", "recording.mp4")]
    [InlineData(null, ".mp4", "recording.mp4")]
    public void Sanitize_ProducesSafeFileName(string? title, string extension, string expected)
    {
        Assert.Equal(expected, FileNameSanitizer.Sanitize(title, extension));
    }
}
