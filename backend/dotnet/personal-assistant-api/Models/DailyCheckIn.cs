namespace PersonalAssistant.Api.Models;

public class DailyCheckIn
{
    public int Id { get; set; }
    public DateOnly Date { get; set; }
    public decimal SleepHours { get; set; }
    public int SleepQuality { get; set; } // 1 (bad) - 5 (great)
    public int Soreness { get; set; } // 1 (none) - 5 (very high)
    public int Fatigue { get; set; } // 1 (none) - 5 (very high)
    public int Stress { get; set; } // 1 (none) - 5 (very high)
    public int? RestingHeartRate { get; set; }
    public bool SickOrInjured { get; set; }
    public string UserId { get; set; } = "";
}

public class DailyCheckInRequest
{
    public decimal SleepHours { get; set; }
    public int SleepQuality { get; set; }
    public int Soreness { get; set; }
    public int Fatigue { get; set; }
    public int Stress { get; set; }
    public int? RestingHeartRate { get; set; }
    public bool SickOrInjured { get; set; }
}

public class DailyCheckInDto : DailyCheckInRequest
{
    public DateOnly Date { get; set; }
}

public class ReadinessDto
{
    public DateOnly Date { get; set; }
    public bool HasCheckIn { get; set; }
    public int? Score { get; set; }
    public string Level { get; set; } = "Unknown"; // Green | Yellow | Red | Unknown
    public int? WellnessScore { get; set; }
    public int? LoadScore { get; set; }
    public int? RestScore { get; set; }
    public List<string> Reasons { get; set; } = [];
}

public class WeeklyLoadDto
{
    public DateOnly From { get; set; }
    public DateOnly To { get; set; }
    public int Load { get; set; }
    public int Sessions { get; set; }
}
