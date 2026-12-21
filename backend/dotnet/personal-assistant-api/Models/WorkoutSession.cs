namespace PersonalAssistant.Api.Models;

public class WorkoutSession
{
    public int Id { get; set; }
    public DateOnly Date { get; set; }
    public string Type { get; set; } = "Strength"; // Strength | Running | Cycling | Sport | Mobility | Other
    public string MuscleGroups { get; set; } = ""; // comma separated
    public int DurationMinutes { get; set; }
    public int Effort { get; set; } // RPE 1-10
    public string Notes { get; set; } = "";
    public string UserId { get; set; } = "";
    public List<WorkoutSet> Sets { get; set; } = [];
}

public class WorkoutSet
{
    public int Id { get; set; }
    public int WorkoutSessionId { get; set; }
    public string Exercise { get; set; } = "";
    public int ExerciseOrder { get; set; }
    public int SetOrder { get; set; }
    public int? Reps { get; set; } // gym sets
    public int? Seconds { get; set; } // timed work, e.g. farmer walk
    public decimal? Weight { get; set; }
    public string Unit { get; set; } = "lb"; // lb | kg
}

public class WorkoutExerciseDto
{
    public string Name { get; set; } = "";
    public string Unit { get; set; } = "lb";
    public List<WorkoutSetDto> Sets { get; set; } = [];
    public decimal Volume { get; set; } // reps x weight, in Unit
    public int Seconds { get; set; }
}

public class WorkoutSetDto
{
    public int? Reps { get; set; }
    public int? Seconds { get; set; }
    public decimal? Weight { get; set; }
}

public class WorkoutSessionRequest
{
    public DateOnly Date { get; set; }
    public string Type { get; set; } = "Strength";
    public List<string> MuscleGroups { get; set; } = [];
    public int DurationMinutes { get; set; }
    public int Effort { get; set; }
    public string? Notes { get; set; }
    public List<WorkoutExerciseDto> Exercises { get; set; } = [];
}

public class WorkoutSessionDto
{
    public int Id { get; set; }
    public DateOnly Date { get; set; }
    public string Type { get; set; } = "";
    public List<string> MuscleGroups { get; set; } = [];
    public int DurationMinutes { get; set; }
    public int Effort { get; set; }
    public int Load { get; set; }
    public string Notes { get; set; } = "";
    public List<WorkoutExerciseDto> Exercises { get; set; } = [];
}
