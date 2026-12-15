using PersonalAssistant.Api.Models;

namespace PersonalAssistant.Api.Services;

public static class CycleStates
{
    public const string Period = "Period";
    public const string Fertile = "Fertile";
    public const string Caution = "Caution";
    public const string Safe = "Safe";
    public const string Unknown = "Unknown";
}

public class CycleSegment
{
    public DateOnly Start { get; set; }
    public DateOnly Next { get; set; }
    public DateOnly Ovulation { get; set; }
    public bool OvulationConfirmed { get; set; }
    public bool IsPredicted { get; set; }
}

public class CycleAnalysis
{
    public List<CycleSegment> Cycles { get; set; } = new();
    public int AverageLength { get; set; } = 28;
    public double StandardDeviation { get; set; }
    public int CycleCount { get; set; }
    public int PeriodLength { get; set; } = 5;
    public int LutealLength { get; set; } = 14;
    public bool IsRegular { get; set; }
}

public class CycleDayInfo
{
    public DateOnly Date { get; set; }
    public string State { get; set; } = CycleStates.Unknown;
    public bool IsPredicted { get; set; }
    public bool IsOvulation { get; set; }
    public bool OvulationConfirmed { get; set; }
    public bool IsPeriodStart { get; set; }
    public int? CycleDay { get; set; }
    public string? Hint { get; set; }
    public bool Warning { get; set; }
    public CycleDayLogDto? Log { get; set; }
}

public class CycleSummary
{
    public DateOnly Today { get; set; }
    public string TodayState { get; set; } = CycleStates.Unknown;
    public int? CycleDay { get; set; }
    public DateOnly? NextPeriodStart { get; set; }
    public DateOnly? NextPeriodEarliest { get; set; }
    public DateOnly? NextPeriodLatest { get; set; }
    public DateOnly? NextOvulation { get; set; }
    public bool NextOvulationConfirmed { get; set; }
    public DateOnly? FertileWindowStart { get; set; }
    public DateOnly? FertileWindowEnd { get; set; }
    public int AverageCycleLength { get; set; }
    public double CycleLengthDeviation { get; set; }
    public int CycleCount { get; set; }
    public string Confidence { get; set; } = "Low";
    public string? Hint { get; set; }
}

/// <summary>
/// Calendar + symptom based cycle prediction. Pure logic (no I/O) so it can be unit tested.
/// Deliberately conservative: a day is only "Safe" when ovulation is confirmed (LH or temperature)
/// and at least 3 days have passed, or when early in a regular cycle with enough history.
/// </summary>
public class CyclePredictionService
{
    private const int MinCyclesForSafe = 3;
    private const int PredictedCycles = 3;
    private const int NewPeriodGapDays = 10;
    private const double RegularDeviationLimit = 2.0;

