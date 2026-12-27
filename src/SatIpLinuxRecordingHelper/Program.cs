using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;

namespace SatIpLinuxRecordingHelper;

internal class Program
{

	private static void Main(string[] args)
	{
		Console.WriteLine($"SatIpLinuxRecordingHelper V1.0.6");

		if (args.Length < 3)
		{
			Console.WriteLine("Usage: SatIpLinuxRecordingHelper M3U_ChannelName RecordingStartDateTime RecordingTimeInMinutes Filename [OutputProfileId]");
			return;
		}

		if (DateTime.TryParse(args[1], out DateTime recordingStartDateTime) == false)
		{
			Console.WriteLine("RecordingStartDateTime is not a DateTime");
			return;
		}

		if (int.TryParse(args[2], out int recordingTimeInMinutes) == false)
		{
			Console.WriteLine("RecordingTimeInMinutes is not an integer");
			return;
		}

		if (recordingTimeInMinutes < 1)
		{
			Console.WriteLine("RecordingTimeInMinutes is to small");
			return;
		}

		string executableDirectory = AppDomain.CurrentDomain.BaseDirectory;// oder AppContext.BaseDirectory??

		IConfiguration configuration = new ConfigurationBuilder().SetBasePath(executableDirectory)
				.AddJsonFile("appsettings.json", optional: false, reloadOnChange: false).Build();

		Config? config = configuration.GetSection("SatIpLinuxRecordingHelperConfig").Get<Config>();
		if (config == null)
		{
			Console.WriteLine("SatIpLinuxRecordingHelperConfig does not convert to type 'Config'");
			return;
		}

		DateTime endTime = recordingStartDateTime + TimeSpan.FromMinutes(recordingTimeInMinutes);

		string targetFilename = args[3];
		string outfilePath = Path.Combine(config.RecordingTargetFolder, targetFilename);
		Console.WriteLine($"Using outfilePath: {outfilePath}");

		if (!config.OutputProfiles.Any())
		{
			Console.WriteLine("SatIpLinuxRecordingHelperConfig does not contain an OutputProfile");
			return;
		}
		string wantedOutputProfileId = args.Length >= 5 ? args[4] : "";
		OutputProfile activeOutputProfile = config.OutputProfiles.FirstOrDefault(i => string.Compare(i.Id, wantedOutputProfileId, true) == 0) ?? config.OutputProfiles[0];
		Console.WriteLine($"Using OutputProfile: {activeOutputProfile.Id}");
		string fullOutParam = activeOutputProfile.Template.Replace("$$OUTFILE$$", outfilePath);

		string vlcRecordBashFilePath = Path.Combine(executableDirectory, "vlcrecord.sh");
		if (!File.Exists(vlcRecordBashFilePath))
		{
			Console.WriteLine($"File not found:'{vlcRecordBashFilePath}'");
			return;
		}

		const string favoritesJsonFileName = "satip_favorites.json";
		string favoritesFilePath = Path.Combine(executableDirectory, favoritesJsonFileName);
		if (!File.Exists(favoritesFilePath))
		{
			Console.WriteLine($"Favorites-Json File not found: '{favoritesFilePath}'");
			return;
		}
		string json = File.ReadAllText(favoritesFilePath);
		List<ChannelInfo>? favoriteChannels = JsonSerializer.Deserialize<List<ChannelInfo>>(json);
		if (favoriteChannels == null)
		{
			Console.WriteLine("Cannot deserialize favorites file");
			return;
		}

		string wantedM3uChannelName = args[0];
		ChannelInfo? foundChannel = favoriteChannels.FirstOrDefault(i => i.Name == wantedM3uChannelName);
		if (foundChannel == null)
		{
			Console.WriteLine("Channel not found in favorite channels");
			return;
		}
		Console.WriteLine($"Using Channel: {foundChannel.Name}");


		string uniqueFilenamePart = Guid.NewGuid().ToString();
		string paramsFileName = $"vlcrecordparams_{uniqueFilenamePart}.txt";

		// this would create something like "SatIpLinuxRecordingHelperZaGJE8"
		// DirectoryInfo paramsFileDirectoryInfo = Directory.CreateTempSubdirectory("SatIpLinuxRecordingHelper");
		// string paramsFileDirectory = paramsFileDirectoryInfo.FullName;
		string paramsFileDirectory = Path.Combine(Path.GetTempPath(), "SatIpLinuxRecordingHelper");
		if (!Directory.Exists(paramsFileDirectory))
		{
			Directory.CreateDirectory(paramsFileDirectory);
		}
		string paramsFilePath = Path.Combine(paramsFileDirectory, paramsFileName);


		StringBuilder recordingParams = new();
		recordingParams.AppendLine($"RECORDINGTIMESECONDS={recordingTimeInMinutes * 60}");
		string modifiedUrl = HelpersCommon.ApplyServerNameAndFixUri(foundChannel.Url, config.SatIpServer);
		recordingParams.AppendLine($"URL=\"{modifiedUrl}\"");
		recordingParams.AppendLine($"OUTPUT=\"{fullOutParam}\"");
		// these are only needed for SatIpRecordingScheduler to display existing tasks
		recordingParams.AppendLine($"CHANNELNAME=\"{foundChannel.Name}\"");
		recordingParams.AppendLine($"OUTFILENAME=\"{targetFilename}\"");
		recordingParams.AppendLine($"STARTDATETIME=\"{recordingStartDateTime:yyyy-MM-dd HH:mm}\"");
		string recordingParamsString = recordingParams.ToString();

		File.WriteAllText(paramsFilePath, recordingParamsString);

		// command line equivalent:
		// echo '/home/.../SatIpLinuxRecordingHelper/vlcrecord.sh /tmp/SatIpLinuxRecordingHelper/vlcrecordparams_9df09c5c-631b-462e-80ba-3296bd6f1525.txt' | at -t 202612230928

		string atargs = $"-t {recordingStartDateTime:yyyyMMddHHmm}";

		string atStreamInput = $"{vlcRecordBashFilePath} {paramsFilePath}";
		Console.WriteLine("atStreamInput: " + atStreamInput);

		var process = new Process
		{
			StartInfo = new ProcessStartInfo
			{
				FileName = "at",
				Arguments = atargs,
				RedirectStandardInput = true,
				UseShellExecute = false
			}
		};
		process.Start();
		process.StandardInput.WriteLine(atStreamInput);
		process.StandardInput.Close();
		process.WaitForExit();
	}


}

// todo: copied from SatIPlayer.Common
internal class HelpersCommon
{
	// use 'satip://' instead of 'rtsp', otherwise it doesn't work if multiple streams are recorded/received !!!
	// rtsp:// works with xoro even when an other client is already recording / when using triax, vlc always plays the currently recorded stream
	// satip:// seems to always create a new stream even with triax
	private static string FixSatIpUriScheme(string url)
	{
		return url.Replace("rtsp://", "satip://");
	}

	private static string ApplyServerNameToUri(string m3uUriString, string satIpServerAndPort)
	{
		return m3uUriString.Replace(@"://sat.ip/", $@"://{satIpServerAndPort}/");
	}

	public static string ApplyServerNameAndFixUri(string m3uUriString, string satIpServerAndPort)
	{
		string tmp = ApplyServerNameToUri(m3uUriString, satIpServerAndPort);
		return FixSatIpUriScheme(tmp);
	}
}
