using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;

namespace PersonalAssistant.Tests;

public class CorsTests(PersonalAssistantApiFactory factory) : IClassFixture<PersonalAssistantApiFactory>
{
    private const string Allowed = "http://allowed.example";

    private async Task<HttpResponseMessage> Preflight(string origin)
    {
        var client = factory.WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["Cors:AllowedOrigins"] = $"http://other.example, {Allowed}",
            }))).CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Options, "/api/auth/login");
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");

        return await client.SendAsync(request);
    }

    [Fact]
    public async Task Preflight_AllowsConfiguredOrigin()
    {
        var response = await Preflight(Allowed);

        response.Headers.GetValues("Access-Control-Allow-Origin").Should().Equal(Allowed);
    }

    [Fact]
    public async Task Preflight_DoesNotAllowUnknownOrigin()
    {
        var response = await Preflight("http://evil.example");

        response.Headers.Contains("Access-Control-Allow-Origin").Should().BeFalse();
    }
}
