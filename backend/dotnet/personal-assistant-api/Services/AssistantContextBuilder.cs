using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using PersonalAssistant.Api.Data;

namespace PersonalAssistant.Api.Services;

// Builds the compact plain-text summary of the user's finances that is injected into the chatbot prompt.
// Only financial data of the given user goes in (never Fertility or other personal modules).
public class AssistantContextBuilder(PersonalAssistantDbContext db)
{
    private const int TopCategories = 10;
    private const int MaxGoals = 10;

    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    public async Task<string> BuildAsync(string userId, DateOnly today, CancellationToken ct = default)
    {
        var settings = await db.AppSettings.AsNoTracking().FirstOrDefaultAsync(s => s.UserId == userId, ct);
        var cutoffDay = settings?.CutoffDay ?? 1;

        var month = today.Month;
        var year = today.Year;
        if (today.Day < cutoffDay)
        {
            month--;
            if (month == 0)
            {
                month = 12;
                year--;
            }
        }

        var (start, end) = BillingPeriod.Get(cutoffDay, month, year);

        var sb = new StringBuilder();
        sb.AppendLine($"Fecha de hoy: {today:yyyy-MM-dd}");
        sb.AppendLine($"Periodo de facturación actual: {start:yyyy-MM-dd} a {end:yyyy-MM-dd} (mes {month}/{year}, día de corte {cutoffDay})");

        await AppendPeriodSummaryAsync(sb, userId, start, end, month, year, ct);
        await AppendAccountsAsync(sb, userId, ct);
        await AppendLoansAsync(sb, userId, ct);
        await AppendGoalsAsync(sb, userId, ct);
        await AppendCreditCardsAsync(sb, userId, today, ct);

        return sb.ToString();
    }

    private async Task AppendPeriodSummaryAsync(
        StringBuilder sb, string userId, DateOnly start, DateOnly end, int month, int year, CancellationToken ct)
    {
        var transactions = await db.Transactions.AsNoTracking()
            .Where(t => t.UserId == userId && t.Date >= start && t.Date <= end)
            .Select(t => new { t.Type, t.Amount, t.CategoryId, CategoryName = t.Category!.Name })
            .ToListAsync(ct);

        var income = transactions.Where(t => t.Type == "Income").Sum(t => t.Amount);
        var expense = transactions.Where(t => t.Type == "Expense").Sum(t => t.Amount);
        var invested = transactions.Where(t => t.Type == "Investment").Sum(t => t.Amount);

        sb.AppendLine();
        sb.AppendLine("## Resumen del periodo");
        sb.AppendLine($"Ingresos: {Money(income)} | Gastos: {Money(expense)} | Inversión: {Money(invested)} | Balance neto (ingresos - gastos): {Money(income - expense)}");

        var byCategory = transactions
            .Where(t => t.Type == "Expense")
            .GroupBy(t => new { t.CategoryId, t.CategoryName })
            .Select(g => new { Name = g.Key.CategoryName ?? "Sin categoría", Amount = g.Sum(t => t.Amount), g.Key.CategoryId })
            .OrderByDescending(g => g.Amount)
            .ToList();

        if (byCategory.Count > 0)
        {
            sb.AppendLine("Gasto por categoría (mayores primero):");
            foreach (var category in byCategory.Take(TopCategories))
            {
                sb.AppendLine($"- {category.Name}: {Money(category.Amount)}");
            }

            if (byCategory.Count > TopCategories)
            {
                var rest = byCategory.Skip(TopCategories).Sum(c => c.Amount);
                sb.AppendLine($"- Otras {byCategory.Count - TopCategories} categorías: {Money(rest)}");
            }
        }

        var budgets = await db.Budgets.AsNoTracking()
            .Where(b => b.UserId == userId && b.Month == month && b.Year == year)
            .Select(b => new { b.CategoryId, Name = b.Category!.Name, b.TargetAmount })
            .ToListAsync(ct);

        if (budgets.Count > 0)
        {
            sb.AppendLine("Límites del mes (límite vs. gastado):");
            foreach (var budget in budgets.OrderBy(b => b.Name ?? ""))
            {
                var spent = byCategory.Where(c => c.CategoryId == budget.CategoryId).Sum(c => c.Amount);
                sb.AppendLine($"- {budget.Name ?? "Sin categoría"}: límite {Money(budget.TargetAmount)}, gastado {Money(spent)}");
            }
        }
    }

