namespace SatIpRecordingScheduler.Models;

/// <summary>
/// State of the "new recording" form.
/// <see cref="Start"/> and <see cref="End"/> are the real recording times: they include the safety margins.
/// The programme itself runs from <see cref="ProgramStart"/> to <see cref="ProgramEnd"/>.
/// </summary>
public sealed class RecordingDraft
{
    public string Title { get; set; } = string.Empty;

    /// <summary>Channel name as passed in the URL (before mapping), may be empty.</summary>
    public string IncomingChannel { get; set; } = string.Empty;

    /// <summary>Channel name passed to the recording helper.</summary>
    public string? RecordingChannel { get; set; }

    /// <summary>Output profile passed to the helper as its last argument.</summary>
    public string OutputProfile { get; set; } = string.Empty;

    /// <summary>Recording start = programme start minus start margin.</summary>
    public DateTime Start { get; set; }

    /// <summary>Recording end = programme end plus end margin.</summary>
    public DateTime End { get; set; }

    public int MarginStartMinutes { get; private set; }

    public int MarginEndMinutes { get; private set; }

    public DateTime ProgramStart => Start.AddMinutes(MarginStartMinutes);

    public DateTime ProgramEnd => End.AddMinutes(-MarginEndMinutes);

    /// <summary>Programme length without safety margins (shown as "Duration").</summary>
    public int ProgramDurationMinutes => (int)Math.Round((ProgramEnd - ProgramStart).TotalMinutes);

    /// <summary>Total recording length including both safety margins (passed to the helper).</summary>
    public int RecordingMinutes => (int)Math.Round((End - Start).TotalMinutes);

    /// <summary>Creates a draft from programme times (e.g. from the URL); margins are added around them.</summary>
    public static RecordingDraft FromProgram(DateTime programStart, DateTime programEnd, int marginStartMinutes, int marginEndMinutes)
    {
        return new RecordingDraft
        {
            Start = programStart.AddMinutes(-marginStartMinutes),
            End = programEnd.AddMinutes(marginEndMinutes),
            MarginStartMinutes = marginStartMinutes,
            MarginEndMinutes = marginEndMinutes,
        };
    }

    /// <summary>
    /// If the recording start lies before <paramref name="now"/>, moves it to now plus one minute,
    /// rounded up to the next full minute. The recording end stays unchanged.
    /// </summary>
    /// <returns>The original start if it was moved, otherwise null.</returns>
    public DateTime? MoveStartOutOfPast(DateTime now)
    {
        if (Start >= now)
        {
            return null;
        }

        DateTime original = Start;
        DateTime nextMinuteFromNow = now.AddMinutes(1);
        Start = nextMinuteFromNow.AddSeconds(65-nextMinuteFromNow.Second); // 'round up' to next full minute (plus five seconds safety margin)
        return original;
    }

    /// <summary>Moves the recording start so the programme start stays the same.</summary>
    public void SetMarginStart(int minutes)
    {
        DateTime programStart = ProgramStart;
        MarginStartMinutes = minutes;
        Start = programStart.AddMinutes(-minutes);
    }

    /// <summary>Moves the recording end so the programme end stays the same.</summary>
    public void SetMarginEnd(int minutes)
    {
        DateTime programEnd = ProgramEnd;
        MarginEndMinutes = minutes;
        End = programEnd.AddMinutes(minutes);
    }

    /// <summary>Moves the recording start and keeps the recording length.</summary>
    public void MoveStart(DateTime start)
    {
        TimeSpan length = End - Start;
        Start = start;
        End = start + (length > TimeSpan.Zero ? length : TimeSpan.FromMinutes(MarginStartMinutes + MarginEndMinutes + 1));
    }

    /// <summary>Sets the programme length; the recording end follows.</summary>
    public void SetProgramDuration(int minutes)
    {
        End = ProgramStart.AddMinutes(minutes + MarginEndMinutes);
    }
}
