namespace PersonalAssistant.Api.Services;

// Billing period shared by the assistant context. Same rule as the private GetPeriod copies in
// TransactionsController and DashboardController: it starts on CutoffDay and ends the day before
// CutoffDay of the next month.
public static class BillingPeriod
{
    public static (DateOnly start, DateOnly end) Get(int cutoffDay, int month, int year)
    {
        var day = Math.Min(cutoffDay, DateTime.DaysInMonth(year, month));
        var start = new DateOnly(year, month, day);
        var end = DateOnly.FromDateTime(new DateTime(year, month, day).AddMonths(1).AddDays(-1));

        return (start, end);
    }
}
