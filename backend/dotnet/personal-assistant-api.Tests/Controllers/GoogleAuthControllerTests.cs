using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using PersonalAssistant.Api.Services;

namespace PersonalAssistant.Tests.Controllers;

public class GoogleAuthControllerTests : IClassFixture<PersonalAssistantApiFactory>
{
    private const string Email = "ana@gmail.com";
    private const string AllowedEmail = "new@gmail.com";

    private readonly PersonalAssistantApiFactory _factory;
    private readonly FakeValidator _validator = new();
    private readonly HttpClient _client;

    private record TokenResponse(string Token);

    private class FakeValidator : IGoogleTokenValidator
    {
        public GoogleIdentity? Identity { get; set; }

        public Task<GoogleIdentity?> ValidateAsync(string credential)
        {
            return Task.FromResult(Identity);
        }
    }

    public GoogleAuthControllerTests(PersonalAssistantApiFactory factory)
    {
        _factory = factory;
        factory.ResetDatabase();
        _client = CreateClient("test-client-id");
    }

    private HttpClient CreateClient(string clientId)
    {
        return _factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["GoogleAuth:ClientId"] = clientId,
                ["GoogleAuth:AllowedEmails"] = $"other@gmail.com, {AllowedEmail}",
            }));
            builder.ConfigureTestServices(services => services.AddSingleton<IGoogleTokenValidator>(_validator));
        }).CreateClient();
    }

    private static GoogleIdentity Identity(string email = Email, string subject = "sub-1", bool verified = true, string? domain = null)
    {
        return new GoogleIdentity(subject, email, verified, domain, "Ana Google");
    }

    private Task<HttpResponseMessage> SignIn()
    {
        return _client.PostAsJsonAsync("/api/auth/google", new { credential = "token" });
    }

    private static async Task<string> UserId(HttpResponseMessage response)
    {
        var body = await response.Content.ReadFromJsonAsync<TokenResponse>();
        var token = new JwtSecurityTokenHandler().ReadJwtToken(body!.Token);

        return token.Claims.First(c => c.Type == ClaimTypes.NameIdentifier || c.Type == "nameid").Value;
    }

    [Fact]
    public async Task SignIn_LinksExistingAccount_ByEmail_KeepingItsUserId()
    {
        await _client.PostAsJsonAsync("/api/auth/register", new { email = Email, password = "Password1", displayName = "Ana" });
        var existing = _factory.GetAll<IdentityUser>().Single();
        _validator.Identity = Identity();

        var response = await SignIn();

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await UserId(response)).Should().Be(existing.Id);
        _factory.CountAll<IdentityUser>().Should().Be(1);
        _factory.GetAll<IdentityUserLogin<string>>().Single().ProviderKey.Should().Be("sub-1");
    }

    [Fact]
    public async Task SignIn_CreatesAccountOnce_ForAllowedEmail()
    {
        _validator.Identity = Identity(AllowedEmail);

        var first = await UserId(await SignIn());
        var second = await UserId(await SignIn());

        second.Should().Be(first);
        _factory.CountAll<PersonalAssistant.Api.Models.SecurityEvent>().Should().Be(2);
        _factory.CountAll<IdentityUser>().Should().Be(1);
    }

    [Fact]
    public async Task SignIn_ReturnsUnauthorized_ForUnknownEmailNotAllowed()
    {
        _validator.Identity = Identity("stranger@gmail.com");

        var response = await SignIn();

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        _factory.CountAll<IdentityUser>().Should().Be(0);
    }

    [Theory]
    [InlineData(false, "gmail.com")]
    [InlineData(true, "example.com")]
    public async Task SignIn_ReturnsUnauthorized_WhenEmailCannotBeTrusted(bool verified, string domain)
    {
        var email = $"ana@{domain}";
        await _client.PostAsJsonAsync("/api/auth/register", new { email, password = "Password1", displayName = "Ana" });
        _validator.Identity = Identity(email, verified: verified);

        var response = await SignIn();

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        _factory.CountAll<IdentityUserLogin<string>>().Should().Be(0);
    }

    [Fact]
    public async Task SignIn_ReturnsUnauthorized_WhenTokenIsInvalid()
    {
        _validator.Identity = null;

        var response = await SignIn();

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task SignIn_ReturnsNotFound_WhenNotConfigured()
    {
        var client = CreateClient("");

        var response = await client.PostAsJsonAsync("/api/auth/google", new { credential = "token" });

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
