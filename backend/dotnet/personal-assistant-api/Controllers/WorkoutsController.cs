using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PersonalAssistant.Api.Data;
using PersonalAssistant.Api.Models;
using PersonalAssistant.Api.Services;

namespace PersonalAssistant.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/workouts")]
public class WorkoutsController(PersonalAssistantDbContext dbContext, ReadinessScoreService readiness) : ControllerBase
{
    private static readonly string[] Types = ["Strength", "Running", "Cycling", "Sport", "Mobility", "Other"];
    private static readonly string[] Muscles = ["Pecho", "Espalda", "Piernas", "Hombros", "Brazos", "Core"];

    private string CurrentUserId
    {
        get { return User.FindFirstValue(ClaimTypes.NameIdentifier)!; }
    }

    [HttpGet("sessions")]
    public async Task<IActionResult> GetSessions([FromQuery] DateOnly? from, [FromQuery] DateOnly? to)
    {
        var query = dbContext.WorkoutSessions.AsNoTracking().Include(s => s.Sets).Where(s => s.UserId == CurrentUserId);
        if (from.HasValue)
        {
            query = query.Where(s => s.Date >= from.Value);
        }

        if (to.HasValue)
        {
            query = query.Where(s => s.Date <= to.Value);
        }

        var sessions = await query.OrderByDescending(s => s.Date).ThenByDescending(s => s.Id).ToListAsync();

        return Ok(sessions.Select(ToDto));
    }

    [HttpPost("sessions")]
    public async Task<IActionResult> CreateSession(WorkoutSessionRequest request)
    {
        var error = Validate(request);
        if (error is not null)
        {
            return BadRequest(error);
        }

        var session = new WorkoutSession { UserId = CurrentUserId };
        Apply(session, request);
        dbContext.WorkoutSessions.Add(session);
        await dbContext.SaveChangesAsync();

        return Ok(ToDto(session));
    }

    [HttpPut("sessions/{id}")]
    public async Task<IActionResult> UpdateSession(int id, WorkoutSessionRequest request)
    {
        var error = Validate(request);
        if (error is not null)
        {
            return BadRequest(error);
        }

        var session = await dbContext.WorkoutSessions.Include(s => s.Sets).FirstOrDefaultAsync(s => s.Id == id && s.UserId == CurrentUserId);
        if (session is null)
        {
            return NotFound();
        }

        dbContext.WorkoutSets.RemoveRange(session.Sets);
        Apply(session, request);
        await dbContext.SaveChangesAsync();

        return Ok(ToDto(session));
    }

    [HttpDelete("sessions/{id}")]
    public async Task<IActionResult> DeleteSession(int id)
    {
        var session = await dbContext.WorkoutSessions.FirstOrDefaultAsync(s => s.Id == id && s.UserId == CurrentUserId);
        if (session is null)
        {
            return NotFound();
        }

        dbContext.WorkoutSessions.Remove(session);
        await dbContext.SaveChangesAsync();

        return NoContent();
    }

    [HttpGet("checkins/{date}")]
    public async Task<IActionResult> GetCheckIn(DateOnly date)
    {
        var checkIn = await dbContext.DailyCheckIns.AsNoTracking().FirstOrDefaultAsync(c => c.UserId == CurrentUserId && c.Date == date);
        if (checkIn is null)
        {
            return NoContent();
        }

        return Ok(ToDto(checkIn));
    }

    [HttpPut("checkins/{date}")]
    public async Task<IActionResult> UpsertCheckIn(DateOnly date, DailyCheckInRequest request)
    {
        var error = Validate(request);
        if (error is not null)
        {
            return BadRequest(error);
        }

        var checkIn = await dbContext.DailyCheckIns.FirstOrDefaultAsync(c => c.UserId == CurrentUserId && c.Date == date);
        if (checkIn is null)
        {
            checkIn = new DailyCheckIn { Date = date, UserId = CurrentUserId };
            dbContext.DailyCheckIns.Add(checkIn);
        }

        checkIn.SleepHours = request.SleepHours;
        checkIn.SleepQuality = request.SleepQuality;
        checkIn.Soreness = request.Soreness;
        checkIn.Fatigue = request.Fatigue;
        checkIn.Stress = request.Stress;
        checkIn.RestingHeartRate = request.RestingHeartRate;
        checkIn.SickOrInjured = request.SickOrInjured;
        await dbContext.SaveChangesAsync();

        return Ok(ToDto(checkIn));
    }

