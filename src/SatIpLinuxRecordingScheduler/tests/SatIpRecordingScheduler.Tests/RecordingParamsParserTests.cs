using SatIpRecordingScheduler.Models;
using SatIpRecordingScheduler.Services;

namespace SatIpRecordingScheduler.Tests;

public class RecordingParamsParserTests
{
    private const string cPath = "/tmp/SatIpLinuxRecordingHelper/vlcrecordparams_e64125aa-3342-4b22-beb3-4316eeddc68e.txt";

    [Fact]
    public void Parse_ReadsKnownKeysAndIgnoresOthers()
    {
        string[] lines =
        [
            "CHANNELNAME=\"6. Pro Sieben\"",
            "SOMETHINGELSE=\"x\"",
            "OUTFILENAME=\"pro7test2.mp4\"",
            "STARTDATETIME=\"2026-12-23 19:10\"",
            "RECORDINGTIMESECONDS=360",
        ];

        ScheduledRecording? recording = RecordingParamsParser.Parse(cPath, lines);

        Assert.NotNull(recording);
        Assert.Equal("e64125aa-3342-4b22-beb3-4316eeddc68e", recording.Id);
        Assert.Equal("6. Pro Sieben", recording.ChannelName);
        Assert.Equal("pro7test2.mp4", recording.OutFileName);
        Assert.Equal(new DateTime(2026, 12, 23, 19, 10, 0), recording.Start);
        Assert.Equal(new DateTime(2026, 12, 23, 19, 16, 0), recording.End);
    }

    [Theory]
    [InlineData("STARTDATETIME=\"garbage\"")]
    [InlineData("STARTDATETIME=")]
    public void Parse_ReturnsNullForInvalidStart(string startLine)
    {
        string[] lines = ["CHANNELNAME=\"ZDF\"", startLine, "RECORDINGTIMESECONDS=60"];

        Assert.Null(RecordingParamsParser.Parse(cPath, lines));
    }

    [Fact]
    public void Parse_ReturnsNullWhenDurationMissing()
    {
        string[] lines = ["CHANNELNAME=\"ZDF\"", "STARTDATETIME=\"2026-12-23 19:10\""];

        Assert.Null(RecordingParamsParser.Parse(cPath, lines));
    }
}
