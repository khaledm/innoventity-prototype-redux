using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

namespace Innoventity.API.Tests.Integration.Features.Innovations;

/// <summary>
/// A correctly signed token whose actorId claim is missing or is not a GUID identifies nobody,
/// so the endpoints that open or change an innovation must refuse it.
/// </summary>
public class InvalidActorClaimTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public InvalidActorClaimTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    private string SignToken(string? actorId)
    {
        var configuration = _factory.Services.GetRequiredService<IConfiguration>();
        var claims = new List<Claim> { new("actorType", "IdeaGenerator") };
        if (actorId != null)
        {
            claims.Add(new Claim("actorId", actorId));
        }

        return new JwtSecurityTokenHandler().WriteToken(new JwtSecurityToken(
            issuer: configuration["Jwt:Issuer"],
            audience: configuration["Jwt:Audience"],
            claims: claims,
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes(configuration["Jwt:SigningKey"]!)),
                SecurityAlgorithms.HmacSha256)));
    }

    [Theory]
    [InlineData("POST", "/innovations", null)]
    [InlineData("POST", "/innovations", "not-a-guid")]
    [InlineData("PUT", "/innovations/11111111-1111-1111-1111-111111111111", null)]
    [InlineData("PUT", "/innovations/11111111-1111-1111-1111-111111111111", "not-a-guid")]
    [InlineData("PATCH", "/innovations/11111111-1111-1111-1111-111111111111/submit", null)]
    [InlineData("PATCH", "/innovations/11111111-1111-1111-1111-111111111111/submit", "not-a-guid")]
    [InlineData("GET", "/innovations/11111111-1111-1111-1111-111111111111", null)]
    [InlineData("GET", "/innovations/11111111-1111-1111-1111-111111111111", "not-a-guid")]
    public async Task UnusableActorIdClaim_Returns401(string method, string path, string? actorId)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), path)
        {
            Content = JsonContent.Create(new
            {
                title = "T", productType = "P", researchCategory = "Management", researchBackground = "B",
                hasIPR = false, hasRightToUse = true
            })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", SignToken(actorId));

        var response = await _factory.CreateClient().SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Unauthorized", problem.GetProperty("title").GetString());
        Assert.Equal("Invalid actor ID in authentication token.", problem.GetProperty("detail").GetString());
    }
}
