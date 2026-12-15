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
[Route("api/fertility")]
public class FertilityController(PersonalAssistantDbContext db, CyclePredictionService prediction) : ControllerBase
{
    private static readonly string[] Flows = ["None", "Spotting", "Light", "Medium", "Heavy"];
    private static readonly string[] Mucus = ["None", "Dry", "Sticky", "Creamy", "EggWhite"];
    private static readonly string[] LhTests = ["None", "Negative", "Positive"];
    private static readonly string[] Intercourses = ["None", "Protected", "Unprotected"];

    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet("logs")]
    public async Task<IActionResult> GetLogs([FromQuery] DateOnly? from, [FromQuery] DateOnly? to)
    {
        var query = db.CycleDayLogs.AsNoTracking().Where(l => l.UserId == CurrentUserId);
        if (from.HasValue)
        {
            query = query.Where(l => l.Date >= from.Value);
        }

        if (to.HasValue)
        {
            query = query.Where(l => l.Date <= to.Value);
        }

        var logs = await query.OrderBy(l => l.Date).ToListAsync();

        return Ok(logs.Select(CyclePredictionService.ToDto));
    }

    [HttpPut("logs/{date}")]
    public async Task<IActionResult> UpsertLog(DateOnly date, CycleDayLogRequest request)
    {
        var error = Validate(request);
        if (error is not null)
        {
            return BadRequest(error);
        }

        var log = await db.CycleDayLogs.FirstOrDefaultAsync(l => l.UserId == CurrentUserId && l.Date == date);
        if (log is null)
        {
            log = new CycleDayLog { Date = date, UserId = CurrentUserId };
            db.CycleDayLogs.Add(log);
        }

        log.Flow = request.Flow;
        log.BreastTenderness = request.BreastTenderness;
        log.BasalTemp = request.BasalTemp;
        log.CervicalMucus = request.CervicalMucus;
        log.LhTest = request.LhTest;
        log.Intercourse = request.Intercourse;
        log.Notes = request.Notes ?? "";

        await db.SaveChangesAsync();

        return Ok(CyclePredictionService.ToDto(log));
    }

    [HttpDelete("logs/{date}")]
    public async Task<IActionResult> DeleteLog(DateOnly date)
    {
        var log = await db.CycleDayLogs.FirstOrDefaultAsync(l => l.UserId == CurrentUserId && l.Date == date);
        if (log is null)
        {
            return NotFound();
        }

        db.CycleDayLogs.Remove(log);
        await db.SaveChangesAsync();

        return NoContent();
    }

    [HttpGet("calendar")]
    public async Task<IActionResult> GetCalendar([FromQuery] int month, [FromQuery] int year, [FromQuery] DateOnly? today)
    {
        if (month < 1 || month > 12 || year < 2000 || year > 2100)
        {
            return BadRequest("Invalid month or year.");
        }

        var (logs, analysis) = await LoadAnalysis(today);
        var first = new DateOnly(year, month, 1);
        var last = first.AddMonths(1).AddDays(-1);
        var days = prediction.GetDays(analysis, logs, first, last, today ?? DateOnly.FromDateTime(DateTime.UtcNow));

        return Ok(days);
    }

    [HttpGet("summary")]
    public async Task<IActionResult> GetSummary([FromQuery] DateOnly? today)
    {
        var (logs, analysis) = await LoadAnalysis(today);
        var summary = prediction.GetSummary(analysis, logs, today ?? DateOnly.FromDateTime(DateTime.UtcNow));

        return Ok(summary);
    }

    private async Task<(List<CycleDayLog> Logs, CycleAnalysis Analysis)> LoadAnalysis(DateOnly? today)
    {
        var logs = await db.CycleDayLogs.AsNoTracking().Where(l => l.UserId == CurrentUserId).OrderBy(l => l.Date).ToListAsync();
        var analysis = prediction.Analyze(logs, today ?? DateOnly.FromDateTime(DateTime.UtcNow));

        return (logs, analysis);
    }

    private static string? Validate(CycleDayLogRequest request)
    {
        if (!Flows.Contains(request.Flow))
        {
            return "Invalid flow.";
        }

        if (!Mucus.Contains(request.CervicalMucus))
        {
            return "Invalid cervical mucus.";
        }

        if (!LhTests.Contains(request.LhTest))
        {
            return "Invalid LH test.";
        }

        if (!Intercourses.Contains(request.Intercourse))
        {
            return "Invalid intercourse value.";
        }

        if (request.BreastTenderness < 0 || request.BreastTenderness > 3)
        {
            return "Breast tenderness must be between 0 and 3.";
        }

        if (request.BasalTemp.HasValue && (request.BasalTemp < 34m || request.BasalTemp > 42m))
        {
            return "Basal temperature must be between 34 and 42 °C.";
        }

        return null;
    }
}
