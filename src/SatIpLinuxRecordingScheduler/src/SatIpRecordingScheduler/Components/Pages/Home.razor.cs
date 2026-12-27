using System.Reflection;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Options;
using Microsoft.JSInterop;
using Radzen;
using Radzen.Blazor;
using SatIpRecordingScheduler.Models;
using SatIpRecordingScheduler.Options;
using SatIpRecordingScheduler.Services;

namespace SatIpRecordingScheduler.Components.Pages;

public partial class Home
{
    private const int cDefaultDurationMinutes = 60;
    private const int cStartRoundingMinutes = 5;
    private const int cScrollAttempts = 20;
    private const int cScrollRetryMilliseconds = 100;
    private const string cDraftAttribute = "data-draft";
    private const int cTimeStepMinutes = 1;
    private const int cMaxDurationMinutes = 1440;
    private const int cMaxMarginMinutes = 240;
    private const string cDraftSlotBackground = "rgba(240, 160, 48, 0.12)";
    private const string cTodaySlotBackground = "rgba(25, 118, 210, 0.07)";
    private const string cCurrentTimeColor = "#d32f2f";
    private static readonly TimeSpan cClockInterval = TimeSpan.FromMinutes(1);

    /// <summary>Version from the .csproj (&lt;Version&gt;), without the source revision suffix.</summary>
    private static readonly string cAppVersion = GetAppVersion();

    private RecordingDraft _draft = new();
    private RadzenScheduler<SchedulerItem>? _scheduler;
    private IReadOnlyList<ScheduledRecording> _recordings = [];
    private List<SchedulerItem> _items = [];
    private IReadOnlyList<RecordingWarning> _warnings = [];
    private ChannelMapResult? _incomingChannelResult;
    private string _outFileName = string.Empty;
    private DateTime _schedulerDate = DateTime.Today;
    private bool _isBusy;
    private int _durationTextKey;
    private System.Threading.Timer? _clockTimer;
    private DotNetObjectReference<Home>? _selfReference;
    private IReadOnlyList<string> _profileSuggestions = [];

    /// <summary>Set when the start from the URL was in the past and has been moved; cleared when the user changes the start.</summary>
    private RecordingWarning? _startAdjustedWarning;

    [Inject]
    private ChannelMappingService ChannelMapping { get; set; } = default!;

    [Inject]
    private RecordingParamsRepository Repository { get; set; } = default!;

    [Inject]
    private RecordingHelperRunner HelperRunner { get; set; } = default!;

    [Inject]
    private IOptions<SchedulerOptions> Options { get; set; } = default!;

    [Inject]
    private DialogService DialogService { get; set; } = default!;

    [Inject]
    private NotificationService NotificationService { get; set; } = default!;

    [Inject]
    private ILogger<Home> Logger { get; set; } = default!;

    [Inject]
    private IJSRuntime JS { get; set; } = default!;

    // URL query parameters: they only pre-fill the form.
    [SupplyParameterFromQuery(Name = "title")]
    public string? QueryTitle { get; set; }

    [SupplyParameterFromQuery(Name = "channel")]
    public string? QueryChannel { get; set; }

    [SupplyParameterFromQuery(Name = "start")]
    public string? QueryStart { get; set; }

    /// <summary>Programme length in minutes, without safety margins.</summary>
    [SupplyParameterFromQuery(Name = "durationMinutes")]
    public string? QueryDurationMinutes { get; set; }

    [SupplyParameterFromQuery(Name = "marginStart")]
    public string? QueryMarginStart { get; set; }

    [SupplyParameterFromQuery(Name = "marginEnd")]
    public string? QueryMarginEnd { get; set; }

    [SupplyParameterFromQuery(Name = "outputProfile")]
    public string? QueryOutputProfile { get; set; }

    private bool HasBlockingWarnings => _warnings.Any(w => w.IsBlocking);

    private string DurationText => DurationFormatter.Format(_draft.ProgramDurationMinutes);

