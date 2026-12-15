using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using PersonalAssistant.Api.Models;

namespace PersonalAssistant.Tests.Controllers;

public class SecurityEventsControllerTests : IClassFixture<PersonalAssistantApiFactory>
{
    private const string Email = "ana@example.com";
    private const string Password = "Password1";

    private readonly HttpClient _client;
    private readonly PersonalAssistantApiFactory _factory;

    public SecurityEventsControllerTests(PersonalAssistantApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
        factory.ResetDatabase();
    }

    private Task<HttpResponseMessage> Register()
    {
        return _client.PostAsJsonAsync("/api/auth/register", new { email = Email, password = Password, displayName = "Ana" });
    }

    private Task<HttpResponseMessage> Login(string password = Password, string email = Email)
    {
        return _client.PostAsJsonAsync("/api/auth/login", new { email, password });
    }

    private List<string> Types()
    {
        return _factory.GetAll<SecurityEvent>().OrderBy(e => e.Id).Select(e => e.Type).ToList();
    }

    [Fact]
    public async Task Login_RecordsSuccess_WithIpAndUserAgent()
    {
        await Register();
        _client.DefaultRequestHeaders.Add("User-Agent", "TestBrowser");
        _client.DefaultRequestHeaders.Add("X-Forwarded-For", "203.0.113.7, 10.0.0.1");

        await Login();

        var recorded = _factory.GetAll<SecurityEvent>().Single();
        recorded.Type.Should().Be(SecurityEventType.SignInPassword);
        recorded.UserName.Should().Be("Ana");
        recorded.Email.Should().Be(Email);
        recorded.IpAddress.Should().Be("203.0.113.7");
        recorded.UserAgent.Should().Be("TestBrowser");
        recorded.OccurredAt.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromMinutes(1));
    }

    [Fact]
    public async Task Login_RecordsFailuresAndLock_ButNothingWhileLocked()
    {
        await Register();

        for (var attempt = 0; attempt < 8; attempt++)
            await Login("WrongPassword1");

        var failed = SecurityEventType.SignInFailed;
        Types().Should().Equal(failed, failed, failed, failed, failed, SecurityEventType.AccountLocked);
    }

    [Fact]
    public async Task Login_RecordsNothing_ForUnknownEmail()
    {
        await Login(email: "ghost@example.com");

        _factory.CountAll<SecurityEvent>().Should().Be(0);
    }

    [Fact]
    public async Task List_ReturnsOnlyOwnEvents_NewestFirst_Paged()
    {
        var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        _factory.SeedMany(Enumerable.Range(0, 60).Select(i => new SecurityEvent
        {
            UserId = TestAuthHandler.UserId,
            Type = SecurityEventType.SignInGoogle,
            OccurredAt = start.AddMinutes(i),
        }));
        _factory.Seed(new SecurityEvent { UserId = "other", Type = SecurityEventType.AccountLocked, OccurredAt = start.AddDays(1) });

        var result = await _client.GetFromJsonAsync<JsonElement>("/api/auth/security-events?page=1&pageSize=25");
        var events = result.GetProperty("items");

        events.GetArrayLength().Should().Be(25);
        result.GetProperty("total").GetInt32().Should().Be(60);
        result.GetProperty("totalPages").GetInt32().Should().Be(3);
        events[0].GetProperty("occurredAt").GetDateTime().Should().Be(start.AddMinutes(59));
        events.EnumerateArray().Select(e => e.GetProperty("type").GetString()).Should().NotContain(SecurityEventType.AccountLocked);
    }

    [Fact]
    public async Task List_SecondPage_ReturnsNextOlderEvents_AndClampsOutOfRangePage()
    {
        var start = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        _factory.SeedMany(Enumerable.Range(0, 25).Select(i => new SecurityEvent
        {
            UserId = TestAuthHandler.UserId,
            Type = SecurityEventType.SignInGoogle,
            OccurredAt = start.AddMinutes(i),
        }));

        var second = await _client.GetFromJsonAsync<JsonElement>("/api/auth/security-events?page=2&pageSize=20");
        var beyond = await _client.GetFromJsonAsync<JsonElement>("/api/auth/security-events?page=99&pageSize=20");

        second.GetProperty("items").GetArrayLength().Should().Be(5);
        second.GetProperty("items")[0].GetProperty("occurredAt").GetDateTime().Should().Be(start.AddMinutes(4));
        beyond.GetProperty("page").GetInt32().Should().Be(2);
    }
}