    public CycleAnalysis Analyze(IReadOnlyList<CycleDayLog> logs, DateOnly today)
    {
        var analysis = new CycleAnalysis();
        var ordered = logs.OrderBy(l => l.Date).ToList();
        var starts = FindPeriodStarts(ordered);

        if (starts.Count == 0)
        {
            return analysis;
        }

        var lengths = new List<int>();
        for (var i = 1; i < starts.Count; i++)
        {
            var length = starts[i].DayNumber - starts[i - 1].DayNumber;
            if (length >= 18 && length <= 60)
            {
                lengths.Add(length);
            }
        }

        var recent = lengths.Skip(Math.Max(0, lengths.Count - 6)).ToList();
        analysis.CycleCount = recent.Count;
        if (recent.Count > 0)
        {
            var mean = recent.Average();
            analysis.AverageLength = (int)Math.Round(mean);
            var variance = recent.Sum(x => (x - mean) * (x - mean)) / recent.Count;
            analysis.StandardDeviation = Math.Sqrt(variance);
        }

        analysis.IsRegular = analysis.CycleCount >= MinCyclesForSafe && analysis.StandardDeviation <= RegularDeviationLimit;
        analysis.PeriodLength = AveragePeriodLength(ordered, starts);

        // Completed cycles first: confirmed ovulations feed the luteal-phase estimate.
        var confirmedLuteal = new List<int>();
        for (var i = 0; i < starts.Count - 1; i++)
        {
            var ovulation = DetectOvulation(ordered, starts[i], starts[i + 1]);
            if (ovulation.HasValue)
            {
                confirmedLuteal.Add(starts[i + 1].DayNumber - ovulation.Value.DayNumber);
            }
        }

        if (confirmedLuteal.Count > 0)
        {
            var luteal = (int)Math.Round(confirmedLuteal.Average());
            analysis.LutealLength = Math.Clamp(luteal, 10, 16);
        }

        for (var i = 0; i < starts.Count - 1; i++)
        {
            analysis.Cycles.Add(BuildCycle(ordered, starts[i], starts[i + 1], analysis.LutealLength, false));
        }

        var lastStart = starts[starts.Count - 1];
        var expectedNext = lastStart.AddDays(analysis.AverageLength);
        if (expectedNext <= today)
        {
            // Period is late: keep predicting it for tomorrow instead of in the past.
            expectedNext = today.AddDays(1);
        }

        analysis.Cycles.Add(BuildCycle(ordered, lastStart, expectedNext, analysis.LutealLength, false));

        var previousNext = expectedNext;
        for (var k = 0; k < PredictedCycles; k++)
        {
            var next = previousNext.AddDays(analysis.AverageLength);
            analysis.Cycles.Add(BuildCycle(ordered, previousNext, next, analysis.LutealLength, true));
            previousNext = next;
        }

        return analysis;
    }

    public List<CycleDayInfo> GetDays(CycleAnalysis analysis, IReadOnlyList<CycleDayLog> logs, DateOnly from, DateOnly to, DateOnly today)
    {
        var byDate = logs.ToDictionary(l => l.Date);
        var days = new List<CycleDayInfo>();

        for (var date = from; date <= to; date = date.AddDays(1))
        {
            byDate.TryGetValue(date, out var log);
            days.Add(BuildDay(analysis, date, log, today));
        }

        return days;
    }

    public CycleSummary GetSummary(CycleAnalysis analysis, IReadOnlyList<CycleDayLog> logs, DateOnly today)
    {
        var summary = new CycleSummary
        {
            Today = today,
            AverageCycleLength = analysis.AverageLength,
            CycleLengthDeviation = Math.Round(analysis.StandardDeviation, 1),
            CycleCount = analysis.CycleCount,
            Confidence = Confidence(analysis),
        };

        if (analysis.Cycles.Count == 0)
        {
            return summary;
        }

        var todayInfo = GetDays(analysis, logs, today, today, today)[0];
        summary.TodayState = todayInfo.State;
        summary.CycleDay = todayInfo.CycleDay;
        summary.Hint = todayInfo.Hint;

        var upcoming = analysis.Cycles.FirstOrDefault(c => c.Start > today);
        if (upcoming is not null)
        {
            summary.NextPeriodStart = upcoming.Start;
            var margin = Margin(analysis);
            summary.NextPeriodEarliest = upcoming.Start.AddDays(-margin);
            summary.NextPeriodLatest = upcoming.Start.AddDays(margin);
        }

        var ovulationCycle = analysis.Cycles.FirstOrDefault(c => c.Ovulation >= today);
        if (ovulationCycle is not null)
        {
            summary.NextOvulation = ovulationCycle.Ovulation;
            summary.NextOvulationConfirmed = ovulationCycle.OvulationConfirmed;
            var margin = 0;
            if (!ovulationCycle.OvulationConfirmed)
            {
                margin = Margin(analysis);
            }

            summary.FertileWindowStart = ovulationCycle.Ovulation.AddDays(-5 - margin);
            summary.FertileWindowEnd = ovulationCycle.Ovulation.AddDays(1 + margin);
        }

        return summary;
    }

