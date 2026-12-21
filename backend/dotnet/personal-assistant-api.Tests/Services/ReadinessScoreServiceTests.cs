using PersonalAssistant.Api.Models;
using PersonalAssistant.Api.Services;

namespace PersonalAssistant.Tests.Services;

public class ReadinessScoreServiceTests
{
    private static readonly DateOnly Today = new(2026, 12, 21);
    private readonly ReadinessScoreService _service = new();

    private static DailyCheckIn Good()
    {
        return new DailyCheckIn { Date = Today, SleepHours = 8, SleepQuality = 5, Soreness = 1, Fatigue = 1, Stress = 1 };
    }

    private static WorkoutSession Session(int daysAgo, int minutes = 60, int effort = 5)
    {
        return new WorkoutSession { Date = Today.AddDays(-daysAgo), DurationMinutes = minutes, Effort = effort };
    }

    [Fact]
    public void NoCheckIn_HasNoScore()
    {
        var result = _service.Calculate(Today, null, [], []);

        Assert.Null(result.Score);
        Assert.Equal("Unknown", result.Level);
    }

    [Fact]
    public void RestedWithShortHistory_IgnoresLoad()
    {
        var result = _service.Calculate(Today, Good(), [Session(3, 600, 10)], []);

        Assert.Equal(100, result.Score);
        Assert.Null(result.LoadScore);
        Assert.Equal("Green", result.Level);
    }

    [Fact]
    public void SteadyLoad_ScoresFull()
    {
        List<WorkoutSession> sessions = [Session(27), Session(20), Session(13), Session(6)];

        var result = _service.Calculate(Today, Good(), sessions, []);

        Assert.Equal(100, result.LoadScore);
    }

    [Fact]
    public void LoadSpike_ScoresZeroOnLoad()
    {
        List<WorkoutSession> sessions = [Session(27, 10, 1), Session(3, 120, 9)];

        var result = _service.Calculate(Today, Good(), sessions, []);

        Assert.Equal(0, result.LoadScore);
        Assert.Equal(70, result.Score);
    }

    [Fact]
    public void ConsecutiveDays_LowerRestScore()
    {
        var result = _service.Calculate(Today, Good(), [Session(1), Session(2), Session(3)], []);

        Assert.Equal(60, result.RestScore);
    }

    [Fact]
    public void Sick_ForcesRed()
    {
        var checkIn = Good();
        checkIn.SickOrInjured = true;

        var result = _service.Calculate(Today, checkIn, [], []);

        Assert.Equal(0, result.Score);
        Assert.Equal("Red", result.Level);
    }

    [Fact]
    public void HighRestingHeartRate_LowersWellness()
    {
        var checkIn = Good();
        checkIn.RestingHeartRate = 70;
        var previous = Enumerable.Range(1, 7).Select(i => new DailyCheckIn { Date = Today.AddDays(-i), RestingHeartRate = 55 }).ToList();

        var result = _service.Calculate(Today, checkIn, [], previous);

        Assert.Equal(90, result.WellnessScore);
    }
}