    [HttpGet("readiness")]
    public async Task<IActionResult> GetReadiness([FromQuery] DateOnly? date)
    {
        var day = date ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var sessions = await dbContext.WorkoutSessions.AsNoTracking()
            .Where(s => s.UserId == CurrentUserId && s.Date <= day)
            .ToListAsync();
        var from = day.AddDays(-28);
        var checkIns = await dbContext.DailyCheckIns.AsNoTracking()
            .Where(c => c.UserId == CurrentUserId && c.Date >= from && c.Date <= day)
            .ToListAsync();
        var today = checkIns.FirstOrDefault(c => c.Date == day);
        var previous = checkIns.Where(c => c.Date < day).ToList();

        return Ok(readiness.Calculate(day, today, sessions, previous));
    }

    // Rolling 7-day blocks ending on the given date, oldest first.
    [HttpGet("weekly-load")]
    public async Task<IActionResult> GetWeeklyLoad([FromQuery] DateOnly? date, [FromQuery] int weeks = 8)
    {
        if (weeks < 1 || weeks > 52)
        {
            return BadRequest("Weeks must be between 1 and 52.");
        }

        var end = date ?? DateOnly.FromDateTime(DateTime.UtcNow);
        var start = end.AddDays(1 - weeks * 7);
        var sessions = await dbContext.WorkoutSessions.AsNoTracking()
            .Where(s => s.UserId == CurrentUserId && s.Date >= start && s.Date <= end)
            .ToListAsync();

        var result = new List<WeeklyLoadDto>();
        for (var i = 0; i < weeks; i++)
        {
            var from = start.AddDays(i * 7);
            var to = from.AddDays(6);
            var week = sessions.Where(s => s.Date >= from && s.Date <= to).ToList();
            result.Add(new WeeklyLoadDto { From = from, To = to, Sessions = week.Count, Load = week.Sum(s => s.DurationMinutes * s.Effort) });
        }

        return Ok(result);
    }

    private static void Apply(WorkoutSession session, WorkoutSessionRequest request)
    {
        session.Date = request.Date;
        session.Type = request.Type;
        session.MuscleGroups = string.Join(",", request.MuscleGroups.Distinct());
        session.DurationMinutes = request.DurationMinutes;
        session.Effort = request.Effort;
        session.Notes = request.Notes ?? "";
        session.Sets = ToSets(request.Exercises);
    }

    private static List<WorkoutSet> ToSets(List<WorkoutExerciseDto> exercises)
    {
        var sets = new List<WorkoutSet>();
        for (var i = 0; i < exercises.Count; i++)
        {
            var exercise = exercises[i];
            for (var j = 0; j < exercise.Sets.Count; j++)
            {
                sets.Add(new WorkoutSet
                {
                    Exercise = exercise.Name.Trim(),
                    ExerciseOrder = i,
                    SetOrder = j,
                    Reps = exercise.Sets[j].Reps,
                    Seconds = exercise.Sets[j].Seconds,
                    Weight = exercise.Sets[j].Weight,
                    Unit = exercise.Unit,
                });
            }
        }

        return sets;
    }

