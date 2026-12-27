using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SatIpLinuxRecordingHelper;


public record Config
{
	public string SatIpServer { get; set; } = "";
	public string RecordingTargetFolder { get; set; } = "";
	public OutputProfile[] OutputProfiles { get; set; } = [];


}

public record OutputProfile
{
	public string Id { get; set; } = "";
	public string Template { get; set; } = "";

}


public class ChannelInfo
{
	public string Name { get; set; } = "";
	public string Url { get; set; } = "";

}
