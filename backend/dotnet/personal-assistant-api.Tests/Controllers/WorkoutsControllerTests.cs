using System.Net;
using System.Net.Http.Json;
using PersonalAssistant.Api.Models;

namespace PersonalAssistant.Tests.Controllers;

public class WorkoutsControllerTests : IClassFixture<PersonalAssistantApiFactory>
{
    private readonly PersonalAssistantApiFactory _factory;
    private readonly HttpClient _client;

    public WorkoutsControllerTests(PersonalAssistantApiFactory factory)
    {
        _factory = factory;
        _factory.ResetDatabase();
        _client = factory.CreateClient();
    }

    private static WorkoutSessionRequest Request(int effort = 7)
    {
        return new WorkoutSessionRequest { Date = new DateOnly(2026, 12, 20), MuscleGroups = ["Piernas"], DurationMinutes = 60, Effort = effort };
    }

    [Fact]
    public async Task CreateSession_ReturnsLoad()
    {
        var response = await _client.PostAsJsonAsync("/api/workouts/sessions", Request());

        var created = await response.Content.ReadFromJsonAsync<WorkoutSessionDto>();
        Assert.Equal(420, created!.Load);
    }

    [Fact]
    public async Task Exercises_AreSavedReplacedAndTotalled()
    {
        var request = Request();
        request.Exercises =
        [
            new() { Name = "Press banca", Sets = [new() { Reps = 10, Weight = 100 }, new() { Reps = 8, Weight = 110 }] },
            new() { Name = "Farmer walk", Unit = "kg", Sets = [new() { Seconds = 40, Weight = 64 }] },
        ];
        var response = await _client.PostAsJsonAsync("/api/workouts/sessions", request);
        var created = await response.Content.ReadFromJsonAsync<WorkoutSessionDto>();

        request.Exercises.RemoveAt(0);
        await _client.PutAsJsonAsync($"/api/workouts/sessions/{created!.Id}", request);
        var list = await _client.GetFromJsonAsync<List<WorkoutSessionDto>>("/api/workouts/sessions");

        Assert.Equal(1880, created.Exercises[0].Volume);
        var walk = Assert.Single(list![0].Exercises);
        Assert.Equal(40, walk.Seconds);
        Assert.Equal("kg", walk.Unit);
    }

    [Fact]
    public async Task SetWithoutRepsOrTime_ReturnsBadRequest()
    {
        var request = Request();
        request.Exercises = [new() { Name = "Sentadilla", Sets = [new() { Weight = 100 }] }];

        var response = await _client.PostAsJsonAsync("/api/workouts/sessions", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task CreateSession_InvalidEffort_ReturnsBadRequest()
    {
        var response = await _client.PostAsJsonAsync("/api/workouts/sessions", Request(11));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task OtherUsersSession_IsNotListedOrDeletable()
    {
        var other = new WorkoutSession { Date = new DateOnly(2026, 12, 20), DurationMinutes = 30, Effort = 5, UserId = "someone-else" };
        _factory.Seed(other);

        var list = await _client.GetFromJsonAsync<List<WorkoutSessionDto>>("/api/workouts/sessions");
        var delete = await _client.DeleteAsync($"/api/workouts/sessions/{other.Id}");

        Assert.Empty(list!);
        Assert.Equal(HttpStatusCode.NotFound, delete.StatusCode);
    }

    [Fact]
    public async Task CheckIn_UpsertsAndProducesScore()
    {
        var checkIn = new DailyCheckInRequest { SleepHours = 8, SleepQuality = 5, Soreness = 1, Fatigue = 1, Stress = 1 };

        await _client.PutAsJsonAsync("/api/workouts/checkins/2026-12-21", checkIn);
        await _client.PutAsJsonAsync("/api/workouts/checkins/2026-12-21", checkIn);
        var readiness = await _client.GetFromJsonAsync<ReadinessDto>("/api/workouts/readiness?date=2026-12-21");

        Assert.Equal(100, readiness!.Score);
    }

    [Fact]
    public async Task MissingCheckIn_ReturnsNoContent()
    {
        var response = await _client.GetAsync("/api/workouts/checkins/2026-12-21");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }
}