    public static CycleDayLogDto ToDto(CycleDayLog log)
    {
        return new CycleDayLogDto
        {
            Date = log.Date,
            Flow = log.Flow,
            BreastTenderness = log.BreastTenderness,
            BasalTemp = log.BasalTemp,
            CervicalMucus = log.CervicalMucus,
            LhTest = log.LhTest,
            Intercourse = log.Intercourse,
            Notes = log.Notes,
        };
    }

    private static bool IsPeriodFlow(string flow)
    {
        return flow == "Light" || flow == "Medium" || flow == "Heavy";
    }

    private static List<DateOnly> FindPeriodStarts(List<CycleDayLog> ordered)
    {
        var starts = new List<DateOnly>();
        DateOnly? previous = null;

        foreach (var log in ordered.Where(l => IsPeriodFlow(l.Flow)))
        {
            if (previous is null || log.Date.DayNumber - previous.Value.DayNumber >= NewPeriodGapDays)
            {
                starts.Add(log.Date);
            }

            previous = log.Date;
        }

        return starts;
    }

    private static int AveragePeriodLength(List<CycleDayLog> ordered, List<DateOnly> starts)
    {
        var lengths = new List<int>();
        foreach (var start in starts)
        {
            var end = start.AddDays(NewPeriodGapDays);
            var count = ordered.Count(l => l.Date >= start && l.Date < end && IsPeriodFlow(l.Flow));
            if (count > 0)
            {
                lengths.Add(count);
            }
        }

        if (lengths.Count == 0)
        {
            return 5;
        }

        return Math.Clamp((int)Math.Round(lengths.Average()), 2, 8);
    }

    private static int Margin(CycleAnalysis analysis)
    {
        return Math.Clamp((int)Math.Ceiling(analysis.StandardDeviation), 0, 5);
    }

    private static string Confidence(CycleAnalysis analysis)
    {
        if (analysis.CycleCount >= 5 && analysis.StandardDeviation <= RegularDeviationLimit)
        {
            return "High";
        }

        if (analysis.CycleCount >= MinCyclesForSafe)
        {
            return "Medium";
        }

        return "Low";
    }

    private static CycleSegment BuildCycle(List<CycleDayLog> ordered, DateOnly start, DateOnly next, int luteal, bool predicted)
    {
        var segment = new CycleSegment { Start = start, Next = next, IsPredicted = predicted };

        DateOnly? detected = null;
        if (!predicted)
        {
            detected = DetectOvulation(ordered, start, next);
        }

        if (detected.HasValue)
        {
            segment.Ovulation = detected.Value;
            segment.OvulationConfirmed = true;
        }
        else
        {
            segment.Ovulation = next.AddDays(-luteal);
        }

        return segment;
    }

    /// <summary>
    /// Confirmed ovulation: a basal temperature shift (3 consecutive readings 0.2°C above the previous
    /// 6) puts ovulation the day before the shift; otherwise the first positive LH test + 1 day.
    /// </summary>
    private static DateOnly? DetectOvulation(List<CycleDayLog> ordered, DateOnly start, DateOnly end)
    {
        var inCycle = ordered.Where(l => l.Date >= start && l.Date < end).ToList();

        var temps = inCycle.Where(l => l.BasalTemp.HasValue).ToList();
        for (var i = 6; i + 2 < temps.Count; i++)
        {
            var baseline = temps.Skip(i - 6).Take(6).Average(t => t.BasalTemp!.Value);
            var threshold = baseline + 0.2m;
            var spread = temps[i + 2].Date.DayNumber - temps[i].Date.DayNumber;

            if (temps[i].BasalTemp >= threshold && temps[i + 1].BasalTemp >= threshold && temps[i + 2].BasalTemp >= threshold && spread <= 4)
            {
                return temps[i].Date.AddDays(-1);
            }
        }

        var lh = inCycle.FirstOrDefault(l => l.LhTest == "Positive");
        if (lh is not null)
        {
            return lh.Date.AddDays(1);
        }

        return null;
    }

