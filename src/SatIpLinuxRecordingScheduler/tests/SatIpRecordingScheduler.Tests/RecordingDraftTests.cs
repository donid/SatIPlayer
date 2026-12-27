using SatIpRecordingScheduler.Models;
using SatIpRecordingScheduler.Services;

namespace SatIpRecordingScheduler.Tests;

public class RecordingDraftTests
{
    /// <summary>Programme 20:05 - 22:45 with 10 min margins: recording 19:55 - 22:55.</summary>
    private static RecordingDraft CreateDraft()
    {
        RecordingDraft draft = RecordingDraft.FromProgram(
            new DateTime(2026, 12, 23, 20, 5, 0), new DateTime(2026, 12, 23, 22, 45, 0), 10, 10);
        draft.Title = "Wonka";
        draft.RecordingChannel = "7. Vox";
        draft.OutputProfile = "mp4_h264_crf_40percent";
        return draft;
    }

    [Fact]
    public void FromProgram_StartAndEndIncludeMargins()
    {
        RecordingDraft draft = CreateDraft();

        Assert.Equal(new DateTime(2026, 12, 23, 19, 55, 0), draft.Start);
        Assert.Equal(new DateTime(2026, 12, 23, 22, 55, 0), draft.End);
        Assert.Equal(160, draft.ProgramDurationMinutes);
        Assert.Equal(180, draft.RecordingMinutes);
    }

    [Fact]
    public void SetMargins_KeepProgramTimes()
    {
        RecordingDraft draft = CreateDraft();

        draft.SetMarginStart(5);
        draft.SetMarginEnd(20);

        Assert.Equal(new DateTime(2026, 12, 23, 20, 0, 0), draft.Start);
        Assert.Equal(new DateTime(2026, 12, 23, 23, 5, 0), draft.End);
        Assert.Equal(160, draft.ProgramDurationMinutes);
    }

    [Fact]
    public void SetProgramDuration_MovesEnd()
    {
        RecordingDraft draft = CreateDraft();

        draft.SetProgramDuration(60);

        Assert.Equal(new DateTime(2026, 12, 23, 21, 15, 0), draft.End);
        Assert.Equal(80, draft.RecordingMinutes);
    }

    [Fact]
    public void MoveStart_KeepsRecordingLength()
    {
        RecordingDraft draft = CreateDraft();

        draft.MoveStart(new DateTime(2026, 12, 24, 10, 0, 0));

        Assert.Equal(new DateTime(2026, 12, 24, 13, 0, 0), draft.End);
        Assert.Equal(160, draft.ProgramDurationMinutes);
    }

    [Theory]
    [InlineData(20, 51, 20, 20, 53)]
    [InlineData(20, 51, 0, 20, 52)]
    [InlineData(23, 59, 30, 0, 1)]
    public void MoveStartOutOfPast_MovesToNowPlusOneMinuteRoundedUp(int hour, int minute, int second, int expectedHour, int expectedMinute)
    {
        RecordingDraft draft = CreateDraft();
        DateTime now = new DateTime(2026, 12, 23, hour, minute, second).AddMilliseconds(second == 0 ? 0 : 1);
        DateTime originalEnd = draft.End;

        DateTime? original = draft.MoveStartOutOfPast(now);

        Assert.Equal(new DateTime(2026, 12, 23, 19, 55, 0), original);
        Assert.Equal(expectedHour, draft.Start.Hour);
        Assert.Equal(expectedMinute, draft.Start.Minute);
        Assert.Equal(0, draft.Start.Second);
        Assert.True(draft.Start > now);
        Assert.Equal(originalEnd, draft.End);
    }

    [Fact]
    public void MoveStartOutOfPast_KeepsFutureStart()
    {
        RecordingDraft draft = CreateDraft();

        Assert.Null(draft.MoveStartOutOfPast(new DateTime(2026, 12, 23, 19, 0, 0)));
        Assert.Equal(new DateTime(2026, 12, 23, 19, 55, 0), draft.Start);
    }

    [Fact]
    public void BuildArguments_UsesRecordingStartAndLength()
    {
        IReadOnlyList<string> arguments = RecordingHelperRunner.BuildArguments(CreateDraft(), "Wonka.mp4");

        Assert.Equal(["7. Vox", "2026-12-23 19:55", "180", "Wonka.mp4", "mp4_h264_crf_40percent"], arguments);
    }

    [Fact]
    public void Validate_NoWarningsForValidDraft()
    {
        RecordingDraft draft = CreateDraft();

        IReadOnlyList<RecordingWarning> warnings = RecordingValidator.Validate(draft, "Wonka.mp4", [], null, new DateTime(2026, 12, 23, 12, 0, 0));

        Assert.Empty(warnings);
    }

