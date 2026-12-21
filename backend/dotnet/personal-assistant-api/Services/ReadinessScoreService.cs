using PersonalAssistant.Api.Models;

namespace PersonalAssistant.Api.Services;

public class ReadinessScoreService
{
    private const double WellnessWeight = 0.5;
    private const double LoadWeight = 0.3;
    private const double RestWeight = 0.2;
    private const int AcuteDays = 7;
    private const int ChronicDays = 28;

    /// <summary>
    /// Sessions must cover the user's history up to the date; check-ins the previous 28 days.
    /// </summary>
    public ReadinessDto Calculate(DateOnly date, DailyCheckIn? checkIn, List<WorkoutSession> sessions, List<DailyCheckIn> previousCheckIns)
    {
        var result = new ReadinessDto { Date = date };
        if (checkIn is null)
        {
            result.Reasons.Add("Falta el check-in de hoy.");

            return result;
        }

        result.HasCheckIn = true;

        var wellness = Wellness(checkIn, previousCheckIns, result.Reasons);
        var load = Load(date, sessions, result.Reasons);
        var rest = Rest(date, sessions, result.Reasons);

        var total = wellness * WellnessWeight + rest * RestWeight;
        var weight = WellnessWeight + RestWeight;
        if (load.HasValue)
        {
            total += load.Value * LoadWeight;
            weight += LoadWeight;
            result.LoadScore = Round(load.Value);
        }

        result.WellnessScore = Round(wellness);
        result.RestScore = Round(rest);

        var score = Round(total / weight);
        if (checkIn.SickOrInjured)
        {
            score = 0;
            result.Reasons.Insert(0, "Enfermedad o dolor agudo: hoy toca descansar.");
        }

        result.Score = score;
        result.Level = LevelFor(score);

        return result;
    }

    private static double Wellness(DailyCheckIn checkIn, List<DailyCheckIn> previous, List<string> reasons)
    {
        var sleep = Math.Min((double)checkIn.SleepHours / 8.0, 1.0);
        var quality = (checkIn.SleepQuality - 1) / 4.0;
        var soreness = (5 - checkIn.Soreness) / 4.0;
        var fatigue = (5 - checkIn.Fatigue) / 4.0;
        var stress = (5 - checkIn.Stress) / 4.0;
        var score = (sleep + quality + soreness + fatigue + stress) / 5.0 * 100;

        if (checkIn.SleepHours < 6)
        {
            reasons.Add($"Dormiste poco ({checkIn.SleepHours:0.#} h).");
        }

        if (checkIn.Soreness >= 4)
        {
            reasons.Add("Mucho dolor muscular.");
        }

        if (checkIn.Fatigue >= 4)
        {
            reasons.Add("Mucho cansancio.");
        }

        if (checkIn.Stress >= 4)
        {
            reasons.Add("Mucho estrés.");
        }

        var rates = previous.Where(c => c.RestingHeartRate.HasValue).Select(c => c.RestingHeartRate!.Value).ToList();
        if (checkIn.RestingHeartRate.HasValue && rates.Count >= 7 && checkIn.RestingHeartRate.Value > rates.Average() + 5)
        {
            score = Math.Max(score - 10, 0);
            reasons.Add("Pulso en reposo más alto de lo habitual.");
        }

        return score;
    }

    // Null until there are four weeks of history, so a new user is not penalised for "spikes".
    private static double? Load(DateOnly date, List<WorkoutSession> sessions, List<string> reasons)
    {
        var chronicStart = date.AddDays(1 - ChronicDays);
        if (!sessions.Any(s => s.Date <= chronicStart))
        {
            return null;
        }

        var acuteStart = date.AddDays(1 - AcuteDays);
        var recent = sessions.Where(s => s.Date >= chronicStart && s.Date <= date).ToList();
        var chronicWeekly = recent.Sum(s => s.DurationMinutes * s.Effort) / (ChronicDays / (double)AcuteDays);
        if (chronicWeekly <= 0)
        {
            return null;
        }

        var acute = recent.Where(s => s.Date >= acuteStart).Sum(s => s.DurationMinutes * s.Effort);
        var ratio = acute / chronicWeekly;
        if (ratio <= 1.0)
        {
            return 100;
        }

        if (ratio > 1.3)
        {
            reasons.Add("Tu carga de los últimos 7 días está muy por encima de lo habitual.");
        }

        // 1.0 -> 100, 1.5 -> 40, 2.0 or more -> 0
        if (ratio <= 1.5)
        {
            return 100 - (ratio - 1.0) * 120;
        }

        return Math.Max(40 - (ratio - 1.5) * 80, 0);
    }

    private static double Rest(DateOnly date, List<WorkoutSession> sessions, List<string> reasons)
    {
        var trained = sessions.Select(s => s.Date).ToHashSet();
        var streak = 0;
        while (trained.Contains(date.AddDays(-streak - 1)))
        {
            streak++;
        }

        if (streak >= 3)
        {
            reasons.Add($"Llevas {streak} días seguidos entrenando.");
        }

        var yesterday = sessions
            .Where(s => s.Date == date.AddDays(-1))
            .SelectMany(s => s.MuscleGroups.Split(',', StringSplitOptions.RemoveEmptyEntries))
            .Distinct()
            .ToList();
        if (yesterday.Count > 0)
        {
            reasons.Add($"Ayer trabajaste: {string.Join(", ", yesterday)}.");
        }

        if (streak <= 1)
        {
            return 100;
        }

        return Math.Max(100 - (streak - 1) * 20, 20);
    }

    private static int Round(double value)
    {
        return (int)Math.Round(value, MidpointRounding.AwayFromZero);
    }

    private static string LevelFor(int score)
    {
        if (score >= 70)
        {
            return "Green";
        }

        if (score >= 40)
        {
            return "Yellow";
        }

        return "Red";
    }
}
