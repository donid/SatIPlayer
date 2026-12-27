using SatIpRecordingScheduler.Services;

namespace SatIpRecordingScheduler.Tests;

public class ChannelMappingServiceTests
{
    private readonly ChannelMappingService _service = new(
    [
        "VOX;7. Vox",
        "ProSieben;6. Pro Sieben",
        "Nick;Nick/Comedy Central+1",
        "N24;NICHT_VORHANDEN",
        "invalid entry",
    ]);

    [Theory]
    [InlineData("VOX", "7. Vox")]
    [InlineData("vox", "7. Vox")]
    [InlineData(" ProSieben ", "6. Pro Sieben")]
    [InlineData("7. Vox", "7. Vox")]
    public void Map_ReturnsRecordingChannel(string incoming, string expected)
    {
        ChannelMapResult result = _service.Map(incoming);

        Assert.Equal(ChannelMapStatus.Mapped, result.Status);
        Assert.Equal(expected, result.RecordingChannel);
    }

    [Fact]
    public void Map_ReportsUnavailable()
    {
        Assert.Equal(ChannelMapStatus.Unavailable, _service.Map("N24").Status);
    }

    [Fact]
    public void Map_ReportsUnknown()
    {
        Assert.Equal(ChannelMapStatus.Unknown, _service.Map("Foo TV").Status);
    }

    [Fact]
    public void Options_ExcludeUnavailableAndShowIncomingName()
    {
        Assert.Equal(["7. Vox|VOX", "6. Pro Sieben|ProSieben", "Nick/Comedy Central+1|Nick"], _service.Options.Select(o => o.Display));
    }
}