    [Fact]
    public void Validate_ReportsOverlapAndDuplicateFileName()
    {
        RecordingDraft draft = CreateDraft();
        ScheduledRecording existing = new("id", "/tmp/x/vlcrecordparams_id.txt", "2. ZDF HD", "Wonka.mp4",
            new DateTime(2026, 12, 23, 22, 50, 0), TimeSpan.FromMinutes(30));

        IReadOnlyList<RecordingWarning> warnings = RecordingValidator.Validate(draft, "Wonka.mp4", [existing], null, new DateTime(2026, 12, 23, 12, 0, 0));

        Assert.Contains(warnings, w => w.IsBlocking && w.Text.Contains("already used"));
        Assert.Contains(warnings, w => !w.IsBlocking && w.Text.StartsWith("Overlaps"));
    }

    [Fact]
    public void Validate_BlocksWithoutChannelAndTitle()
    {
        RecordingDraft draft = CreateDraft();
        draft.Title = " ";
        draft.RecordingChannel = null;
        draft.IncomingChannel = "N24";

        IReadOnlyList<RecordingWarning> warnings = RecordingValidator.Validate(draft, "recording.mp4", [],
            new ChannelMapResult(ChannelMapStatus.Unavailable, null), new DateTime(2026, 12, 23, 12, 0, 0));

        Assert.Equal(3, warnings.Count);
        Assert.Equal(2, warnings.Count(w => w.IsBlocking));
    }

    [Fact]
    public void Validate_WarnsWithoutBlockingWhenOutputProfileIsEmpty()
    {
        RecordingDraft draft = CreateDraft();
        draft.OutputProfile = " ";

        IReadOnlyList<RecordingWarning> warnings = RecordingValidator.Validate(draft, "Wonka.mp4", [], null,
            new DateTime(2026, 12, 23, 12, 0, 0));

        RecordingWarning warning = Assert.Single(warnings);
        Assert.False(warning.IsBlocking);
        Assert.Equal("Output profile is empty.", warning.Text);
    }

    [Fact]
    public void BuildArguments_TrimsCustomOutputProfile()
    {
        RecordingDraft draft = CreateDraft();
        draft.OutputProfile = " my_profile ";

        IReadOnlyList<string> arguments = RecordingHelperRunner.BuildArguments(draft, "Wonka.mp4");

        Assert.Equal("my_profile", arguments[^1]);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void BuildArguments_OmitsEmptyOutputProfile(string profile)
    {
        RecordingDraft draft = CreateDraft();
        draft.OutputProfile = profile;

        IReadOnlyList<string> arguments = RecordingHelperRunner.BuildArguments(draft, "Wonka.mp4");

        Assert.Equal(["7. Vox", "2026-12-23 19:55", "180", "Wonka.mp4"], arguments);
    }

    [Fact]
    public void Validate_StartInPastUsesRecordingStart()
    {
        RecordingDraft draft = CreateDraft();
        DateTime now = new(2026, 12, 23, 20, 0, 0);

        RecordingWarning warning = Assert.Single(RecordingValidator.Validate(draft, "Wonka.mp4", [], null, now));
        Assert.False(warning.IsBlocking);
        Assert.Equal("Recording start is in the past.", warning.Text);

        draft.MoveStart(new DateTime(2026, 12, 23, 20, 0, 0));
        Assert.Empty(RecordingValidator.Validate(draft, "Wonka.mp4", [], null, now));
    }

    [Fact]
    public void Validate_BlocksWhenMarginsExceedRecording()
    {
        RecordingDraft draft = CreateDraft();
        draft.End = draft.Start.AddMinutes(15);

        Assert.Contains(RecordingValidator.Validate(draft, "Wonka.mp4", [], null, new DateTime(2026, 12, 23, 12, 0, 0)),
            w => w.IsBlocking && w.Text.StartsWith("Duration"));
    }

    [Theory]
    [InlineData("2026-12-23T20:05", 2026, 12, 23, 20, 5)]
    [InlineData("2026-12-23 20:05", 2026, 12, 23, 20, 5)]
    [InlineData("23.12.2026 20:05", 2026, 12, 23, 20, 5)]
    [InlineData("202612232005", 2026, 12, 23, 20, 5)]
    public void QueryValueParser_ParsesDateFormats(string value, int year, int month, int day, int hour, int minute)
    {
        Assert.Equal(new DateTime(year, month, day, hour, minute, 0), QueryValueParser.ParseDateTime(value));
    }
}
