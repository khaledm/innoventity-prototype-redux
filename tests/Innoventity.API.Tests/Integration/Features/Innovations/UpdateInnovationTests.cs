using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Innoventity.API.Domain.Entities;
using Innoventity.API.Features.Innovations;
using Innoventity.API.Infrastructure.Persistence;
using Innoventity.API.Tests.TestFixtures;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Innoventity.API.Tests.Integration.Features.Innovations;

/// <summary>
/// Integration tests for PUT /innovations/{id} endpoint (T006)
/// Tests innovation draft update with ownership and status validation
/// </summary>
public class UpdateInnovationTests : IDisposable
{
    private readonly HttpClient _client;
    private readonly WebApplicationFactory<Program> _factory;
    private readonly Guid _ideaGeneratorId = new Guid("11111111-1111-1111-1111-111111111111");
    private readonly Guid _otherIdeaGeneratorId = new Guid("33333333-3333-3333-3333-333333333333");
    private readonly Guid _draftInnovationId = new Guid("44444444-4444-4444-4444-444444444444");
    private readonly Guid _publishedInnovationId = new Guid("55555555-5555-5555-5555-555555555555");

    public UpdateInnovationTests()
    {
        _factory = CreateFactory();
        _client = _factory.CreateClient();
        SeedTestData();
    }