    private async Task AppendAccountsAsync(StringBuilder sb, string userId, CancellationToken ct)
    {
        var accounts = await db.Accounts.AsNoTracking()
            .Where(a => a.UserId == userId)
            .OrderBy(a => a.Name)
            .ToListAsync(ct);

        if (accounts.Count == 0)
        {
            return;
        }

        sb.AppendLine();
        sb.AppendLine("## Cuentas");
        foreach (var account in accounts)
        {
            sb.AppendLine($"- {account.Name} ({account.AccountType}): {Money(account.Amount)} (actualizada {account.LastModified:yyyy-MM-dd})");
        }
    }

    private async Task AppendLoansAsync(StringBuilder sb, string userId, CancellationToken ct)
    {
        var loans = await db.Loans.AsNoTracking()
            .Where(l => l.UserId == userId)
            .OrderBy(l => l.Name)
            .ToListAsync(ct);

        if (loans.Count == 0)
        {
            return;
        }

        var loanIds = loans.Select(l => l.Id).ToList();
        var paid = await db.LoanPayments.AsNoTracking()
            .Where(p => p.UserId == userId && loanIds.Contains(p.LoanId))
            .GroupBy(p => p.LoanId)
            .Select(g => new { LoanId = g.Key, Principal = g.Sum(p => p.PrincipalAmount + p.AdditionalPrincipal) })
            .ToDictionaryAsync(g => g.LoanId, g => g.Principal, ct);

        sb.AppendLine();
        sb.AppendLine("## Préstamos");
        foreach (var loan in loans)
        {
            paid.TryGetValue(loan.Id, out var principalPaid);
            var balance = loan.LoanAmount - principalPaid;
            var line = $"- {loan.Name}: monto {Money(loan.LoanAmount)}, saldo pendiente {Money(balance)}, cuota mensual {Money(loan.MonthlyPayment)}, "
                + $"interés {loan.InterestRate.ToString("0.##", Invariant)}%, plazo {loan.TermMonths} meses, inicio {loan.StartDate:yyyy-MM-dd}";

            if (loan.GoalAmount != null && loan.GoalDate != null)
            {
                line += $", meta: bajar a {Money(loan.GoalAmount.Value)} antes de {loan.GoalDate:yyyy-MM-dd}";
            }

            sb.AppendLine(line);
        }
    }

    private async Task AppendGoalsAsync(StringBuilder sb, string userId, CancellationToken ct)
    {
        var goals = await db.Goals.AsNoTracking()
            .Where(g => g.UserId == userId && g.Status == "Active")
            .OrderBy(g => g.Deadline)
            .Take(MaxGoals)
            .ToListAsync(ct);

        if (goals.Count == 0)
        {
            return;
        }

        sb.AppendLine();
        sb.AppendLine("## Metas activas");
        foreach (var goal in goals)
        {
            sb.AppendLine($"- {goal.Name}: {Money(goal.CurrentAmount)} de {Money(goal.TargetAmount)}, fecha límite {goal.Deadline:yyyy-MM-dd}");
        }
    }

    private async Task AppendCreditCardsAsync(StringBuilder sb, string userId, DateOnly today, CancellationToken ct)
    {
        var rows = await db.CreditCardTransactions.AsNoTracking()
            .Where(t => t.UserId == userId && t.Type == "Expense" && t.Date.Month == today.Month && t.Date.Year == today.Year)
            .GroupBy(t => t.CreditCardCategoryId)
            .Select(g => new { CategoryId = g.Key, Amount = g.Sum(t => t.Amount) })
            .ToListAsync(ct);

        if (rows.Count == 0)
        {
            return;
        }

        var categoryIds = rows.Where(r => r.CategoryId != null).Select(r => r.CategoryId!.Value).ToList();
        var names = await db.CreditCardCategories.AsNoTracking()
            .Where(c => c.UserId == userId && categoryIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Name, ct);

        sb.AppendLine();
        sb.AppendLine($"## Tarjetas de crédito (gasto del mes calendario {today.Month}/{today.Year})");
        foreach (var row in rows.OrderByDescending(r => r.Amount))
        {
            var name = "Sin categoría";
            if (row.CategoryId != null && names.TryGetValue(row.CategoryId.Value, out var found))
            {
                name = found;
            }

            sb.AppendLine($"- {name}: {Money(row.Amount)}");
        }
    }

    private static string Money(decimal amount)
    {
        return amount.ToString("N2", Invariant);
    }
}
