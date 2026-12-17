using FluentAssertions;
using Microsoft.Extensions.DependencyInjection;
using PersonalAssistant.Api.Models;
using PersonalAssistant.Api.Services;

namespace PersonalAssistant.Tests.Services;

public class AssistantContextBuilderTests : IClassFixture<PersonalAssistantApiFactory>
{
    private const string OtherUserId = "other-user";

    private readonly PersonalAssistantApiFactory _factory;

    public AssistantContextBuilderTests(PersonalAssistantApiFactory factory)
    {
        _factory = factory;
        factory.ResetDatabase();
    }

    private async Task<string> BuildAsync(DateOnly today)
    {
        using var scope = _factory.Services.CreateScope();
        var builder = scope.ServiceProvider.GetRequiredService<AssistantContextBuilder>();

        return await builder.BuildAsync(TestAuthHandler.UserId, today);
    }

    private int SeedCategory(string name, string userId = TestAuthHandler.UserId)
    {
        return _factory.Seed(new Category { Name = name, Type = "Expense", UserId = userId });
    }

    private void SeedTransaction(int categoryId, decimal amount, DateOnly date, string type = "Expense", string userId = TestAuthHandler.UserId)
    {
        _factory.Seed(new Transaction
        {
            Date = date,
            Amount = amount,
            Description = "x",
            Type = type,
            CategoryId = categoryId,
            UserId = userId,
        });
    }

    [Fact]
    public async Task Build_SummarizesCurrentPeriod_ByCategory()
    {
        var food = SeedCategory("Comida");
        SeedTransaction(food, 100m, new DateOnly(2027, 3, 5));
        SeedTransaction(food, 50m, new DateOnly(2027, 3, 10));
        SeedTransaction(food, 999m, new DateOnly(2027, 2, 10));
        SeedTransaction(food, 2000m, new DateOnly(2027, 3, 1), "Income");

        var context = await BuildAsync(new DateOnly(2027, 3, 15));

        context.Should().Contain("Gastos: 150.00");
        context.Should().Contain("Ingresos: 2,000.00");
        context.Should().Contain("- Comida: 150.00");
    }

    [Fact]
    public async Task Build_ExcludesOtherUsersData()
    {
        var mine = SeedCategory("Mía");
        var theirs = SeedCategory("Ajena", OtherUserId);
        SeedTransaction(mine, 10m, new DateOnly(2027, 3, 5));
        SeedTransaction(theirs, 777m, new DateOnly(2027, 3, 5), userId: OtherUserId);
        _factory.Seed(new Account { Name = "Cuenta ajena", Amount = 555m, UserId = OtherUserId });
        _factory.Seed(new Goal { Name = "Meta ajena", Status = "Active", UserId = OtherUserId });

        var context = await BuildAsync(new DateOnly(2027, 3, 15));

        context.Should().Contain("Mía");
        context.Should().NotContain("Ajena").And.NotContain("Cuenta ajena").And.NotContain("Meta ajena").And.NotContain("777");
    }

    [Fact]
    public async Task Build_UsesPreviousPeriod_BeforeCutoffDay()
    {
        _factory.Seed(new AppSettings { CutoffDay = 20, UserId = TestAuthHandler.UserId });
        var food = SeedCategory("Comida");
        SeedTransaction(food, 40m, new DateOnly(2027, 2, 25));
        SeedTransaction(food, 900m, new DateOnly(2027, 3, 25));

        var context = await BuildAsync(new DateOnly(2027, 3, 10));

        context.Should().Contain("2027-02-20 a 2027-03-19");
        context.Should().Contain("Gastos: 40.00");
    }

    [Fact]
    public async Task Build_ComputesLoanBalanceFromPayments()
    {
        var loanId = _factory.Seed(new Loan
        {
            Name = "Auto",
            LoanAmount = 10000m,
            MonthlyPayment = 500m,
            InterestRate = 7.5m,
            TermMonths = 24,
            StartDate = new DateOnly(2026, 1, 1),
            UserId = TestAuthHandler.UserId,
        });
        _factory.Seed(new LoanPayment { LoanId = loanId, PrincipalAmount = 400m, AdditionalPrincipal = 100m, UserId = TestAuthHandler.UserId });

        var context = await BuildAsync(new DateOnly(2027, 3, 15));

        context.Should().Contain("Auto").And.Contain("saldo pendiente 9,500.00");
    }
}