    protected override void OnInitialized()
    {
        // URL start and durationMinutes describe the programme; the form shows recording times including the safety margins.
        int marginStart = QueryValueParser.ParseMinutes(QueryMarginStart) ?? Options.Value.DefaultSafetyMarginStart;
        int marginEnd = QueryValueParser.ParseMinutes(QueryMarginEnd) ?? Options.Value.DefaultSafetyMarginEnd;
        DateTime programStart = QueryValueParser.ParseDateTime(QueryStart)
            ?? RoundUp(DateTime.Now.AddMinutes(marginStart), cStartRoundingMinutes);
        int? durationMinutes = QueryValueParser.ParseMinutes(QueryDurationMinutes);
        DateTime programEnd = programStart.AddMinutes(durationMinutes is > 0 ? durationMinutes.Value : cDefaultDurationMinutes);

        _draft = RecordingDraft.FromProgram(programStart, programEnd, marginStart, marginEnd);
        _draft.Title = QueryTitle?.Trim() ?? string.Empty;
        _draft.IncomingChannel = QueryChannel?.Trim() ?? string.Empty;
        // outputProfile= (present but empty) clears the profile; a missing parameter keeps the default.
        _draft.OutputProfile = QueryOutputProfile?.Trim() ?? Options.Value.OutputProfileDefault;
        _profileSuggestions = Options.Value.OutputProfiles;

        DateTime? originalStart = _draft.MoveStartOutOfPast(DateTime.Now);
        if (originalStart is not null)
        {
            _startAdjustedWarning = new RecordingWarning(
                $"Start {originalStart:dd.MM.yyyy HH:mm} was in the past and has been moved to {_draft.Start:HH:mm}.", false);
        }

        if (!string.IsNullOrEmpty(_draft.IncomingChannel))
        {
            _incomingChannelResult = ChannelMapping.Map(_draft.IncomingChannel);
            _draft.RecordingChannel = _incomingChannelResult.RecordingChannel;
        }

        _schedulerDate = _draft.Start.Date;
        Repository.Changed += OnRecordingsChanged;
        ReloadRecordings();

        // First tick right after the next full minute, then every minute.
        DateTime now = DateTime.Now;
        TimeSpan untilNextMinute = TimeSpan.FromMinutes(1) - TimeSpan.FromTicks(now.TimeOfDay.Ticks % TimeSpan.TicksPerMinute);
        _clockTimer = new System.Threading.Timer(OnClockTick, null, untilNextMinute, cClockInterval);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            await AttachTimeSteppersAsync();
            await ScrollDraftIntoViewAsync();
        }
    }

    /// <summary>Lets arrow up/down and the mouse wheel step Start and End while the field has the focus.</summary>
    private async Task AttachTimeSteppersAsync()
    {
        _selfReference = DotNetObjectReference.Create(this);
        try
        {
            await JS.InvokeVoidAsync("satIpScheduler.attachTimeSteppers", _selfReference);
        }
        catch (JSDisconnectedException)
        {
            // Circuit closed during the first render: nothing to attach.
        }
    }

    /// <summary>Called from app.js for arrow keys and mouse wheel in the Start/End fields.</summary>
    [JSInvokable]
    public void StepTime(string field, int steps)
    {
        switch (field)
        {
            case "start":
                StepStart(steps);
                break;
            case "end":
                StepEnd(steps);
                break;
            case "duration":
                OnDurationChanged(Math.Min(cMaxDurationMinutes, _draft.ProgramDurationMinutes + steps));
                break;
            case "marginStart":
                OnMarginStartChanged(Math.Min(cMaxMarginMinutes, _draft.MarginStartMinutes + steps));
                break;
            case "marginEnd":
                OnMarginEndChanged(Math.Min(cMaxMarginMinutes, _draft.MarginEndMinutes + steps));
                break;
            default:
                return;
        }

        StateHasChanged();
    }

    private void StepStart(int steps)
    {
        OnStartChanged(_draft.Start.AddMinutes(steps * cTimeStepMinutes));
    }

    private void StepEnd(int steps)
    {
        OnEndChanged(_draft.End.AddMinutes(steps * cTimeStepMinutes));
    }

    private static string StepTitle(string direction, string key)
    {
        string unit = cTimeStepMinutes == 1 ? "minute" : "minutes";
        return $"{cTimeStepMinutes} {unit} {direction} (also {key} or mouse wheel in the field)";
    }

    /// <summary>
    /// Scrolls the scheduler so the new task is visible. The scheduler renders its appointments
    /// after it has measured itself, so retry briefly until the draft element exists.
    /// </summary>
    private async Task ScrollDraftIntoViewAsync()
    {
        try
        {
            for (int attempt = 0; attempt < cScrollAttempts; attempt++)
            {
                bool scrolled = await JS.InvokeAsync<bool>("satIpScheduler.scrollIntoView", $"[{cDraftAttribute}]");
                if (scrolled)
                {
                    return;
                }

                await Task.Delay(cScrollRetryMilliseconds);
            }
        }
        catch (JSDisconnectedException)
        {
            // Circuit closed before scrolling finished: nothing to do.
        }
    }

    public void Dispose()
    {
        Repository.Changed -= OnRecordingsChanged;
        _clockTimer?.Dispose();
        _selfReference?.Dispose();
    }

    private static string GetAppVersion()
    {
        string? version = typeof(Home).Assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        if (string.IsNullOrEmpty(version))
        {
            return typeof(Home).Assembly.GetName().Version?.ToString(3) ?? "?";
        }

        int plusIndex = version.IndexOf('+');
        return plusIndex >= 0 ? version[..plusIndex] : version;
    }

    private static DateTime RoundUp(DateTime value, int minutes)
    {
        DateTime truncated = new(value.Year, value.Month, value.Day, value.Hour, value.Minute, 0, value.Kind);
        int remainder = truncated.Minute % minutes;
        return remainder == 0 ? truncated : truncated.AddMinutes(minutes - remainder);
    }

    private void OnRecordingsChanged()
    {
        _ = InvokeAsync(() =>
        {
            ReloadRecordings();
            StateHasChanged();
        });
    }

    private void ReloadRecordings()
    {
        _recordings = Repository.GetAll();
        Refresh();
    }

    /// <summary>Recomputes file name, warnings and scheduler items from the current draft.</summary>
    private void Refresh()
    {
        _outFileName = FileNameSanitizer.Sanitize(_draft.Title, Options.Value.OutputFileExtension);
        IReadOnlyList<RecordingWarning> warnings = RecordingValidator.Validate(_draft, _outFileName, _recordings, _incomingChannelResult, DateTime.Now);
        _warnings = _startAdjustedWarning is null ? warnings : [_startAdjustedWarning, .. warnings];

        List<SchedulerItem> items = _recordings
            .Select(r => new SchedulerItem
            {
                Start = r.Start,
                End = r.End,
                Text = $"{Path.GetFileNameWithoutExtension(r.OutFileName)} | {r.ChannelName}",
                Recording = r,
            })
            .ToList();

        if (_draft.End > _draft.Start)
        {
            string title = string.IsNullOrWhiteSpace(_draft.Title) ? "(no title)" : _draft.Title;
            items.Add(new SchedulerItem
            {
                Start = _draft.Start,
                End = _draft.End,
                Text = $"NEW: {title} | {_draft.RecordingChannel ?? "?"}",
            });
        }

        _items = items;
    }

    private void OnStartChanged(DateTime value)
    {
        _draft.MoveStart(value);
        _startAdjustedWarning = null;
        Refresh();
    }

    private void OnEndChanged(DateTime value)
    {
        _draft.End = value;
        Refresh();
    }

    private void OnDurationChanged(int minutes)
    {
        _draft.SetProgramDuration(Math.Max(1, minutes));
        Refresh();
    }

    private void OnDurationTextChanged(string text)
    {
        if (DurationFormatter.TryParse(text, out int minutes) && minutes > 0)
        {
            _draft.SetProgramDuration(minutes);
        }

        // Re-create the text box so invalid input is replaced by the current value.
        _durationTextKey++;
        Refresh();
    }

    private void OnMarginStartChanged(int minutes)
    {
        _draft.SetMarginStart(Math.Max(0, minutes));
        _startAdjustedWarning = null;
        Refresh();
    }

    private void OnMarginEndChanged(int minutes)
    {
        _draft.SetMarginEnd(Math.Max(0, minutes));
        Refresh();
    }

    /// <summary>Dropdown arrow of the profile box: opens the list with all profiles, whatever was typed.</summary>
    private async Task ShowAllProfilesAsync()
    {
        _profileSuggestions = Options.Value.OutputProfiles;
        StateHasChanged();
        try
        {
            await JS.InvokeVoidAsync("satIpScheduler.openAutoComplete", "#outputProfile");
        }
        catch (JSDisconnectedException)
        {
            // Circuit closed: nothing to open.
        }
    }

    /// <summary>
    /// Suggestions for the profile box: all profiles while the text is empty or exactly one of them
    /// (so the whole list shows when the box opens), otherwise the profiles containing the text.
    /// </summary>
    private void OnProfileLoadData(LoadDataArgs args)
    {
        List<string> profiles = Options.Value.OutputProfiles;
        string filter = args.Filter?.Trim() ?? string.Empty;
        bool showAll = filter.Length == 0 || profiles.Contains(filter, StringComparer.OrdinalIgnoreCase);
        _profileSuggestions = showAll
            ? profiles
            : profiles.Where(p => p.Contains(filter, StringComparison.OrdinalIgnoreCase)).ToList();
    }

    private void OnCalendarChanged(DateTime value)
    {
        _schedulerDate = value.Date;
    }

    private void OnSlotSelect(SchedulerSlotSelectEventArgs args)
    {
        bool isMonthView = args.View is RadzenMonthView;
        DateTime start = isMonthView ? args.Start.Date + _draft.Start.TimeOfDay : args.Start;
        OnStartChanged(start);
    }

    private async Task OnAppointmentSelectAsync(SchedulerAppointmentSelectEventArgs<SchedulerItem> args)
    {
        ScheduledRecording? recording = args.Data?.Recording;
        if (recording is null)
        {
            return;
        }

        object? result = await DialogService.OpenAsync<RecordingDetailsDialog>(
            "Scheduled recording",
            new Dictionary<string, object?> { [nameof(RecordingDetailsDialog.Recording)] = recording },
            new DialogOptions { Width = "520px" });

        if (result is true)
        {
            DeleteRecording(recording);
        }
    }

    private void DeleteRecording(ScheduledRecording recording)
    {
        try
        {
            Repository.Delete(recording);
            NotificationService.Notify(NotificationSeverity.Success, "Recording deleted", recording.OutFileName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            Logger.LogError(ex, "Deleting {File} failed", recording.ParamsFilePath);
            NotificationService.Notify(NotificationSeverity.Error, "Delete failed", ex.Message);
        }

        ReloadRecordings();
    }

    private async Task CreateTaskAsync()
    {
        Refresh();
        if (HasBlockingWarnings)
        {
            return;
        }

        _isBusy = true;
        try
        {
            HelperResult result = await HelperRunner.RunAsync(_draft, _outFileName);
            if (result.Success)
            {
                NotificationService.Notify(NotificationSeverity.Success, "Task created",
                    $"{_draft.RecordingChannel}, {_draft.Start:dd.MM.yyyy HH:mm}, {_draft.RecordingMinutes} min, {_outFileName}");
            }
            else
            {
                string details = string.IsNullOrWhiteSpace(result.Error) ? result.Output : result.Error;
                NotificationService.Notify(NotificationSeverity.Error,
                    result.ExitCode is null ? "Helper failed" : $"Helper failed (exit code {result.ExitCode})",
                    details, TimeSpan.FromSeconds(15));
            }
        }
        finally
        {
            _isBusy = false;
        }

        Repository.NotifyChanged();
        ReloadRecordings();
    }

    private void OnAppointmentRender(SchedulerAppointmentRenderEventArgs<SchedulerItem> args)
    {
        SchedulerItem? item = args.Data;
        if (item is null)
        {
            return;
        }

        if (item.IsDraft)
        {
            args.Attributes[cDraftAttribute] = "true";
        }

        args.Attributes["style"] = item.IsDraft
            ? "background: #f0a030; color: #000; border: 2px dashed #8a5400;"
            : "background: #4a7fc1; color: #fff;";
        args.Attributes["title"] = item.IsDraft
            ? $"New recording {item.Start:HH:mm} – {item.End:HH:mm} (incl. safety margins)"
            : $"{item.Text}\n{item.Start:dd.MM.yyyy HH:mm} – {item.End:HH:mm}";
    }

    private void OnSlotRender(SchedulerSlotRenderEventArgs args)
    {
        DateTime now = DateTime.Now;
        bool isMonthView = args.View is RadzenMonthView;
        List<string> styles = [];

        if (!isMonthView && args.Start < _draft.End && _draft.Start < args.End)
        {
            styles.Add($"background: {cDraftSlotBackground}");
        }
        else if (args.Start.Date == now.Date)
        {
            styles.Add($"background: {cTodaySlotBackground}");
        }

        if (!isMonthView && args.Start <= now && now < args.End)
        {
            styles.Add($"box-shadow: inset 0 0 0 1px {cCurrentTimeColor}");
        }

        if (styles.Count > 0)
        {
            args.Attributes["style"] = string.Join("; ", styles) + ";";
        }
    }

    /// <summary>Re-renders once a minute so the today and current-time marks follow the clock.</summary>
    private void OnClockTick(object? state)
    {
        _ = InvokeAsync(StateHasChanged);
    }
}
