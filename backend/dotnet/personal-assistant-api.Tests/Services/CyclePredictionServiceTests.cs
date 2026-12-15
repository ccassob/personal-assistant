using FluentAssertions;
using PersonalAssistant.Api.Models;
using PersonalAssistant.Api.Services;

namespace PersonalAssistant.Tests.Services;

public class CyclePredictionServiceTests
{
    private readonly CyclePredictionService _service = new();

    private static List<CycleDayLog> Period(DateOnly start, int days = 5)
    {
        var logs = new List<CycleDayLog>();
        for (var i = 0; i < days; i++)
        {
            logs.Add(new CycleDayLog { Date = start.AddDays(i), Flow = "Medium" });
        }

        return logs;
    }

    private static List<CycleDayLog> RegularCycles(DateOnly firstStart, int length, int count)
    {
        var logs = new List<CycleDayLog>();
        for (var i = 0; i < count; i++)
        {
            logs.AddRange(Period(firstStart.AddDays(i * length)));
        }

        return logs;
    }

    [Fact]
    public void Analyze_NoLogs_HasNoCycles()
    {
        var analysis = _service.Analyze(new List<CycleDayLog>(), new DateOnly(2026, 6, 1));

        analysis.Cycles.Should().BeEmpty();
        analysis.CycleCount.Should().Be(0);
    }

    [Fact]
    public void Analyze_RegularCycles_ComputesAverageAndPredictsNextPeriod()
    {
        var logs = RegularCycles(new DateOnly(2026, 1, 1), 28, 5);
        var today = new DateOnly(2026, 5, 1);

        var analysis = _service.Analyze(logs, today);
        var summary = _service.GetSummary(analysis, logs, today);

        analysis.AverageLength.Should().Be(28);
        analysis.IsRegular.Should().BeTrue();
        summary.NextPeriodStart.Should().Be(new DateOnly(2026, 1, 1).AddDays(28 * 5));
        summary.NextOvulation.Should().Be(summary.NextPeriodStart!.Value.AddDays(-14));
        summary.Confidence.Should().Be("Medium");
    }

    [Fact]
    public void Analyze_SpottingDoesNotStartACycle()
    {
        var logs = Period(new DateOnly(2026, 1, 1));
        logs.Add(new CycleDayLog { Date = new DateOnly(2026, 1, 20), Flow = "Spotting" });

        var analysis = _service.Analyze(logs, new DateOnly(2026, 1, 25));

        analysis.CycleCount.Should().Be(0);
        analysis.Cycles.Should().Contain(c => c.Start == new DateOnly(2026, 1, 1));
        analysis.Cycles.Should().NotContain(c => c.Start == new DateOnly(2026, 1, 20));
    }

    [Fact]
    public void GetDays_FewerThanThreeCycles_NeverReportsSafe()
    {
        var logs = RegularCycles(new DateOnly(2026, 1, 1), 28, 2);
        var today = new DateOnly(2026, 2, 10);
        var analysis = _service.Analyze(logs, today);

        var days = _service.GetDays(analysis, logs, new DateOnly(2026, 2, 6), new DateOnly(2026, 3, 1), today);

        days.Should().NotContain(d => d.State == CycleStates.Safe);
        days.Should().Contain(d => d.State == CycleStates.Fertile);
    }

    [Fact]
    public void GetDays_RegularCycles_MarksPeriodFertileAndSafe()
    {
        var logs = RegularCycles(new DateOnly(2026, 1, 1), 28, 5);
        var today = new DateOnly(2026, 5, 10);
        var analysis = _service.Analyze(logs, today);
        var nextStart = new DateOnly(2026, 1, 1).AddDays(28 * 5);

        var days = _service.GetDays(analysis, logs, nextStart, nextStart.AddDays(27), today)
            .ToDictionary(d => d.Date);

        days[nextStart].State.Should().Be(CycleStates.Period);
        days[nextStart].IsPeriodStart.Should().BeTrue();
        days[nextStart.AddDays(14)].IsOvulation.Should().BeTrue();
        days[nextStart.AddDays(14)].State.Should().Be(CycleStates.Fertile);
        days[nextStart.AddDays(9)].State.Should().Be(CycleStates.Fertile);
        days[nextStart.AddDays(8)].State.Should().Be(CycleStates.Caution);
        days[nextStart.AddDays(10)].State.Should().Be(CycleStates.Fertile);
        days[nextStart.AddDays(5)].State.Should().Be(CycleStates.Safe);
        days[nextStart.AddDays(24)].State.Should().Be(CycleStates.Caution);
    }