    private WebApplicationFactory<Program> CreateFactory()
    {
        // Generate unique database name once for this factory instance (T002 fix)
        var databaseName = $"TestDb_UpdateInnovation_{Guid.NewGuid()}";

        return new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.ConfigureAppConfiguration((context, config) =>
                {
                    // Add JWT configuration matching appsettings.Development.json (T003 fix)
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

                    // Add in-memory database with unique name for isolation (captured in closure - T002)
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

        // Seed first Idea Generator actor (owner)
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

        // Seed second Idea Generator actor (non-owner)
        var otherIdeaGenerator = new Actor(_otherIdeaGeneratorId)
        {
            FirstName = "John",
            LastName = "Doe",
            Email = "other-generator@innoventity.dev",
            ActorType = ActorType.IdeaGenerator,
            AccountStatus = AccountStatus.Active,
            PasswordHash = passwordHasher.HashPassword("Test123!@#"),
            PasswordSalt = "somesalt",
            ActivationToken = null,
            ContactAddress = new Address
            {
                Address1 = "456 Other St",
                City = "Other City",
                PostCode = "54321",
                CountryCode = "US"
            },
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        context.Actors.Add(otherIdeaGenerator);

        // Seed draft innovation (owned by first actor)
        var draftInnovation = new Innovation(_draftInnovationId)
        {
            IdeaToken = Guid.NewGuid(),
            OwnerId = _ideaGeneratorId,
            IdeaSummary = new IdeaSummary
            {
                Title = "Original Draft Title",
                ProductType = "Energy Storage Device",
                ResearchBackground = "Original research background",
                ResearchCategory = ResearchCategory.Engineering,
                IprStatus = "Patent Pending"
            },
            Product = new Product
            {
                ProductDescription = "Original product description",
                TechnologyDescription = "Advanced battery technology with enhanced energy storage capabilities",
                ProductAdvantages = "Energy efficient",
                DevelopmentPhase = "Prototype",
                DevelopmentProcess = "In-house R&D",
                TargetBeneficiaries = "Electric vehicle manufacturers and energy storage providers",
                ProductKeywords = "battery, energy",
                AdvantageKeywords = "efficient, sustainable"
            },
            Market = new Market
            {
                TargetMarket = "EV manufacturers",
                TargetCustomerBase = "Corporate",
                TargetCustomerType = "B2B"
            },
            CollaborationRequirement = new CollaborationRequirement(),
            Status = InnovationStatus.Draft,
            CreatedAt = DateTimeOffset.UtcNow.AddDays(-1),
            SubmittedAt = null
        };
        context.Innovations.Add(draftInnovation);

        // Seed published innovation (owned by first actor)
        var publishedInnovation = new Innovation(_publishedInnovationId)
        {
            IdeaToken = Guid.NewGuid(),
            OwnerId = _ideaGeneratorId,
            IdeaSummary = new IdeaSummary
            {
                Title = "Published Innovation",
                ProductType = "Medical Device",
                ResearchBackground = "Published research background",
                ResearchCategory = ResearchCategory.NaturalScience,
                IprStatus = "Patent Pending"
            },
            Product = new Product
            {
                ProductDescription = "Published product description",
                TechnologyDescription = "Advanced medical device technology for improved patient outcomes",
                ProductAdvantages = "Health improving",
                DevelopmentPhase = "Clinical trials",
                DevelopmentProcess = "FDA approved process",
                TargetBeneficiaries = "Healthcare providers, hospitals, and patients",
                ProductKeywords = "medical, healthcare",
                AdvantageKeywords = "safe, effective"
            },
            Market = new Market
            {
                TargetMarket = "Healthcare providers",
                TargetCustomerBase = "Hospitals",
                TargetCustomerType = "B2B"
            },
            CollaborationRequirement = new CollaborationRequirement
            {
                PartnersNeeded = "SalesMarketing"
            },
            Status = InnovationStatus.Published,
            CreatedAt = DateTimeOffset.UtcNow.AddDays(-2),
            SubmittedAt = DateTimeOffset.UtcNow.AddDays(-1)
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
            ?? throw new InvalidOperationException("Failed to get access token");
    }

    /// <summary>
    /// Test 1: Update draft innovation as owner - returns 200 OK with updated data
    /// Spec §US2 Acceptance Scenario 2: "When PUT /innovations/{id} with updated title, Then system returns 200 OK with updated innovation"
    /// </summary>
    [Fact]
    public async Task UpdateInnovation_AsOwner_Returns200OK()
    {
        // Arrange
        var token = await GetAccessToken("test-generator@innoventity.dev", "IdeaGenerator");
        var updateRequest = new
        {
            title = "Updated Draft Title",
            productDescription = "Updated product description with more details",
            researchBackground = "Updated research background with new findings"
        };

        // Act
        var response = await _client.PutWithAuthAsync(
            $"/innovations/{_draftInnovationId}",
            JsonContent.Create(updateRequest),
            token);

        // Assert
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var content = await response.Content.ReadAsStringAsync();
        var jsonDoc = JsonDocument.Parse(content);
        var root = jsonDoc.RootElement;

        Assert.Equal(_draftInnovationId.ToString(), root.GetProperty("innovationId").GetString());
        Assert.Equal("Updated Draft Title", root.GetProperty("ideaSummary").GetProperty("title").GetString());
        Assert.Equal("Draft", root.GetProperty("status").GetString());
        Assert.True(root.TryGetProperty("modifiedAt", out _), "Response should include modifiedAt timestamp");

        // Verify database was updated
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var updatedInnovation = await context.Innovations.FindAsync(_draftInnovationId);
        Assert.NotNull(updatedInnovation);
        Assert.Equal("Updated Draft Title", updatedInnovation.IdeaSummary.Title);
        Assert.Equal("Updated product description with more details", updatedInnovation.Product.ProductDescription);
    }

    /// <summary>
    /// Test 2: Update innovation as non-owner - returns 403 Forbidden
    /// Spec §US2 Acceptance Scenario 3: "Given innovation draft owned by different actor, When PUT /innovations/{id} attempted, Then system returns 403 Forbidden"
    /// </summary>
    [Fact]
    public async Task UpdateInnovation_AsNonOwner_Returns403Forbidden()
    {
        // Arrange - use different actor (not owner)
        var token = await GetAccessToken("other-generator@innoventity.dev", "IdeaGenerator");
        var updateRequest = new
        {
            title = "Attempted unauthorized update"
        };

        // Act
        var response = await _client.PutWithAuthAsync(
            $"/innovations/{_draftInnovationId}",
            JsonContent.Create(updateRequest),
            token);

        // Assert
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Forbidden", problem.GetProperty("title").GetString());
        Assert.Equal("Only the innovation owner can update this innovation.", problem.GetProperty("detail").GetString());
    }

    /// <summary>
    /// Test 3: Update published innovation - returns 409 Conflict
    /// T006 Requirement: "Published innovation cannot be edited (409 Conflict)"
    /// </summary>
    [Fact]
    public async Task UpdateInnovation_PublishedInnovation_Returns409Conflict()
    {
        // Arrange - use published innovation
        var token = await GetAccessToken("test-generator@innoventity.dev", "IdeaGenerator");
        var updateRequest = new
        {
            title = "Attempted update on published innovation"
        };

        // Act
        var response = await _client.PutWithAuthAsync(
            $"/innovations/{_publishedInnovationId}",
            JsonContent.Create(updateRequest),
            token);

        // Assert
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Conflict", problem.GetProperty("title").GetString());
        Assert.Equal("Only draft innovations can be edited. Published innovations cannot be modified.", problem.GetProperty("detail").GetString());
    }

    /// <summary>
    /// Test 4: Update non-existent innovation - returns 404 Not Found
    /// T006 Requirement: "Non-existent innovation returns 404 Not Found"
    /// </summary>
    [Fact]
    public async Task UpdateInnovation_NotFound_Returns404()
    {
        // Arrange - use non-existent innovation ID
        var nonExistentId = Guid.NewGuid();
        var token = await GetAccessToken("test-generator@innoventity.dev", "IdeaGenerator");
        var updateRequest = new
        {
            title = "Update for non-existent innovation"
        };

        // Act
        var response = await _client.PutWithAuthAsync(
            $"/innovations/{nonExistentId}",
            JsonContent.Create(updateRequest),
            token);

        // Assert
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Not Found", problem.GetProperty("title").GetString());
        Assert.Equal($"Innovation with ID {nonExistentId} not found.", problem.GetProperty("detail").GetString());
    }

    private void SeedTaxonomy()
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        context.AddRange(
            new Industry("TEST-UPD-IND") { Name = "Test Industry" },
            new IndustrySuperSector("TEST-UPD-SS") { Name = "Test SuperSector", IndustryId = "TEST-UPD-IND" },
            new IndustrySector("TEST-UPD-SC") { Name = "Test Sector", SuperSectorId = "TEST-UPD-SS" },
            new IndustrySubsector("TEST-UPD-A") { Name = "Leaf A", SectorId = "TEST-UPD-SC" },
            new IndustrySubsector("TEST-UPD-B") { Name = "Leaf B", SectorId = "TEST-UPD-SC" },
            new IndustrySubsector("TEST-UPD-DISABLED") { Name = "Disabled Leaf", SectorId = "TEST-UPD-SC", IsEnabled = false });
        context.SaveChanges();
    }

    /// <summary>FR-002: a supplied list replaces the targets; omitting it leaves them alone; an empty list clears them.</summary>
    [Fact]
    public async Task UpdateInnovation_TargetSubsectorIds_ReplaceKeepAndClear()
    {
        SeedTaxonomy();
        var token = await GetAccessToken("test-generator@innoventity.dev", "IdeaGenerator");

        async Task<string[]> PutAndReadTargets(object body)
        {
            var response = await _client.PutWithAuthAsync(
                $"/innovations/{_draftInnovationId}", JsonContent.Create(body), token);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            using var scope = _factory.Services.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            return await context.Innovations.Where(i => i.Id == _draftInnovationId)
                .SelectMany(i => i.TargetSubsectors).Select(s => s.Id).OrderBy(id => id).ToArrayAsync();
        }

        Assert.Equal(["TEST-UPD-A"], await PutAndReadTargets(new { targetSubsectorIds = new[] { "TEST-UPD-A" } }));
        Assert.Equal(["TEST-UPD-A", "TEST-UPD-B"],
            await PutAndReadTargets(new { targetSubsectorIds = new[] { "TEST-UPD-A", "TEST-UPD-B" } }));
        Assert.Equal(["TEST-UPD-A", "TEST-UPD-B"], await PutAndReadTargets(new { title = "Renamed only" }));
        Assert.Empty(await PutAndReadTargets(new { targetSubsectorIds = Array.Empty<string>() }));
    }

    /// <summary>Ownership is checked before Subsector validity, so a non-owner learns nothing but 403.</summary>
    [Fact]
    public async Task UpdateInnovation_AsNonOwner_WithInvalidSubsectorId_Returns403()
    {
        var token = await GetAccessToken("other-generator@innoventity.dev", "IdeaGenerator");

        var response = await _client.PutWithAuthAsync(
            $"/innovations/{_draftInnovationId}",
            JsonContent.Create(new { targetSubsectorIds = new[] { "NO-SUCH-SUBSECTOR" } }),
            token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    /// <summary>
    /// FR-009 Edge Case (reversed clarification): updating a draft with a disabled
    /// Subsector ID is rejected with 400, regardless of the picker UI's filtering.
    /// </summary>
    [Fact]
    public async Task UpdateInnovation_WithDisabledSubsectorId_Returns400()
    {
        SeedTaxonomy();

        var token = await GetAccessToken("test-generator@innoventity.dev", "IdeaGenerator");
        var updateRequest = new
        {
            targetSubsectorIds = new[] { "TEST-UPD-DISABLED" }
        };

        var response = await _client.PutWithAuthAsync(
            $"/innovations/{_draftInnovationId}",
            JsonContent.Create(updateRequest),
            token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /// <summary>
    /// FR-009 Edge Case: an enabled leaf inside a disabled branch is just as unavailable as a
    /// disabled leaf, whichever ancestor was disabled. The picker hides it for the same reason.
    /// </summary>
    [Theory]
    [InlineData("Industry")]
    [InlineData("SuperSector")]
    [InlineData("Sector")]
    public async Task UpdateInnovation_WithSubsectorInDisabledBranch_Returns400(string disabledLevel)
    {
        const string leafId = "TEST-BRANCH-SUB";
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            context.AddRange(
                new Industry("TEST-BRANCH-IND") { Name = "Branch Industry", IsEnabled = disabledLevel != "Industry" },
                new IndustrySuperSector("TEST-BRANCH-SS") { Name = "Branch SS", IndustryId = "TEST-BRANCH-IND", IsEnabled = disabledLevel != "SuperSector" },
                new IndustrySector("TEST-BRANCH-SC") { Name = "Branch Sector", SuperSectorId = "TEST-BRANCH-SS", IsEnabled = disabledLevel != "Sector" },
                new IndustrySubsector(leafId) { Name = "Enabled Leaf", SectorId = "TEST-BRANCH-SC" });
            await context.SaveChangesAsync();
        }
        var token = await GetAccessToken("test-generator@innoventity.dev", "IdeaGenerator");

        var response = await _client.PutWithAuthAsync($"/innovations/{_draftInnovationId}",
            JsonContent.Create(new { targetSubsectorIds = new[] { leafId } }), token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(
            "One or more Subsector IDs are disabled, or belong to a disabled branch.",
            problem.GetProperty("errors").GetProperty("targetSubsectorIds")[0].GetString());
    }

    private async Task<Innovation> PutAndReload(object body)
    {
        var token = await GetAccessToken("test-generator@innoventity.dev", "IdeaGenerator");
        var response = await _client.PutWithAuthAsync(
            $"/innovations/{_draftInnovationId}", JsonContent.Create(body), token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await context.Innovations.AsNoTracking().SingleAsync(i => i.Id == _draftInnovationId);
    }

    [Fact]
    public async Task UpdateInnovation_StoresEveryField()
    {
        var saved = await PutAndReload(new
        {
            title = "T", productType = "PT", researchCategory = "management", researchBackground = "RB",
            hasIPR = false,
            productDescription = "PD", technologyDescription = "TD", productAdvantages = "PA",
            developmentPhase = "DPh", developmentProcess = "DPr", targetBeneficiaries = "TB",
            productKeywords = "PK", advantageKeywords = "AK",
            targetMarket = "TM", targetCustomerBase = "TCB", targetCustomerType = "B2G",
            relevantMarketSize = 10.5m, potentialMarketSize = 20.5m,
            partnersNeeded = new[] { "RD", "Investor" }
        });

        Assert.Equal(("T", "PT", ResearchCategory.Management, "RB", "None"),
            (saved.IdeaSummary.Title, saved.IdeaSummary.ProductType, saved.IdeaSummary.ResearchCategory,
             saved.IdeaSummary.ResearchBackground, saved.IdeaSummary.IprStatus));
        Assert.Equal(("PD", "TD", "PA", "DPh", "DPr", "TB", "PK", "AK"),
            (saved.Product.ProductDescription, saved.Product.TechnologyDescription, saved.Product.ProductAdvantages,
             saved.Product.DevelopmentPhase, saved.Product.DevelopmentProcess, saved.Product.TargetBeneficiaries,
             saved.Product.ProductKeywords, saved.Product.AdvantageKeywords));
        Assert.Equal(("TM", "TCB", "B2G", 10.5m, 20.5m),
            (saved.Market.TargetMarket, saved.Market.TargetCustomerBase, saved.Market.TargetCustomerType,
             saved.Market.RelevantMarketSize, saved.Market.PotentialMarketSize));
        Assert.Equal("RD,Investor", saved.CollaborationRequirement.PartnersNeeded);
    }

    /// <summary>Partial update: an omitted field means "no change", for every field.</summary>
    [Fact]
    public async Task UpdateInnovation_OmittedFields_KeepTheirValues()
    {
        await PutAndReload(new
        {
            relevantMarketSize = 10.5m, potentialMarketSize = 20.5m, partnersNeeded = new[] { "RD" }
        });

        var saved = await PutAndReload(new { });

        Assert.Equal(("Original Draft Title", "Energy Storage Device", ResearchCategory.Engineering,
                "Original research background", "Patent Pending"),
            (saved.IdeaSummary.Title, saved.IdeaSummary.ProductType, saved.IdeaSummary.ResearchCategory,
             saved.IdeaSummary.ResearchBackground, saved.IdeaSummary.IprStatus));
        Assert.Equal(("Original product description",
                "Advanced battery technology with enhanced energy storage capabilities",
                "Energy efficient", "Prototype", "In-house R&D",
                "Electric vehicle manufacturers and energy storage providers",
                "battery, energy", "efficient, sustainable"),
            (saved.Product.ProductDescription, saved.Product.TechnologyDescription, saved.Product.ProductAdvantages,
             saved.Product.DevelopmentPhase, saved.Product.DevelopmentProcess, saved.Product.TargetBeneficiaries,
             saved.Product.ProductKeywords, saved.Product.AdvantageKeywords));
        Assert.Equal(("EV manufacturers", "Corporate", "B2B", 10.5m, 20.5m),
            (saved.Market.TargetMarket, saved.Market.TargetCustomerBase, saved.Market.TargetCustomerType,
             saved.Market.RelevantMarketSize, saved.Market.PotentialMarketSize));
        Assert.Equal("RD", saved.CollaborationRequirement.PartnersNeeded);
    }

    /// <summary>
    /// An explicit null clears a market size. Leaving the field out keeps it, so clearing one of
    /// the two sizes does not touch the other.
    /// </summary>
    [Theory]
    [InlineData("""{"relevantMarketSize":null}""", null, 20)]
    [InlineData("""{"potentialMarketSize":null}""", 10, null)]
    [InlineData("""{"relevantMarketSize":null,"potentialMarketSize":null}""", null, null)]
    [InlineData("""{"title":"Only the title"}""", 10, 20)]
    public async Task UpdateInnovation_MarketSizes_NullClearsAndOmittedKeeps(string body, int? relevant, int? potential)
    {
        var token = await GetAccessToken("test-generator@innoventity.dev", "IdeaGenerator");
        await _client.PutWithAuthAsync($"/innovations/{_draftInnovationId}",
            JsonContent.Create(new { relevantMarketSize = 10, potentialMarketSize = 20 }), token);

        var response = await _client.PutWithAuthAsync($"/innovations/{_draftInnovationId}",
            new StringContent(body, System.Text.Encoding.UTF8, "application/json"), token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var scope = _factory.Services.CreateScope();
        var saved = await scope.ServiceProvider.GetRequiredService<AppDbContext>()
            .Innovations.AsNoTracking().SingleAsync(i => i.Id == _draftInnovationId);
        Assert.Equal((decimal?)relevant, saved.Market.RelevantMarketSize);
        Assert.Equal((decimal?)potential, saved.Market.PotentialMarketSize);
    }

    [Fact]
    public async Task UpdateInnovation_IprAndPartners_CanBeSetAndCleared()
    {
        await PutAndReload(new { hasIPR = false, partnersNeeded = new[] { "RD" } });

        var saved = await PutAndReload(new { hasIPR = true, partnersNeeded = Array.Empty<string>() });

        Assert.Equal("Patent Pending", saved.IdeaSummary.IprStatus);
        Assert.Null(saved.CollaborationRequirement.PartnersNeeded);
    }

    [Fact]
    public async Task UpdateInnovation_UnknownResearchCategory_Returns400()
    {
        var token = await GetAccessToken("test-generator@innoventity.dev", "IdeaGenerator");

        var response = await _client.PutWithAuthAsync($"/innovations/{_draftInnovationId}",
            JsonContent.Create(new { researchCategory = "Astrology" }), token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Must be one of: Management, Engineering, NaturalScience",
            problem.GetProperty("errors").GetProperty("researchCategory")[0].GetString());
    }

    /// <summary>
    /// The body has exactly the declared shape. The declared properties are all required, so
    /// deserializing fails if the endpoint and its published contract drift apart.
    /// </summary>
    [Fact]
    public async Task UpdateInnovation_Body_MatchesTheDeclaredResponseType()
    {
        var token = await GetAccessToken("test-generator@innoventity.dev", "IdeaGenerator");

        var response = await _client.PutWithAuthAsync($"/innovations/{_draftInnovationId}",
            JsonContent.Create(new { title = "Renamed" }), token);
        var body = await response.Content.ReadFromJsonAsync<UpdateInnovationResponse>();

        Assert.Equal(_draftInnovationId, body!.InnovationId);
        Assert.Equal(new IdeaSummaryResponse("Renamed", "Energy Storage Device", "Engineering"), body.IdeaSummary);
        Assert.Equal("Draft", body.Status);
        Assert.Equal(_ideaGeneratorId, body.OwnerId);
        Assert.NotEqual(default, body.ModifiedAt);
    }

    public void Dispose()
    {
        _client?.Dispose();
        _factory?.Dispose();
    }
}
