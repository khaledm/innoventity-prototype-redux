using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Innoventity.API.Domain.Entities;
using Innoventity.API.Infrastructure.Persistence;
using Innoventity.API.Tests.TestFixtures;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace Innoventity.API.Tests.Integration.Features.Innovations;

/// <summary>
/// Integration tests for PATCH /innovations/{id}/submit endpoint (T007)
/// Tests innovation publication with 13-rule completeness validation
/// </summary>
public class SubmitInnovationTests : IDisposable
{
    private readonly HttpClient _client;
    private readonly WebApplicationFactory<Program> _factory;
    private readonly Guid _ideaGeneratorId = new Guid("11111111-1111-1111-1111-111111111111");
    private readonly Guid _otherActorId = new Guid("22222222-2222-2222-2222-222222222222");
    private readonly Guid _completeInnovationId = new Guid("33333333-3333-3333-3333-333333333333");
    private readonly Guid _incompleteInnovationId = new Guid("44444444-4444-4444-4444-444444444444");
    private readonly Guid _publishedInnovationId = new Guid("55555555-5555-5555-5555-555555555555");

    public SubmitInnovationTests()
    {
        _factory = CreateFactory();
        _client = _factory.CreateClient();
        SeedTestData();
    }

    private WebApplicationFactory<Program> CreateFactory()
    {
        // Generate unique database name once for this factory instance
        var databaseName = $"TestDb_SubmitInnovation_{Guid.NewGuid()}";

        return new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.ConfigureAppConfiguration((context, config) =>
                {
                    // Add JWT configuration matching appsettings.Development.json
                    config.AddInMemoryCollection(new Dictionary<string, string?>
                    {
                        ["Jwt:SigningKey"] = "DEV-ONLY-KEY-REPLACE-IN-PRODUCTION-VIA-CONFIGURATION-MINIMUM-32-CHARACTERS",
                        ["Jwt:Issuer"] = "Innoventity",
                        ["Jwt:Audience"] = "Innoventity.API",
                        ["Jwt:AccessTokenExpirationMinutes"] = "60",
                        ["Jwt:RefreshTokenExpirationDays"] = "7"
                    });
                });

                builder.ConfigureServices(services =>
                {
                    // Remove existing DbContext registration
                    var descriptor = services.SingleOrDefault(
                        d => d.ServiceType == typeof(DbContextOptions<AppDbContext>));
                    if (descriptor != null)
                    {
                        services.Remove(descriptor);
                    }

                    // Add in-memory database with unique name for isolation
                    services.AddDbContext<AppDbContext>(options =>
                    {
                        options.UseInMemoryDatabase(databaseName);
                    });
                });
            });
    }

    private void SeedTestData()
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var passwordHasher = scope.ServiceProvider.GetRequiredService<Infrastructure.Authentication.PasswordHasher>();

        // Seed Idea Generator actor
        var ideaGenerator = new Actor(_ideaGeneratorId)
        {
            FirstName = "Sarah",
            LastName = "Chen",
            Email = "test-generator@innoventity.dev",
            ActorType = ActorType.IdeaGenerator,
            AccountStatus = AccountStatus.Active,
            PasswordHash = passwordHasher.HashPassword("Test123!@#"),
            PasswordSalt = "somesalt",
            ActivationToken = null,
            ContactAddress = new Address
            {
                Address1 = "123 Test St",
                City = "Test City",
                PostCode = "12345",
                CountryCode = "US"
            },
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        context.Actors.Add(ideaGenerator);

        // Seed another actor (for non-owner test)
        var otherActor = new Actor(_otherActorId)
        {
            FirstName = "John",
            LastName = "Smith",
            Email = "test-other@innoventity.dev",
            ActorType = ActorType.IdeaGenerator,
            AccountStatus = AccountStatus.Active,
            PasswordHash = passwordHasher.HashPassword("Test123!@#"),
            PasswordSalt = "somesalt",
            ActivationToken = null,
            ContactAddress = new Address
            {
                Address1 = "456 Other St",
                City = "Other City",
                PostCode = "67890",
                CountryCode = "US"
            },
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        context.Actors.Add(otherActor);

        // Isolated 4-level taxonomy fixture (007-industry-taxonomy)
        var electronicsSubsector = new IndustrySubsector("TEST-SUB-ELEC") { Name = "Test Electronics", SectorId = "TEST-SUB-SC" };
        var energySubsector = new IndustrySubsector("TEST-SUB-ENRG") { Name = "Test Renewable Energy", SectorId = "TEST-SUB-SC" };
        context.AddRange(
            new Industry("TEST-SUB-IND") { Name = "Test Industry" },
            new IndustrySuperSector("TEST-SUB-SS") { Name = "Test SuperSector", IndustryId = "TEST-SUB-IND" },
            new IndustrySector("TEST-SUB-SC") { Name = "Test Sector", SuperSectorId = "TEST-SUB-SS" },
            electronicsSubsector, energySubsector);

        // Seed complete innovation (meets all 13 validation rules)
        var completeInnovation = new Innovation(_completeInnovationId)
        {
            IdeaToken = Guid.NewGuid(),
            OwnerId = _ideaGeneratorId,
            IdeaSummary = new IdeaSummary
            {
                Title = "Quantum Battery Prototype",
                ProductType = "Energy Storage Device",
                ResearchBackground = "Lithium-air battery leveraging quantum tunneling for 10x energy density improvement through advanced material science.",
                ResearchCategory = ResearchCategory.Engineering,
                IprStatus = "Patent Pending"
            },
            Product = new Product
            {
                ProductDescription = "Next-generation battery technology for electric vehicles enabling 1000-mile range.",
                TechnologyDescription = "Quantum tunneling mechanism enables unprecedented energy density through advanced material science",
                ProductAdvantages = "10x energy density, 50% faster charging time, 20-year operational lifespan",
                DevelopmentPhase = "Prototype",
                DevelopmentProcess = "Laboratory validation complete, seeking partners for commercial scale production",
                TargetBeneficiaries = "Electric vehicle manufacturers, renewable energy providers",
                ProductKeywords = "battery, energy storage, electric vehicle, quantum",
                AdvantageKeywords = "energy density, fast charging, long lifespan"
            },
            Market = new Market
            {
                TargetMarket = "Electric vehicle manufacturers, renewable energy storage systems",
                TargetCustomerBase = "Automotive OEMs, grid-scale energy storage providers",
                TargetCustomerType = "B2B",
                RelevantMarketSize = 50000000000m,
                PotentialMarketSize = 150000000000m
            },
            CollaborationRequirement = new CollaborationRequirement
            {
                PartnersNeeded = "RD,Manufacturing,SalesMarketing"
            },
            Status = InnovationStatus.Draft,
            CreatedAt = DateTimeOffset.UtcNow,
            SubmittedAt = null,
            TargetSubsectors = new List<IndustrySubsector> { electronicsSubsector, energySubsector }
        };
        context.Innovations.Add(completeInnovation);

        // Seed incomplete innovation (missing several required fields)
        var incompleteInnovation = new Innovation(_incompleteInnovationId)
        {
            IdeaToken = Guid.NewGuid(),
            OwnerId = _ideaGeneratorId,
            IdeaSummary = new IdeaSummary
            {
                Title = "Incomplete Innovation",
                ProductType = "Test Product",
                ResearchBackground = "Short", // < 50 characters
                ResearchCategory = ResearchCategory.Management,
                IprStatus = "None"
            },
            Product = new Product
            {
                ProductDescription = string.Empty, // Missing
                TechnologyDescription = string.Empty, // Missing
                ProductAdvantages = "Some advantages",
                DevelopmentPhase = "Early",
                DevelopmentProcess = "In progress",
                TargetBeneficiaries = string.Empty, // Missing
                ProductKeywords = "test",
                AdvantageKeywords = "test"
            },
            Market = new Market
            {
                TargetMarket = "Unknown",
                TargetCustomerBase = "TBD",
                TargetCustomerType = "B2B",
                RelevantMarketSize = null, // Missing
                PotentialMarketSize = null // Missing
            },
            CollaborationRequirement = new CollaborationRequirement
            {
                PartnersNeeded = null // Missing
            },
            Status = InnovationStatus.Draft,
            CreatedAt = DateTimeOffset.UtcNow,
            SubmittedAt = null
            // No target Subsectors - will fail validation
        };
        context.Innovations.Add(incompleteInnovation);

        // Seed already published innovation
        var publishedInnovation = new Innovation(_publishedInnovationId)
        {
            IdeaToken = Guid.NewGuid(),
            OwnerId = _ideaGeneratorId,
            IdeaSummary = new IdeaSummary
            {
                Title = "Already Published Innovation",
                ProductType = "Published Product",
                ResearchBackground = "This innovation has already been published and cannot be submitted again for publication in the system.",
                ResearchCategory = ResearchCategory.NaturalScience,
                IprStatus = "Patent Granted"
            },
            Product = new Product
            {
                ProductDescription = "A product that is already published",
                TechnologyDescription = "Technology description for published product",
                ProductAdvantages = "Various advantages",
                DevelopmentPhase = "Commercial",
                DevelopmentProcess = "Production ready",
                TargetBeneficiaries = "Industry partners",
                ProductKeywords = "published",
                AdvantageKeywords = "commercial"
            },
            Market = new Market
            {
                TargetMarket = "Global market",
                TargetCustomerBase = "Enterprise customers",
                TargetCustomerType = "B2B",
                RelevantMarketSize = 1000000000m,
                PotentialMarketSize = 5000000000m
            },
            CollaborationRequirement = new CollaborationRequirement
            {
                PartnersNeeded = "SalesMarketing"
            },
            Status = InnovationStatus.Published, // Already published
            CreatedAt = DateTimeOffset.UtcNow.AddDays(-10),
            SubmittedAt = DateTimeOffset.UtcNow.AddDays(-5),
            TargetSubsectors = new List<IndustrySubsector> { electronicsSubsector }
        };
        context.Innovations.Add(publishedInnovation);

        context.SaveChanges();
    }

    private async Task<string> GetAccessToken(string email, string actorType, string password = "Test123!@#")
    {
        var loginRequest = new
        {
            email,
            actorType,
            password
        };

        var response = await _client.PostAsJsonAsync("/auth/login", loginRequest);
        if (!response.IsSuccessStatusCode)
        {
            var errorContent = await response.Content.ReadAsStringAsync();
            throw new InvalidOperationException($"Login failed with status {response.StatusCode}: {errorContent}");
        }

        var loginResponse = await response.Content.ReadFromJsonAsync<JsonElement>();
        return loginResponse.GetProperty("accessToken").GetString()
            ?? throw new InvalidOperationException("Access token not found in login response");
    }

    [Fact]
    public async Task SubmitInnovation_Complete_Returns200AndPublishes()
    {
        // Arrange
        var token = await GetAccessToken("test-generator@innoventity.dev", "IdeaGenerator");
        var request = new HttpRequestMessage(HttpMethod.Patch, $"/innovations/{_completeInnovationId}/submit");
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

        // Act
        var response = await _client.SendAsync(request);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var content = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(_completeInnovationId.ToString(), content.GetProperty("innovationId").GetString());
        Assert.Equal("Published", content.GetProperty("status").GetString());
        Assert.True(content.TryGetProperty("submittedAt", out _));

        // Verify database update
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var innovation = await context.Innovations.FindAsync(_completeInnovationId);
        Assert.NotNull(innovation);
        Assert.Equal(InnovationStatus.Published, innovation.Status);
        Assert.NotNull(innovation.SubmittedAt);
    }

    [Fact]
    public async Task SubmitInnovation_Incomplete_Returns400WithErrors()
    {
        // Arrange
        var token = await GetAccessToken("test-generator@innoventity.dev", "IdeaGenerator");
        var request = new HttpRequestMessage(HttpMethod.Patch, $"/innovations/{_incompleteInnovationId}/submit");
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

        // Act
        var response = await _client.SendAsync(request);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);

        var content = await response.Content.ReadAsStringAsync();

        // Verify validation errors mentioning missing/invalid fields
        Assert.Contains("ResearchBackground", content); // < 50 chars
        Assert.Contains("ProductDescription", content); // Empty
        Assert.Contains("TechnologyDescription", content); // Empty
        Assert.Contains("TargetBeneficiaries", content); // Empty
        Assert.Contains("RelevantMarketSize", content); // Null
        Assert.Contains("PotentialMarketSize", content); // Null
        Assert.Contains("TargetSubsectors", content); // Empty collection
        Assert.Contains("PartnersNeeded", content); // Null
    }

    private async Task<HttpResponseMessage> EditCompleteDraftThenSubmit(string editJson)
    {
        var token = await GetAccessToken("test-generator@innoventity.dev", "IdeaGenerator");
        var edit = await _client.PutWithAuthAsync($"/innovations/{_completeInnovationId}",
            new StringContent(editJson, System.Text.Encoding.UTF8, "application/json"), token);
        Assert.Equal(HttpStatusCode.OK, edit.StatusCode);

        return await _client.PatchWithAuthAsync(
            $"/innovations/{_completeInnovationId}/submit", new StringContent(string.Empty), token);
    }

    /// <summary>Each completeness rule, broken alone, blocks publication and reports only its own message.</summary>
    [Theory]
    [InlineData("""{"title":" "}""", "ideaSummary.Title", "Title is required")]
    [InlineData("""{"title":"An UNTITLED idea"}""", "ideaSummary.Title", "Title must not be a placeholder")]
    [InlineData("""{"title":"todo: name it"}""", "ideaSummary.Title", "Title must not be a placeholder")]
    [InlineData("""{"productType":""}""", "ideaSummary.ProductType", "Product type is required")]
    [InlineData("""{"researchBackground":""}""", "ideaSummary.ResearchBackground", "Research background is required")]
    [InlineData("""{"researchBackground":"1234567890123456789012345678901234567890123456789"}""", "ideaSummary.ResearchBackground", "Research background must be at least 50 characters")]
    [InlineData("""{"productDescription":""}""", "product.ProductDescription", "Product description is required")]
    [InlineData("""{"technologyDescription":""}""", "product.TechnologyDescription", "Technology description is required")]
    [InlineData("""{"targetBeneficiaries":""}""", "product.TargetBeneficiaries", "Target beneficiaries are required")]
    [InlineData("""{"relevantMarketSize":0}""", "market.RelevantMarketSize", "Relevant market size must be greater than zero")]
    [InlineData("""{"potentialMarketSize":0}""", "market.PotentialMarketSize", "Potential market size must be greater than zero")]
    [InlineData("""{"targetSubsectorIds":[]}""", "market.TargetSubsectors", "At least one target industry is required")]
    [InlineData("""{"partnersNeeded":[]}""", "collaborationRequirement.PartnersNeeded", "At least one partner type is required (RD, Manufacturing, SalesMarketing, or Investor)")]
    public async Task SubmitInnovation_OneRuleBroken_Returns400WithOnlyThatMessage(string editJson, string field, string message)
    {
        var response = await EditCompleteDraftThenSubmit(editJson);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Validation Failed", problem.GetProperty("title").GetString());
        Assert.Equal(
            "Innovation is incomplete. Please address all validation errors before submitting.",
            problem.GetProperty("detail").GetString());
        var error = Assert.Single(problem.GetProperty("errors").EnumerateObject());
        Assert.Equal(field, error.Name);
        Assert.Equal(message, Assert.Single(error.Value.EnumerateArray()).GetString());

        using var scope = _factory.Services.CreateScope();
        var stored = await scope.ServiceProvider.GetRequiredService<AppDbContext>()
            .Innovations.SingleAsync(i => i.Id == _completeInnovationId);
        Assert.Equal(InnovationStatus.Draft, stored.Status);
    }

    [Fact]
    public async Task SubmitInnovation_ResearchBackgroundOfExactly50Characters_IsAccepted()
    {
        var response = await EditCompleteDraftThenSubmit(
            """{"researchBackground":"12345678901234567890123456789012345678901234567890"}""");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task SubmitInnovation_UnknownId_Returns404()
    {
        var token = await GetAccessToken("test-generator@innoventity.dev", "IdeaGenerator");
        var id = Guid.NewGuid();

        var response = await _client.PatchWithAuthAsync($"/innovations/{id}/submit", new StringContent(string.Empty), token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Not Found", problem.GetProperty("title").GetString());
        Assert.Equal($"Innovation with ID {id} not found.", problem.GetProperty("detail").GetString());
    }

    [Fact]
    public async Task SubmitInnovation_PlaceholderTitleOnly_Returns400AndMatchesIsReadyForSubmission()
    {
        // Arrange: every rule satisfied except Title contains only "Untitled" (not "TODO").
        // Regression guard for the IsIdeaSummaryComplete/IsComplete `&&` vs `||` bug: the
        // endpoint's accept/reject decision must always agree with innovation.IsReadyForSubmission().
        var placeholderTitleInnovationId = Guid.NewGuid();
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var electronicsSubsector = await context.Set<IndustrySubsector>().FirstAsync(s => s.Id == "TEST-SUB-ELEC");

            var innovation = new Innovation(placeholderTitleInnovationId)
            {
                IdeaToken = Guid.NewGuid(),
                OwnerId = _ideaGeneratorId,
                IdeaSummary = new IdeaSummary
                {
                    Title = "Untitled",
                    ProductType = "Energy Storage Device",
                    ResearchBackground = "Lithium-air battery leveraging quantum tunneling for 10x energy density improvement.",
                    ResearchCategory = ResearchCategory.Engineering,
                    IprStatus = "Patent Pending"
                },
                Product = new Product
                {
                    ProductDescription = "Next-generation battery technology.",
                    TechnologyDescription = "Quantum tunneling mechanism for energy density.",
                    ProductAdvantages = "10x energy density",
                    DevelopmentPhase = "Prototype",
                    DevelopmentProcess = "Laboratory validation complete",
                    TargetBeneficiaries = "Electric vehicle manufacturers",
                    ProductKeywords = "battery",
                    AdvantageKeywords = "energy density"
                },
                Market = new Market
                {
                    TargetMarket = "Electric vehicle manufacturers",
                    TargetCustomerBase = "Automotive OEMs",
                    TargetCustomerType = "B2B",
                    RelevantMarketSize = 50000000000m,
                    PotentialMarketSize = 150000000000m
                },
                CollaborationRequirement = new CollaborationRequirement
                {
                    PartnersNeeded = "RD,Manufacturing"
                },
                Status = InnovationStatus.Draft,
                CreatedAt = DateTimeOffset.UtcNow,
                SubmittedAt = null,
                TargetSubsectors = new List<IndustrySubsector> { electronicsSubsector }
            };
            context.Innovations.Add(innovation);
            await context.SaveChangesAsync();

            // Sanity check: the entity's own completeness method must reject this too.
            Assert.False(innovation.IsReadyForSubmission());
        }

        var token = await GetAccessToken("test-generator@innoventity.dev", "IdeaGenerator");
        var request = new HttpRequestMessage(HttpMethod.Patch, $"/innovations/{placeholderTitleInnovationId}/submit");
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

        var response = await _client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("Title", content);
    }

    [Fact]
    public async Task SubmitInnovation_AlreadyPublished_Returns409Conflict()
    {
        // Arrange
        var token = await GetAccessToken("test-generator@innoventity.dev", "IdeaGenerator");
        var request = new HttpRequestMessage(HttpMethod.Patch, $"/innovations/{_publishedInnovationId}/submit");
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

        // Act
        var response = await _client.SendAsync(request);

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Conflict", problem.GetProperty("title").GetString());
        Assert.Equal("Innovation is already published. Published innovations cannot be submitted again.", problem.GetProperty("detail").GetString());
    }

    // KF-2: only a draft can be submitted; a partner selection is final (platform spec R5.3)
    [Theory]
    [InlineData(InnovationStatus.Published, "Innovation is already published. Published innovations cannot be submitted again.")]
    [InlineData(InnovationStatus.PartnersSelected, "Partners have already been selected for this innovation. It cannot be submitted again.")]
    public async Task SubmitInnovation_NoLongerADraft_Returns409AndChangesNothing(InnovationStatus status, string expectedDetail)
    {
        // Arrange - the complete innovation, so that only its status can stop the submission
        var submittedAt = DateTimeOffset.UtcNow.AddMonths(10);
        DateTimeOffset? selectedOn = status == InnovationStatus.PartnersSelected ? submittedAt.AddDays(30) : null;
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var innovation = await context.Innovations.SingleAsync(i => i.Id == _completeInnovationId);
            innovation.Status = status;
            innovation.SubmittedAt = submittedAt;
            innovation.PartnerSelectionCompletedOn = selectedOn;
            await context.SaveChangesAsync();
        }
        var token = await GetAccessToken("test-generator@innoventity.dev", "IdeaGenerator");

        // Act
        var response = await _client.PatchWithAuthAsync(
            $"/innovations/{_completeInnovationId}/submit", new StringContent(string.Empty), token);

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Conflict", problem.GetProperty("title").GetString());
        Assert.Equal(expectedDetail, problem.GetProperty("detail").GetString());

        using var assertScope = _factory.Services.CreateScope();
        var stored = await assertScope.ServiceProvider.GetRequiredService<AppDbContext>()
            .Innovations.SingleAsync(i => i.Id == _completeInnovationId);
        Assert.Equal(status, stored.Status);
        Assert.Equal(submittedAt, stored.SubmittedAt);
        Assert.Equal(selectedOn, stored.PartnerSelectionCompletedOn);
    }

    [Fact]
    public async Task SubmitInnovation_AsNonOwner_Returns403Forbidden()
    {
        // Arrange - login as different actor
        var token = await GetAccessToken("test-other@innoventity.dev", "IdeaGenerator");
        var request = new HttpRequestMessage(HttpMethod.Patch, $"/innovations/{_completeInnovationId}/submit");
        request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

        // Act - try to submit someone else's innovation
        var response = await _client.SendAsync(request);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Forbidden", problem.GetProperty("title").GetString());
        Assert.Equal("Only the innovation owner can submit this innovation for publication.", problem.GetProperty("detail").GetString());
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }
}
