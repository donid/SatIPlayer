using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using Microsoft.Extensions.Options;
using SatIpRecordingScheduler.Models;
using SatIpRecordingScheduler.Options;

namespace SatIpRecordingScheduler.Services;

public sealed record HelperResult(bool Success, int? ExitCode, string Output, string Error);

/// <summary>
/// Schedules a recording by calling
/// SatIpLinuxRecordingHelper "channel" "yyyy-MM-dd HH:mm" minutes "outfile" ["profile"].
/// </summary>
public sealed class RecordingHelperRunner
{
    private readonly SchedulerOptions _options;
    private readonly ILogger<RecordingHelperRunner> _logger;

    public RecordingHelperRunner(IOptions<SchedulerOptions> options, ILogger<RecordingHelperRunner> logger)
    {
        _options = options.Value;
        _logger = logger;
    }

    /// <summary>Arguments for the helper: the recording start and length, both including the safety margins,
    /// followed by the output profile from the form as the last argument; an empty profile is left out.</summary>
    public static IReadOnlyList<string> BuildArguments(RecordingDraft draft, string outFileName)
    {
        List<string> arguments =
        [
            draft.RecordingChannel ?? string.Empty,
            draft.Start.ToString(RecordingParamsParser.cDateTimeFormat, CultureInfo.InvariantCulture),
            draft.RecordingMinutes.ToString(CultureInfo.InvariantCulture),
            outFileName,
        ];

        string outputProfile = draft.OutputProfile.Trim();
        if (outputProfile.Length > 0)
        {
            arguments.Add(outputProfile);
        }

        return arguments;
    }

    public async Task<HelperResult> RunAsync(RecordingDraft draft, string outFileName, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<string> arguments = BuildArguments(draft, outFileName);
        string workingDirectory = string.IsNullOrWhiteSpace(_options.HelperWorkingDirectory)
            ? AppContext.BaseDirectory
            : Path.GetFullPath(_options.HelperWorkingDirectory);
        string helperPath = ResolveHelperPath(_options.HelperPath, workingDirectory);

        ProcessStartInfo startInfo = new(helperPath)
        {
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        _logger.LogInformation("Starting {Helper} {Arguments}", helperPath, string.Join(" ", arguments.Select(a => $"\"{a}\"")));

        using Process process = new() { StartInfo = startInfo };
        try
        {
            process.Start();
        }
        catch (Win32Exception ex)
        {
            _logger.LogError(ex, "Could not start helper {Helper}", helperPath);
            return new HelperResult(false, null, string.Empty, $"Could not start '{helperPath}': {ex.Message}");
        }

        Task<string> outputTask = process.StandardOutput.ReadToEndAsync(cancellationToken);
        Task<string> errorTask = process.StandardError.ReadToEndAsync(cancellationToken);

        using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(Math.Max(1, _options.HelperTimeoutSeconds)));
        try
        {
            await process.WaitForExitAsync(timeout.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            _logger.LogError("Helper {Helper} timed out after {Seconds} s", helperPath, _options.HelperTimeoutSeconds);
            return new HelperResult(false, null, string.Empty, $"Helper did not finish within {_options.HelperTimeoutSeconds} s and was killed.");
        }

        string output = await outputTask;
        string error = await errorTask;
        bool success = process.ExitCode == 0;
        _logger.Log(success ? LogLevel.Information : LogLevel.Error,
            "Helper exited with {ExitCode}. stdout: {Output} stderr: {Error}", process.ExitCode, output, error);
        return new HelperResult(success, process.ExitCode, output, error);
    }

    private static string ResolveHelperPath(string helperPath, string workingDirectory)
    {
        bool hasDirectory = helperPath.Contains('/') || helperPath.Contains('\\');
        return hasDirectory && !Path.IsPathRooted(helperPath)
            ? Path.GetFullPath(Path.Combine(workingDirectory, helperPath))
            : helperPath;
    }
}
