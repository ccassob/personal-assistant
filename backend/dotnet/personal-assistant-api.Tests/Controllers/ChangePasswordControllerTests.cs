using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using FluentAssertions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using PersonalAssistant.Api.Models;

namespace PersonalAssistant.Tests.Controllers;

public class ChangePasswordControllerTests : IClassFixture<PersonalAssistantApiFactory>
{
    private const string OldPassword = "OldPassword1";
    private const string NewPassword = "NewPassword2";
    private const string Email = "test@example.com";

    private readonly HttpClient _client;
    private readonly PersonalAssistantApiFactory _factory;

    public ChangePasswordControllerTests(PersonalAssistantApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
        factory.ResetDatabase();
    }

    private async Task CreateCurrentUser(string? password)
    {
        using var scope = _factory.Services.CreateScope();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
        var user = new IdentityUser { Id = TestAuthHandler.UserId, UserName = Email, Email = Email };
        IdentityResult result;

        if (password is null)
            result = await users.CreateAsync(user);
        else
            result = await users.CreateAsync(user, password);

        result.Succeeded.Should().BeTrue();
    }

    private Task<HttpResponseMessage> Change(string? currentPassword, string newPassword)
    {
        return _client.PostAsJsonAsync("/api/auth/password", new { currentPassword, newPassword });
    }

    private async Task<bool> CanLogin(string password)
    {
        var response = await _client.PostAsJsonAsync("/api/auth/login", new { email = Email, password });

        return response.IsSuccessStatusCode;
    }

    private async Task<bool> HasPassword()
    {
        var json = await _client.GetFromJsonAsync<JsonElement>("/api/auth/password");

        return json.GetProperty("hasPassword").GetBoolean();
    }

    [Fact]
    public async Task Change_ReplacesPassword_WhenCurrentIsCorrect()
    {
        await CreateCurrentUser(OldPassword);

        var response = await Change(OldPassword, NewPassword);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await CanLogin(NewPassword)).Should().BeTrue();
        (await CanLogin(OldPassword)).Should().BeFalse();
    }

    [Theory]
    [InlineData("WrongPassword1", NewPassword)]
    [InlineData(null, NewPassword)]
    [InlineData(OldPassword, "short1")]
    public async Task Change_ReturnsBadRequest_AndKeepsOldPassword(string? current, string next)
    {
        await CreateCurrentUser(OldPassword);

        var response = await Change(current, next);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await CanLogin(OldPassword)).Should().BeTrue();
    }

    [Fact]
    public async Task Change_IsBlocked_AfterFiveWrongCurrentPasswords()
    {
        await CreateCurrentUser(OldPassword);

        for (var attempt = 0; attempt < 5; attempt++)
            await Change("WrongPassword1", NewPassword);

        var response = await Change(OldPassword, NewPassword);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Too many failed attempts");
    }

    [Fact]
    public async Task Change_RecordsFailureAndSuccess()
    {
        await CreateCurrentUser(OldPassword);

        await Change("WrongPassword1", NewPassword);
        await Change(OldPassword, NewPassword);

        _factory.GetAll<SecurityEvent>().OrderBy(e => e.Id).Select(e => e.Type)
            .Should().Equal(SecurityEventType.PasswordChangeFailed, SecurityEventType.PasswordChanged);
        // Without a display name the email stands in for it.
        _factory.GetAll<SecurityEvent>().Should().OnlyContain(e => e.UserName == Email && e.Email == Email);
    }

    [Fact]
    public async Task Change_SetsFirstPassword_ForAccountWithoutOne()
    {
        await CreateCurrentUser(null);
        (await HasPassword()).Should().BeFalse();

        var response = await Change(null, NewPassword);

        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await HasPassword()).Should().BeTrue();
        (await CanLogin(NewPassword)).Should().BeTrue();
    }
}
