using System.Security.Claims;
using PersonalAssistant.Api.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace PersonalAssistant.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public class DashboardController(PersonalAssistantDbContext db) : ControllerBase
{
    private string CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet("trend")]
    public async Task<IActionResult> GetTrend([FromQuery] int months = 6, [FromQuery] int? month = null, [FromQuery] int? year = null)
    {
        var now = DateTime.Now;
        var settings = await db.AppSettings.AsNoTracking().FirstOrDefaultAsync(s => s.UserId == CurrentUserId);
        var cutoffDay = settings?.CutoffDay ?? 1;

        var m = month ?? now.Month;
        var y = year ?? now.Year;
        if (month == null && now.Day < cutoffDay) { m--; if (m == 0) { m = 12; y--; } }

        var periods = new List<(int month, int year, DateOnly start, DateOnly end)>();
        for (int i = 0; i < months; i++)
        {
            var (s, e) = GetPeriod(cutoffDay, m, y);
            periods.Add((m, y, s, e));
            m--; if (m == 0) { m = 12; y--; }
        }
        periods.Reverse();

        var allStart = periods.First().start;
        var allEnd = periods.Last().end;
        var transactions = await db.Transactions.AsNoTracking()
            .Where(t => t.UserId == CurrentUserId && t.Date >= allStart && t.Date <= allEnd)
            .Select(t => new { t.Date, t.Type, t.Amount })
            .ToListAsync();

        var result = periods.Select(p => new
        {
            month = p.month,
            year = p.year,
            label = new DateTime(p.year, p.month, 1).ToString("MMM yyyy"),
            income = transactions.Where(t => t.Date >= p.start && t.Date <= p.end && t.Type == "Income").Sum(t => t.Amount),
            expense = transactions.Where(t => t.Date >= p.start && t.Date <= p.end && t.Type == "Expense").Sum(t => t.Amount),
            invested = transactions.Where(t => t.Date >= p.start && t.Date <= p.end && t.Type == "Investment").Sum(t => t.Amount)
        });

        return Ok(result);
    }

    [HttpGet("summary")]
    public async Task<IActionResult> GetSummary([FromQuery] int? month, [FromQuery] int? year)
    {
        var now = DateTime.Now;
        var m = month ?? now.Month;
        var y = year ?? now.Year;

        var settings = await db.AppSettings.AsNoTracking().FirstOrDefaultAsync(s => s.UserId == CurrentUserId);
        var cutoffDay = settings?.CutoffDay ?? 1;
        var (startDate, endDate) = GetPeriod(cutoffDay, m, y);

        // Identity resolution keeps one Category instance per key, which the GroupBy(t.Category) below relies on.
        var transactions = await db.Transactions
            .AsNoTrackingWithIdentityResolution()
            .Include(t => t.Category)
            .Where(t => t.UserId == CurrentUserId && t.Date >= startDate && t.Date <= endDate)
            .ToListAsync();

        var totalIncome = transactions.Where(t => t.Type == "Income").Sum(t => t.Amount);
        var totalExpense = transactions.Where(t => t.Type == "Expense").Sum(t => t.Amount);
        var totalInvested = transactions.Where(t => t.Type == "Investment").Sum(t => t.Amount);

        var spendingByCategory = transactions
            .Where(t => t.Type == "Expense")
            .GroupBy(t => t.Category)
            .Select(g => new
            {
                categoryId = g.Key?.Id,
                categoryName = g.Key?.Name,
                color = g.Key?.Color,
                amount = g.Sum(t => t.Amount)
            });

        var budgets = await db.Budgets.AsNoTracking()
            .Include(b => b.Category)
            .Where(b => b.UserId == CurrentUserId && b.Month == m && b.Year == y)
            .ToListAsync();

        var budgetVsActual = budgets.Select(b => new
        {
            categoryId = b.CategoryId,
            categoryName = b.Category?.Name,
            target = b.TargetAmount,
            actual = transactions
                .Where(t => t.CategoryId == b.CategoryId && t.Type == "Expense")
                .Sum(t => t.Amount)
        });

        var goals = await db.Goals.AsNoTracking().Where(g => g.UserId == CurrentUserId).ToListAsync();

        return Ok(new
        {
            totalIncome,
            totalExpense,
            totalInvested,
            netBalance = totalIncome - totalExpense,
            spendingByCategory,
            budgetVsActual,
            goals = goals.Select(g => new
            {
                g.Id,
                g.Name,
                g.TargetAmount,
                g.CurrentAmount,
                g.Status
            })
        });
    }

    private const int TodayItemLimit = 5;
    private const int UpcomingDays = 7;
    private const int PlanningDays = 30;
    private const int MileageMargin = 500;

    // The browser sends its own date: the server runs in UTC and may already be on another day.
    [HttpGet("today")]
    public async Task<IActionResult> GetToday([FromQuery] DateOnly? date)
    {
        var today = date ?? DateOnly.FromDateTime(DateTime.Now);
        var soon = today.AddDays(UpcomingDays);
        var horizon = today.AddDays(PlanningDays);

        var transactionQuery = db.Transactions.AsNoTracking()
            .Where(t => t.UserId == CurrentUserId && !t.IsExecuted && t.Date <= soon);
        var transactions = await transactionQuery
            .OrderBy(t => t.Date)
            .ThenBy(t => t.Id)
            .Take(TodayItemLimit)
            .Select(t => new { t.Id, t.Description, t.Amount, t.Type, t.Date })
            .ToListAsync();

        var pantryQuery = db.PantryItems.AsNoTracking()
            .Where(p => p.UserId == CurrentUserId && p.ExpiresAt != null && p.ExpiresAt <= soon);
        var pantry = await pantryQuery
            .OrderBy(p => p.ExpiresAt)
            .ThenBy(p => p.Name)
            .Take(TodayItemLimit)
            .Select(p => new { p.Id, p.Name, p.Quantity, p.UnitType, p.ExpiresAt })
            .ToListAsync();

        var goalQuery = db.Goals.AsNoTracking()
            .Where(g => g.UserId == CurrentUserId && g.Status == "Active" && g.Deadline <= horizon);
        var goals = await goalQuery
            .OrderBy(g => g.Deadline)
            .ThenBy(g => g.Name)
            .Take(TodayItemLimit)
            .Select(g => new { g.Id, g.Name, g.Deadline, g.TargetAmount, g.CurrentAmount })
            .ToListAsync();

        var maintenance = await GetDueMaintenance(today, horizon);

        return Ok(new
        {
            transactions = new { total = await transactionQuery.CountAsync(), items = transactions },
            maintenance = new { total = maintenance.Count, items = maintenance.Take(TodayItemLimit) },
            pantry = new { total = await pantryQuery.CountAsync(), items = pantry },
            goals = new { total = await goalQuery.CountAsync(), items = goals }
        });
    }

    private record DueMaintenance(int ReminderId, string VehicleName, string Type, DateOnly? NextDate, int? RemainingMileage, bool Overdue);

    private async Task<List<DueMaintenance>> GetDueMaintenance(DateOnly today, DateOnly horizon)
    {
        var vehicles = await db.Vehicles.AsNoTracking()
            .Where(v => v.UserId == CurrentUserId)
            .Select(v => new { v.Id, v.Name, v.CurrentMileage })
            .ToDictionaryAsync(v => v.Id);
        var vehicleIds = vehicles.Keys.ToList();

        var reminders = await db.VehicleReminders.AsNoTracking()
            .Where(r => vehicleIds.Contains(r.VehicleId) && !r.IsDone)
            .ToListAsync();

        var records = await db.VehicleMaintenances.AsNoTracking()
            .Where(m => vehicleIds.Contains(m.VehicleId))
            .ToListAsync();

        // Only the newest record of each vehicle and type says when the next service is due.
        var latest = records
            .GroupBy(m => (m.VehicleId, m.Type))
            .ToDictionary(g => g.Key, g => g.OrderByDescending(m => m.Date).ThenByDescending(m => m.Id).First());

        var due = new List<DueMaintenance>();

        foreach (var reminder in reminders)
        {
            if (!latest.TryGetValue((reminder.VehicleId, reminder.Type), out var record))
                continue;

            var vehicle = vehicles[reminder.VehicleId];
            int? remaining = null;

            if (record.NextMileage != null)
                remaining = record.NextMileage - vehicle.CurrentMileage;

            var dueByDate = record.NextDate != null && record.NextDate <= horizon;
            var dueByMileage = remaining != null && remaining <= MileageMargin;

            if (!dueByDate && !dueByMileage)
                continue;

            var overdue = (record.NextDate != null && record.NextDate < today) || (remaining != null && remaining < 0);
            due.Add(new DueMaintenance(reminder.Id, vehicle.Name, reminder.Type, record.NextDate, remaining, overdue));
        }

        return due
            .OrderByDescending(m => m.Overdue)
            .ThenBy(m => m.NextDate ?? DateOnly.MaxValue)
            .ThenBy(m => m.RemainingMileage ?? int.MaxValue)
            .ToList();
    }

    private static (DateOnly start, DateOnly end) GetPeriod(int cutoffDay, int month, int year)
    {
        var day = Math.Min(cutoffDay, DateTime.DaysInMonth(year, month));
        var start = new DateOnly(year, month, day);
        var end = DateOnly.FromDateTime(new DateTime(year, month, day).AddMonths(1).AddDays(-1));
        return (start, end);
    }
}
