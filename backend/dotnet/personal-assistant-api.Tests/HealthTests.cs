using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;

namespace PersonalAssistant.Tests;

public class HealthTests(PersonalAssistantApiFactory factory) : IClassFixture<PersonalAssistantApiFactory>
{
    [Fact]
    public async Task Ready_IsReachableUnderApiPrefix()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.GetAsync("/api/health/ready");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }
}
