using Microsoft.AspNetCore.Mvc.Testing;

namespace Innoventity.API.Tests.Integration.Api;

/// <summary>
/// The deployed SPA and API have different origins, so a method missing from the CORS policy
/// works in every same-origin test and fails only in production.
/// </summary>
public class CorsTests : IClassFixture<WebApplicationFactory<Program>>
{
    private const string Origin = "http://localhost:4200"; // appsettings.Development.json Cors:AllowedOrigins

    private readonly WebApplicationFactory<Program> _factory;

    public CorsTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Theory]
    [InlineData("GET")]
    [InlineData("POST")]
    [InlineData("PUT")]
    [InlineData("PATCH")] // PATCH /innovations/{id}/submit
    public async Task Preflight_AllowsEveryMethodTheClientUses(string method)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, $"/innovations/{Guid.NewGuid()}/submit");
        request.Headers.Add("Origin", Origin);
        request.Headers.Add("Access-Control-Request-Method", method);
        request.Headers.Add("Access-Control-Request-Headers", "authorization");

        var response = await _factory.CreateClient().SendAsync(request);

        Assert.Equal(Origin, Assert.Single(response.Headers.GetValues("Access-Control-Allow-Origin")));
        Assert.Contains(method, string.Join(",", response.Headers.GetValues("Access-Control-Allow-Methods")));
    }
}
