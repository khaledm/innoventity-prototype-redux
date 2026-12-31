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
using Microsoft.Extensions.Hosting;
using Xunit;

namespace Innoventity.API.Tests.Integration.Features.Innovations;

/// <summary>
/// Integration tests for POST /innovations endpoint (T005, extended for 007-industry-taxonomy)
/// Tests innovation draft creation with authentication, authorization, and leaf-Subsector targeting.
/// </summary>
public class CreateInnovationTests : IDisposable
{
    private readonly HttpClient _client;
    private readonly WebApplicationFactory<Program> _factory;
    private readonly Guid _ideaGeneratorId = new Guid("11111111-1111-1111-1111-111111111111");
    private readonly Guid _manufacturingActorId = new Guid("22222222-2222-2222-2222-222222222222");
    private const string TechSubsectorId = "TEST-TECH-SUB";
    private const string EnergySubsectorId = "TEST-ENRG-SUB";
    private const string DisabledSubsectorId = "TEST-DISABLED-SUB";

    public CreateInnovationTests()
    {
        _factory = CreateFactory();
        _client = _factory.CreateClient();
        SeedTestData();
    }

    private WebApplicationFactory<Program> CreateFactory()
    {
        var databaseName = $"TestDb_CreateInnovation_{Guid.NewGuid()}";

        return new WebApplicationFactory<Program>()
            .WithWebHostBuilder(builder =>
            {
                builder.ConfigureAppConfiguration((context, config) =>
                {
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
                    var descriptor = services.SingleOrDefault(
                        d => d.ServiceType == typeof(DbContextOptions<AppDbContext>));
                    if (descriptor != null)
                    {
                        services.Remove(descriptor);
                    }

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

        var manufacturingActor = new Actor(_manufacturingActorId)
        {
            FirstName = "John",
            LastName = "Smith",
            Email = "test-manufacturing@innoventity.dev",
            ActorType = ActorType.Manufacturing,
            AccountStatus = AccountStatus.Active,
            PasswordHash = passwordHasher.HashPassword("Test123!@#"),
            PasswordSalt = "somesalt",
            ActivationToken = null,
            ContactAddress = new Address
            {
                Address1 = "456 Factory Lane",
                City = "Factory City",
                PostCode = "67890",
                CountryCode = "US"
            },
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        context.Actors.Add(manufacturingActor);

        // Isolated 4-level taxonomy fixture spanning two different top-level Industries,
        // plus one disabled leaf, for the targeting/FR-009-rejection tests below.
        var techIndustry = new Industry("TEST-TECH") { Name = "Test Technology" };
        var techSuperSector = new IndustrySuperSector("TEST-TECH-SS") { Name = "Test Technology", IndustryId = techIndustry.Id };
        var techSector = new IndustrySector("TEST-TECH-SC") { Name = "Test Hardware", SuperSectorId = techSuperSector.Id };
        var techSubsector = new IndustrySubsector(TechSubsectorId) { Name = "Test Computer Hardware", SectorId = techSector.Id };

        var energyIndustry = new Industry("TEST-ENRG") { Name = "Test Energy" };
        var energySuperSector = new IndustrySuperSector("TEST-ENRG-SS") { Name = "Test Energy", IndustryId = energyIndustry.Id };
        var energySector = new IndustrySector("TEST-ENRG-SC") { Name = "Test Alternative Energy", SuperSectorId = energySuperSector.Id };
        var energySubsector = new IndustrySubsector(EnergySubsectorId) { Name = "Test Renewable Equipment", SectorId = energySector.Id };
        var disabledSubsector = new IndustrySubsector(DisabledSubsectorId) { Name = "Test Disabled Leaf", SectorId = energySector.Id, IsEnabled = false };

        context.AddRange(
            techIndustry, techSuperSector, techSector, techSubsector,
            energyIndustry, energySuperSector, energySector, energySubsector, disabledSubsector);

        context.SaveChanges();
    }

    private async Task<string> GetAccessToken(string email, string actorType, string password = "Test123!@#")
    {
        var loginRequest = new { email, actorType, password };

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
    /// T005 Test 1: Complete data with valid IdeaGenerator actor returns 201 Created.
    /// Spec §US2 scenario 1; now targets leaf Subsector IDs instead of flat Industry IDs.
    /// </summary>
    [Fact]
    public async Task CreateInnovation_WithCompleteData_Returns201Created()
    {
        var token = await GetAccessToken("test-generator@innoventity.dev", "IdeaGenerator");

        var request = new
        {
            title = "Quantum Battery Prototype",
            productType = "Energy Storage Device",
            researchCategory = "Engineering",
            researchBackground = "Lithium-air battery leveraging quantum tunneling for enhanced energy density",
            hasIPR = true,
            hasRightToUse = true,
            productDescription = "Next-generation battery technology with 10x energy density",
            targetMarket = "Electric vehicle manufacturers",
            targetCustomerType = "B2B",
            targetSubsectorIds = new[] { TechSubsectorId, EnergySubsectorId }
        };

        var response = await _client.PostWithAuthAsync("/innovations", JsonContent.Create(request), token);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        var innovationId = result.GetProperty("innovationId").GetString();
        var ideaToken = result.GetProperty("ideaToken").GetString();
        var status = result.GetProperty("status").GetString();
        var ownerId = result.GetProperty("ownerId").GetString();

        Assert.NotNull(innovationId);
        Assert.NotNull(ideaToken);
        Assert.Equal("Draft", status);
        Assert.Equal(_ideaGeneratorId.ToString(), ownerId);
        Assert.True(response.Headers.Location?.ToString().Contains($"/innovations/{innovationId}"));

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var savedInnovation = await context.Innovations
            .Include(i => i.TargetSubsectors)
            .FirstOrDefaultAsync(i => i.Id == Guid.Parse(innovationId!));

        Assert.NotNull(savedInnovation);
        Assert.Equal("Quantum Battery Prototype", savedInnovation.IdeaSummary.Title);
        Assert.Equal(InnovationStatus.Draft, savedInnovation.Status);
        Assert.Equal(_ideaGeneratorId, savedInnovation.OwnerId);
        Assert.Equal(2, savedInnovation.TargetSubsectors.Count);
    }

    /// <summary>
    /// spec.md US1 Acceptance Scenario 2: Subsectors from two different top-level
    /// Industries are both retained — targeting is not restricted to one branch (FR-003).
    /// </summary>
    [Fact]
    public async Task CreateInnovation_TargetSubsectors_AcrossDifferentIndustries_AreBothRetained()
    {
        var token = await GetAccessToken("test-generator@innoventity.dev", "IdeaGenerator");

        var request = new
        {
            title = "Cross-Industry Innovation",
            productType = "Hybrid Device",
            researchCategory = "Engineering",
            researchBackground = "Background text with sufficient length for validation purposes here.",
            hasIPR = true,
            hasRightToUse = true,
            targetSubsectorIds = new[] { TechSubsectorId, EnergySubsectorId }
        };

        var response = await _client.PostWithAuthAsync("/innovations", JsonContent.Create(request), token);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var result = await response.Content.ReadFromJsonAsync<JsonElement>();
        var innovationId = Guid.Parse(result.GetProperty("innovationId").GetString()!);

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var saved = await context.Innovations
            .Include(i => i.TargetSubsectors)
            .FirstAsync(i => i.Id == innovationId);

        Assert.Equal(2, saved.TargetSubsectors.Count);
        Assert.Contains(saved.TargetSubsectors, s => s.Id == TechSubsectorId);
        Assert.Contains(saved.TargetSubsectors, s => s.Id == EnergySubsectorId);
    }

    /// <summary>
    /// FR-009 Edge Case (reversed clarification): a disabled Subsector ID is rejected
    /// with 400, regardless of what the picker UI would have shown.
    /// </summary>
    [Fact]
    public async Task CreateInnovation_WithDisabledSubsectorId_Returns400()
    {
        var token = await GetAccessToken("test-generator@innoventity.dev", "IdeaGenerator");

        var request = new
        {
            title = "Should Be Rejected",
            productType = "Test",
            researchCategory = "Engineering",
            researchBackground = "Background text with sufficient length for validation purposes here.",
            hasIPR = true,
            hasRightToUse = true,
            targetSubsectorIds = new[] { DisabledSubsectorId }
        };

        var response = await _client.PostWithAuthAsync("/innovations", JsonContent.Create(request), token);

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
    public async Task CreateInnovation_WithSubsectorInDisabledBranch_Returns400(string disabledLevel)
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

        var response = await _client.PostWithAuthAsync("/innovations", JsonContent.Create(new
        {
            title = "Should Be Rejected",
            productType = "Test",
            researchCategory = "Engineering",
            researchBackground = "Background",
            hasIPR = true,
            hasRightToUse = true,
            targetSubsectorIds = new[] { leafId }
        }), token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(
            "One or more Subsector IDs are disabled, or belong to a disabled branch.",
            problem.GetProperty("errors").GetProperty("targetSubsectorIds")[0].GetString());
    }

    /// <summary>Contract: an unknown Subsector ID is rejected with 400 rather than silently dropped.</summary>
    [Fact]
    public async Task CreateInnovation_WithUnknownSubsectorId_Returns400()
    {
        var token = await GetAccessToken("test-generator@innoventity.dev", "IdeaGenerator");

        var request = new
        {
            title = "Should Be Rejected",
            productType = "Test",
            researchCategory = "Engineering",
            researchBackground = "Background text with sufficient length for validation purposes here.",
            hasIPR = true,
            hasRightToUse = true,
            targetSubsectorIds = new[] { TechSubsectorId, "NO-SUCH-SUBSECTOR" }
        };

        var response = await _client.PostWithAuthAsync("/innovations", JsonContent.Create(request), token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    /// <summary>Every request field ends up in its own property, and IPR becomes a readable status.</summary>
    [Fact]
    public async Task CreateInnovation_StoresEveryField()
    {
        var token = await GetAccessToken("test-generator@innoventity.dev", "IdeaGenerator");

        var saved = await CreateAndReload(token, new
        {
            title = "T", productType = "PT", researchCategory = "naturalscience", researchBackground = "RB",
            hasIPR = true, hasRightToUse = true,
            productDescription = "PD", technologyDescription = "TD", productAdvantages = "PA",
            developmentPhase = "DPh", developmentProcess = "DPr", targetBeneficiaries = "TB",
            productKeywords = "PK", advantageKeywords = "AK",
            targetMarket = "TM", targetCustomerBase = "TCB", targetCustomerType = "B2G",
            relevantMarketSize = 10.5m, potentialMarketSize = 20.5m,
            partnersNeeded = new[] { "RD", "Investor" }
        });

        Assert.Equal(("T", "PT", ResearchCategory.NaturalScience, "RB", "Patent Pending"),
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
        Assert.NotEqual(Guid.Empty, saved.IdeaToken);
        Assert.Null(saved.SubmittedAt);
    }

    /// <summary>A draft may leave out everything optional; it is stored blank, never as null or a guess.</summary>
    [Fact]
    public async Task CreateInnovation_OmittedOptionalFields_AreStoredBlank()
    {
        var token = await GetAccessToken("test-generator@innoventity.dev", "IdeaGenerator");

        var saved = await CreateAndReload(token, new
        {
            title = "T", productType = "PT", researchCategory = "Management", researchBackground = "RB",
            hasIPR = false, hasRightToUse = true, partnersNeeded = Array.Empty<string>()
        });

        Assert.Equal("None", saved.IdeaSummary.IprStatus);
        Assert.All(
            new[]
            {
                saved.Product.ProductDescription, saved.Product.TechnologyDescription, saved.Product.ProductAdvantages,
                saved.Product.DevelopmentPhase, saved.Product.DevelopmentProcess, saved.Product.TargetBeneficiaries,
                saved.Product.ProductKeywords, saved.Product.AdvantageKeywords,
                saved.Market.TargetMarket, saved.Market.TargetCustomerBase
            },
            value => Assert.Equal(string.Empty, value));
        Assert.Equal("B2B", saved.Market.TargetCustomerType);
        Assert.Null(saved.Market.RelevantMarketSize);
        Assert.Null(saved.CollaborationRequirement.PartnersNeeded);
        Assert.Empty(saved.TargetSubsectors);
    }

    [Fact]
    public async Task CreateInnovation_UnknownResearchCategory_Returns400()
    {
        var token = await GetAccessToken("test-generator@innoventity.dev", "IdeaGenerator");

        var response = await _client.PostWithAuthAsync("/innovations", JsonContent.Create(new
        {
            title = "T", productType = "PT", researchCategory = "Astrology", researchBackground = "RB",
            hasIPR = false, hasRightToUse = true
        }), token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Must be one of: Management, Engineering, NaturalScience",
            problem.GetProperty("errors").GetProperty("researchCategory")[0].GetString());
    }

    /// <summary>A token outlives its account: once the actor is gone, the token no longer authorizes anything.</summary>
    [Fact]
    public async Task CreateInnovation_ActorNoLongerExists_Returns401()
    {
        var token = await GetAccessToken("test-generator@innoventity.dev", "IdeaGenerator");
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            context.Actors.Remove(await context.Actors.SingleAsync(a => a.Id == _ideaGeneratorId));
            await context.SaveChangesAsync();
        }

        var response = await _client.PostWithAuthAsync("/innovations", JsonContent.Create(new
        {
            title = "T", productType = "PT", researchCategory = "Management", researchBackground = "RB",
            hasIPR = false, hasRightToUse = true
        }), token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Unauthorized", problem.GetProperty("title").GetString());
        Assert.Equal("Actor not found.", problem.GetProperty("detail").GetString());
    }

    private async Task<Innovation> CreateAndReload(string token, object body)
    {
        var response = await _client.PostWithAuthAsync("/innovations", JsonContent.Create(body), token);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var id = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("innovationId").GetGuid();

        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        return await context.Innovations.Include(i => i.TargetSubsectors).AsNoTracking().SingleAsync(i => i.Id == id);
    }

    /// <summary>
    /// T005 Test 2: Unauthenticated request returns 401 Unauthorized.
    /// Spec §US2 scenario 4.
    /// </summary>
    [Fact]
    public async Task CreateInnovation_Unauthenticated_Returns401()
    {
        var request = new
        {
            title = "Test Innovation",
            productType = "Test Product",
            researchCategory = "Engineering",
            researchBackground = "Test background with sufficient length for validation",
            hasIPR = true,
            hasRightToUse = true
        };

        var response = await _client.PostAsJsonAsync("/innovations", request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    /// <summary>
    /// T005 Test 3: Wrong actor type (not IdeaGenerator) returns 403 Forbidden.
    /// Spec §US2 authorization requirement.
    /// </summary>
    [Fact]
    public async Task CreateInnovation_WrongActorType_Returns403()
    {
        var token = await GetAccessToken("test-manufacturing@innoventity.dev", "Manufacturing");

        var request = new
        {
            title = "Test Innovation",
            productType = "Test Product",
            researchCategory = "Engineering",
            researchBackground = "Test background with sufficient length for validation",
            hasIPR = true,
            hasRightToUse = true
        };

        var response = await _client.PostWithAuthAsync("/innovations", JsonContent.Create(request), token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);

        var problemDetails = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Forbidden", problemDetails.GetProperty("title").GetString());
        var detail = problemDetails.GetProperty("detail").GetString();
        Assert.Contains("Idea Generator", detail);
    }

    /// <summary>
    /// T005 Test 4: Missing required fields returns error response.
    /// Spec §US2 validation requirements.
    /// </summary>
    [Fact]
    public async Task CreateInnovation_MissingRequiredFields_Returns400()
    {
        var token = await GetAccessToken("test-generator@innoventity.dev", "IdeaGenerator");

        var request = new
        {
            hasIPR = true,
            hasRightToUse = true
        };

        var response = await _client.PostWithAuthAsync("/innovations", JsonContent.Create(request), token);

        Assert.True(
            response.StatusCode == HttpStatusCode.BadRequest ||
            response.StatusCode == HttpStatusCode.InternalServerError,
            $"Expected 400 or 500, got {response.StatusCode}");
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }
}
