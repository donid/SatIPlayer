using Microsoft.Extensions.Options;
using SatIpRecordingScheduler.Models;
using SatIpRecordingScheduler.Options;

namespace SatIpRecordingScheduler.Services;

/// <summary>
/// Reads the scheduled recordings from the params directory, deletes them and reports changes.
/// </summary>
public sealed class RecordingParamsRepository : IDisposable
{
    private readonly ILogger<RecordingParamsRepository> _logger;
    private readonly string _directory;
    private const int cChangeDebounceMilliseconds = 500;

    private readonly Lock _watcherLock = new();
    private readonly Timer _debounceTimer;
    private FileSystemWatcher? _watcher;

    public RecordingParamsRepository(IOptions<SchedulerOptions> options, ILogger<RecordingParamsRepository> logger)
    {
        _logger = logger;
        _directory = Path.GetFullPath(options.Value.ParamsDirectory);
        _debounceTimer = new Timer(_ => Changed?.Invoke(), null, Timeout.Infinite, Timeout.Infinite);
        EnsureWatcher();
    }

    /// <summary>Raised when a params file was created, changed or deleted.</summary>
    public event Action? Changed;

    public IReadOnlyList<ScheduledRecording> GetAll()
    {
        EnsureWatcher();
        if (!Directory.Exists(_directory))
        {
            return [];
        }

        List<ScheduledRecording> recordings = [];
        foreach (string file in Directory.EnumerateFiles(_directory, RecordingParamsParser.cFilePattern))
        {
            try
            {
                ScheduledRecording? recording = RecordingParamsParser.Parse(file, ReadLinesShared(file));
                if (recording is null)
                {
                    _logger.LogDebug("Skipping incomplete or malformed params file {File}", file);
                    continue;
                }

                recordings.Add(recording);
            }
            catch (IOException ex)
            {
                _logger.LogWarning(ex, "Could not read params file {File}", file);
            }
            catch (UnauthorizedAccessException ex)
            {
                _logger.LogWarning(ex, "No access to params file {File}", file);
            }
        }

        recordings.Sort((left, right) => left.Start.CompareTo(right.Start));
        return recordings;
    }

    /// <summary>Deletes the params file of a recording. Only files inside the params directory are touched.</summary>
    public void Delete(ScheduledRecording recording)
    {
        string fullPath = Path.GetFullPath(recording.ParamsFilePath);
        string fileName = Path.GetFileName(fullPath);
        bool isInDirectory = string.Equals(Path.GetDirectoryName(fullPath)?.TrimEnd(Path.DirectorySeparatorChar), _directory.TrimEnd(Path.DirectorySeparatorChar), StringComparison.Ordinal);
        bool hasExpectedName = fileName.StartsWith(RecordingParamsParser.cFilePrefix, StringComparison.Ordinal)
            && fileName.EndsWith(RecordingParamsParser.cFileExtension, StringComparison.Ordinal);
        if (!isInDirectory || !hasExpectedName)
        {
            throw new InvalidOperationException($"Refusing to delete '{fullPath}': not a params file in '{_directory}'.");
        }

        File.Delete(fullPath);
        _logger.LogInformation("Deleted recording {File} ({Channel}, {Start})", fullPath, recording.ChannelName, recording.Start);
        Changed?.Invoke();
    }

    /// <summary>Notifies listeners, e.g. after the helper created a new file.</summary>
    public void NotifyChanged()
    {
        Changed?.Invoke();
    }

    public void Dispose()
    {
        lock (_watcherLock)
        {
            _watcher?.Dispose();
            _watcher = null;
        }

        _debounceTimer.Dispose();
    }

    private void EnsureWatcher()
    {
        lock (_watcherLock)
        {
            if (_watcher is not null || !Directory.Exists(_directory))
            {
                return;
            }

            FileSystemWatcher watcher = new(_directory, RecordingParamsParser.cFilePattern)
            {
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size,
            };
            watcher.Created += OnFileSystemChanged;
            watcher.Changed += OnFileSystemChanged;
            watcher.Deleted += OnFileSystemChanged;
            watcher.Renamed += OnFileSystemChanged;
            watcher.EnableRaisingEvents = true;
            _watcher = watcher;
        }
    }

    /// <summary>Reads without blocking the helper, which may still be writing the file.</summary>
    private static List<string> ReadLinesShared(string file)
    {
        using FileStream stream = new(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using StreamReader reader = new(stream);
        List<string> lines = [];
        while (reader.ReadLine() is { } line)
        {
            lines.Add(line);
        }

        return lines;
    }

    private void OnFileSystemChanged(object sender, FileSystemEventArgs e)
    {
        // The helper writes a file line by line: report once it has been quiet for a moment.
        _debounceTimer.Change(cChangeDebounceMilliseconds, Timeout.Infinite);
    }
}