    private static string? Validate(List<WorkoutExerciseDto> exercises)
    {
        if (exercises.Count > 30)
        {
            return "A session is limited to 30 exercises.";
        }

        foreach (var exercise in exercises)
        {
            if (string.IsNullOrWhiteSpace(exercise.Name) || exercise.Name.Length > 80)
            {
                return "Exercise name is required (80 characters max).";
            }

            if (exercise.Unit != "lb" && exercise.Unit != "kg")
            {
                return "Invalid weight unit.";
            }

            if (exercise.Sets.Count < 1 || exercise.Sets.Count > 30)
            {
                return "Each exercise needs between 1 and 30 sets.";
            }

            if (exercise.Sets.Any(s => s.Reps is null && s.Seconds is null))
            {
                return "Each set needs repetitions or time.";
            }

            if (exercise.Sets.Any(s => s.Reps < 1 || s.Reps > 1000 || s.Seconds < 1 || s.Seconds > 36000))
            {
                return "Repetitions or time out of range.";
            }

            if (exercise.Sets.Any(s => s.Weight < 0 || s.Weight > 2000))
            {
                return "Weight must be between 0 and 2000.";
            }
        }

        return null;
    }

    private static string? Validate(WorkoutSessionRequest request)
    {
        if (request.Date.Year < 2000)
        {
            return "Date is required.";
        }

        if (!Types.Contains(request.Type))
        {
            return "Invalid workout type.";
        }

        if (request.MuscleGroups.Any(m => !Muscles.Contains(m)))
        {
            return "Invalid muscle group.";
        }

        if (request.DurationMinutes < 1 || request.DurationMinutes > 1440)
        {
            return "Duration must be between 1 and 1440 minutes.";
        }

        if (request.Effort < 1 || request.Effort > 10)
        {
            return "Effort must be between 1 and 10.";
        }

        if (request.Notes?.Length > 500)
        {
            return "Notes are limited to 500 characters.";
        }

        return Validate(request.Exercises);
    }

    private static string? Validate(DailyCheckInRequest request)
    {
        if (request.SleepHours < 0 || request.SleepHours > 24)
        {
            return "Sleep hours must be between 0 and 24.";
        }

        int[] ratings = [request.SleepQuality, request.Soreness, request.Fatigue, request.Stress];
        if (ratings.Any(r => r < 1 || r > 5))
        {
            return "Ratings must be between 1 and 5.";
        }

        if (request.RestingHeartRate < 30 || request.RestingHeartRate > 220)
        {
            return "Resting heart rate must be between 30 and 220.";
        }

        return null;
    }

    private static WorkoutSessionDto ToDto(WorkoutSession s)
    {
        return new WorkoutSessionDto
        {
            Id = s.Id,
            Date = s.Date,
            Type = s.Type,
            MuscleGroups = s.MuscleGroups.Split(',', StringSplitOptions.RemoveEmptyEntries).ToList(),
            DurationMinutes = s.DurationMinutes,
            Effort = s.Effort,
            Load = s.DurationMinutes * s.Effort,
            Notes = s.Notes,
            Exercises = s.Sets
                .GroupBy(x => x.ExerciseOrder)
                .OrderBy(g => g.Key)
                .Select(g => ToDto(g.OrderBy(x => x.SetOrder).ToList()))
                .ToList(),
        };
    }

    private static WorkoutExerciseDto ToDto(List<WorkoutSet> sets)
    {
        return new WorkoutExerciseDto
        {
            Name = sets[0].Exercise,
            Unit = sets[0].Unit,
            Sets = sets.Select(x => new WorkoutSetDto { Reps = x.Reps, Seconds = x.Seconds, Weight = x.Weight }).ToList(),
            Volume = sets.Sum(x => (x.Reps ?? 0) * (x.Weight ?? 0)),
            Seconds = sets.Sum(x => x.Seconds ?? 0),
        };
    }

    private static DailyCheckInDto ToDto(DailyCheckIn c)
    {
        return new DailyCheckInDto
        {
            Date = c.Date,
            SleepHours = c.SleepHours,
            SleepQuality = c.SleepQuality,
            Soreness = c.Soreness,
            Fatigue = c.Fatigue,
            Stress = c.Stress,
            RestingHeartRate = c.RestingHeartRate,
            SickOrInjured = c.SickOrInjured,
        };
    }
}
