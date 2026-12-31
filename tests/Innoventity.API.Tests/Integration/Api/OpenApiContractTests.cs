using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Innoventity.API.Tests.Integration.Api;

/// <summary>
/// The published OpenAPI document for the endpoints 007-industry-taxonomy added or changed.
/// Clients are generated from it (npm run api:generate), so names, tags and declared
/// responses are part of the contract.
/// </summary>
public class OpenApiContractTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public OpenApiContractTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Theory]
    [InlineData("/industries", "get", "GetIndustries", "Industries", "200")]
    [InlineData("/innovations", "get", "ListInnovations", "Innovations", "200,400,401")]
    [InlineData("/innovations", "post", "CreateInnovation", "Innovations", "201,400,401,403")]
    [InlineData("/innovations/{id}", "get", "GetInnovation", "Innovations", "200")]
    [InlineData("/innovations/{id}", "put", "UpdateInnovation", "Innovations", "200,400,401,403,404,409")]
    [InlineData("/innovations/{id}/submit", "patch", "SubmitInnovation", "Innovations", "200,400,401,403,404,409")]
    [InlineData("/innovations/matching", "get", "ListMatchingInnovations", "Innovations", "200,401,403")]
    [InlineData("/actors/me/industry-affiliations", "get", "GetIndustryAffiliations", "Actors", "200,401,403")]
    [InlineData("/actors/me/industry-affiliations", "put", "UpdateIndustryAffiliations", "Actors", "200,400,401,403")]
    public async Task Operation_IsPublishedAsDocumented(
        string path, string method, string operationId, string tag, string statusCodes)
    {
        // Its own host, not the shared one: endpoint names and tags are set at startup, and mutation
        // testing only credits startup code to the test that started the host.
        await using var factory = new WebApplicationFactory<Program>();
        var document = await factory.CreateClient().GetFromJsonAsync<JsonElement>("/openapi/v1.json");

        var operation = document.GetProperty("paths").GetProperty(path).GetProperty(method);

        Assert.Equal(operationId, operation.GetProperty("operationId").GetString());
        Assert.Equal(tag, Assert.Single(operation.GetProperty("tags").EnumerateArray()).GetString());
        Assert.Equal(statusCodes, string.Join(",",
            operation.GetProperty("responses").EnumerateObject().Select(r => r.Name).Order()));
    }

    [Theory]
    [InlineData("GET", "/innovations")]
    [InlineData("POST", "/innovations")]
    [InlineData("GET", "/innovations/11111111-1111-1111-1111-111111111111")]
    [InlineData("PUT", "/innovations/11111111-1111-1111-1111-111111111111")]
    [InlineData("PATCH", "/innovations/11111111-1111-1111-1111-111111111111/submit")]
    [InlineData("GET", "/innovations/matching")]
    [InlineData("GET", "/actors/me/industry-affiliations")]
    [InlineData("PUT", "/actors/me/industry-affiliations")]
    public async Task Endpoint_WithoutToken_Returns401(string method, string path)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), path) { Content = JsonContent.Create(new { }) };

        var response = await _factory.CreateClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains("Bearer", response.Headers.WwwAuthenticate.ToString()); // refused before the handler ran
    }
}