    private static CycleDayInfo BuildDay(CycleAnalysis analysis, DateOnly date, CycleDayLog? log, DateOnly today)
    {
        var info = new CycleDayInfo { Date = date };
        if (log is not null)
        {
            info.Log = ToDto(log);
        }

        var cycle = analysis.Cycles.FirstOrDefault(c => c.Start <= date && date < c.Next);
        if (cycle is null)
        {
            if (log is not null && IsPeriodFlow(log.Flow))
            {
                info.State = CycleStates.Period;
            }

            return info;
        }

        info.CycleDay = date.DayNumber - cycle.Start.DayNumber + 1;
        info.IsPredicted = cycle.IsPredicted || date > today;
        info.IsPeriodStart = date == cycle.Start;
        info.IsOvulation = date == cycle.Ovulation;
        info.OvulationConfirmed = info.IsOvulation && cycle.OvulationConfirmed;

        var state = ResolveState(analysis, cycle, date, info.CycleDay.Value, log);
        info.State = state;

        if (log is not null && log.Intercourse == "Unprotected" && (state == CycleStates.Fertile || state == CycleStates.Caution))
        {
            info.Warning = true;
        }

        info.Hint = BuildHint(analysis, cycle, date, log);

        return info;
    }

    private static string ResolveState(CycleAnalysis analysis, CycleSegment cycle, DateOnly date, int cycleDay, CycleDayLog? log)
    {
        if (log is not null && IsPeriodFlow(log.Flow))
        {
            return CycleStates.Period;
        }

        if (cycle.IsPredicted && cycleDay <= analysis.PeriodLength)
        {
            return CycleStates.Period;
        }

        if (log is not null && (log.CervicalMucus == "EggWhite" || log.LhTest == "Positive"))
        {
            return CycleStates.Fertile;
        }

        var margin = 0;
        if (!cycle.OvulationConfirmed)
        {
            margin = Margin(analysis);
        }

        var ovulation = cycle.Ovulation;
        var fertileStart = ovulation.AddDays(-5 - margin);
        var fertileEnd = ovulation.AddDays(1 + margin);

        if (date >= fertileStart && date <= fertileEnd)
        {
            return CycleStates.Fertile;
        }

        if (analysis.CycleCount < MinCyclesForSafe)
        {
            return CycleStates.Caution;
        }

        if (cycle.OvulationConfirmed)
        {
            if (date >= ovulation.AddDays(3))
            {
                return CycleStates.Safe;
            }

            return CycleStates.Caution;
        }

        var cautionStart = fertileStart.AddDays(-3);
        if (date >= cautionStart)
        {
            // Inside the margin before the window, or after it without a confirmed ovulation.
            return CycleStates.Caution;
        }

        var fertileMucus = log is not null && log.CervicalMucus == "Creamy";
        if (analysis.IsRegular && cycleDay >= 6 && !fertileMucus)
        {
            return CycleStates.Safe;
        }

        return CycleStates.Caution;
    }

    private static string? BuildHint(CycleAnalysis analysis, CycleSegment cycle, DateOnly date, CycleDayLog? log)
    {
        if (log is null || log.BreastTenderness < 2 || date <= cycle.Ovulation)
        {
            return null;
        }

        var daysToPeriod = cycle.Next.DayNumber - date.DayNumber;
        if (daysToPeriod <= 5)
        {
            return "Senos sensibles: la regla está cerca";
        }

        if (cycle.OvulationConfirmed)
        {
            return "Senos sensibles: la ovulación ya pasó";
        }

        if (log.CervicalMucus == "EggWhite" || log.CervicalMucus == "Creamy")
        {
            return null;
        }

        return "Senos sensibles: la ovulación probablemente ya pasó (sin confirmar)";
    }
}