    [Fact]
    public void Analyze_ThermalShift_ConfirmsOvulationAndAllowsSafeAfterThreeDays()
    {
        var start = new DateOnly(2026, 1, 1);
        var logs = RegularCycles(start, 28, 4);

        // Current cycle starts day 0 (2026-04-26 after 3 full cycles = index 3) — add temps to the last known cycle.
        var cycleStart = start.AddDays(28 * 3);
        for (var i = 0; i < 9; i++)
        {
            logs.Add(new CycleDayLog { Date = cycleStart.AddDays(i + 5), Flow = "None", BasalTemp = 36.3m });
        }

        for (var i = 0; i < 3; i++)
        {
            logs.Add(new CycleDayLog { Date = cycleStart.AddDays(14 + i), Flow = "None", BasalTemp = 36.7m });
        }

        var today = cycleStart.AddDays(20);
        var analysis = _service.Analyze(logs, today);
        var ovulation = analysis.Cycles.First(c => c.Start == cycleStart);

        ovulation.OvulationConfirmed.Should().BeTrue();
        ovulation.Ovulation.Should().Be(cycleStart.AddDays(13));

        var days = _service.GetDays(analysis, logs, cycleStart, cycleStart.AddDays(27), today).ToDictionary(d => d.Date);
        days[cycleStart.AddDays(14)].State.Should().Be(CycleStates.Fertile);
        days[cycleStart.AddDays(15)].State.Should().Be(CycleStates.Caution);
        days[cycleStart.AddDays(16)].State.Should().Be(CycleStates.Safe);
    }

    [Fact]
    public void Analyze_PositiveLh_ConfirmsOvulationNextDay()
    {
        var start = new DateOnly(2026, 1, 1);
        var logs = RegularCycles(start, 28, 4);
        var cycleStart = start.AddDays(28 * 3);
        logs.Add(new CycleDayLog { Date = cycleStart.AddDays(12), LhTest = "Positive" });

        var analysis = _service.Analyze(logs, cycleStart.AddDays(15));
        var cycle = analysis.Cycles.First(c => c.Start == cycleStart);

        cycle.OvulationConfirmed.Should().BeTrue();
        cycle.Ovulation.Should().Be(cycleStart.AddDays(13));
    }

    [Fact]
    public void GetDays_EggWhiteMucus_ForcesFertile()
    {
        var logs = RegularCycles(new DateOnly(2026, 1, 1), 28, 5);
        var nextStart = new DateOnly(2026, 1, 1).AddDays(28 * 5);
        var day = nextStart.AddDays(20);
        logs.Add(new CycleDayLog { Date = day, CervicalMucus = "EggWhite" });
        var today = nextStart.AddDays(3);
        var analysis = _service.Analyze(logs, today);

        var info = _service.GetDays(analysis, logs, day, day, today)[0];

        info.State.Should().Be(CycleStates.Fertile);
    }

    [Fact]
    public void GetDays_UnprotectedIntercourseOnRiskDay_Warns()
    {
        var logs = RegularCycles(new DateOnly(2026, 1, 1), 28, 5);
        var nextStart = new DateOnly(2026, 1, 1).AddDays(28 * 5);
        var day = nextStart.AddDays(12);
        logs.Add(new CycleDayLog { Date = day, Intercourse = "Unprotected" });
        var analysis = _service.Analyze(logs, nextStart);

        var info = _service.GetDays(analysis, logs, day, day, nextStart)[0];

        info.Warning.Should().BeTrue();
    }

    [Fact]
    public void GetDays_BreastTendernessAfterOvulation_ShowsHint()
    {
        var logs = RegularCycles(new DateOnly(2026, 1, 1), 28, 5);
        var nextStart = new DateOnly(2026, 1, 1).AddDays(28 * 5);
        var day = nextStart.AddDays(24);
        logs.Add(new CycleDayLog { Date = day, BreastTenderness = 3 });
        var analysis = _service.Analyze(logs, nextStart);

        var info = _service.GetDays(analysis, logs, day, day, nextStart)[0];

        info.Hint.Should().Contain("regla");
    }

    [Fact]
    public void Analyze_LatePeriod_PredictsNextPeriodInTheFuture()
    {
        var logs = RegularCycles(new DateOnly(2026, 1, 1), 28, 3);
        var today = new DateOnly(2026, 1, 1).AddDays(28 * 2 + 35);

        var analysis = _service.Analyze(logs, today);
        var summary = _service.GetSummary(analysis, logs, today);

        summary.NextPeriodStart.Should().BeAfter(today);
    }
}
