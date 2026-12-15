using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using PersonalAssistant.Api.Models;
using PersonalAssistant.Api.Services;

namespace PersonalAssistant.Tests.Controllers;

public class FertilityControllerTests : IClassFixture<PersonalAssistantApiFactory>
{
    private readonly HttpClient _client;
    private readonly PersonalAssistantApiFactory _factory;

    public FertilityControllerTests(PersonalAssistantApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
        factory.ResetDatabase();
    }

    [Fact]
    public async Task PutLog_CreatesThenUpdatesSameDay()
    {
        var first = await _client.PutAsJsonAsync("/api/fertility/logs/2026-03-01", new CycleDayLogRequest { Flow = "Medium", BreastTenderness = 1 });
        var second = await _client.PutAsJsonAsync("/api/fertility/logs/2026-03-01", new CycleDayLogRequest { Flow = "Light", BreastTenderness = 2, BasalTemp = 36.4m });

        first.StatusCode.Should().Be(HttpStatusCode.OK);
        second.StatusCode.Should().Be(HttpStatusCode.OK);

        var logs = await _client.GetFromJsonAsync<CycleDayLogDto[]>("/api/fertility/logs");
        logs.Should().ContainSingle();
        logs![0].Flow.Should().Be("Light");
        logs[0].BasalTemp.Should().Be(36.4m);
    }

    [Fact]
    public async Task PutLog_InvalidValues_ReturnsBadRequest()
    {
        var response = await _client.PutAsJsonAsync("/api/fertility/logs/2026-03-01", new CycleDayLogRequest { Flow = "Bogus" });
        var tenderness = await _client.PutAsJsonAsync("/api/fertility/logs/2026-03-01", new CycleDayLogRequest { BreastTenderness = 9 });

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        tenderness.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GetLogs_ReturnsOnlyOwnLogs()
    {
        _factory.Seed(new CycleDayLog { Date = new DateOnly(2026, 3, 1), Flow = "Medium", UserId = TestAuthHandler.UserId });
        _factory.Seed(new CycleDayLog { Date = new DateOnly(2026, 3, 2), Flow = "Medium", UserId = "other-user" });

        var logs = await _client.GetFromJsonAsync<CycleDayLogDto[]>("/api/fertility/logs");

        logs.Should().ContainSingle();
        logs![0].Date.Should().Be(new DateOnly(2026, 3, 1));
    }

    [Fact]
    public async Task DeleteLog_RemovesOwnAndNotFoundOtherwise()
    {
        _factory.Seed(new CycleDayLog { Date = new DateOnly(2026, 3, 1), Flow = "Medium", UserId = TestAuthHandler.UserId });
        _factory.Seed(new CycleDayLog { Date = new DateOnly(2026, 3, 2), Flow = "Medium", UserId = "other-user" });

        var own = await _client.DeleteAsync("/api/fertility/logs/2026-03-01");
        var theirs = await _client.DeleteAsync("/api/fertility/logs/2026-03-02");

        own.StatusCode.Should().Be(HttpStatusCode.NoContent);
        theirs.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Calendar_ReturnsOneEntryPerDayOfMonth()
    {
        for (var i = 0; i < 3; i++)
        {
            var start = new DateOnly(2026, 1, 1).AddDays(28 * i);
            for (var d = 0; d < 5; d++)
            {
                _factory.Seed(new CycleDayLog { Date = start.AddDays(d), Flow = "Medium", UserId = TestAuthHandler.UserId });
            }
        }

        var days = await _client.GetFromJsonAsync<CycleDayInfo[]>("/api/fertility/calendar?month=3&year=2026&today=2026-03-10");

        days.Should().HaveCount(31);
        days!.Any(d => d.State == CycleStates.Period).Should().BeTrue();
    }

    [Fact]
    public async Task Calendar_InvalidMonth_ReturnsBadRequest()
    {
        var response = await _client.GetAsync("/api/fertility/calendar?month=13&year=2026");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Summary_WithoutData_ReturnsLowConfidence()
    {
        var summary = await _client.GetFromJsonAsync<CycleSummary>("/api/fertility/summary?today=2026-03-10");

        summary!.Confidence.Should().Be("Low");
        summary.NextPeriodStart.Should().BeNull();
    }
}
