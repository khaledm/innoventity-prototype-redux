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

namespace Innoventity.API.Tests.Integration.Features.Actors;

/// <summary>
/// Integration tests for GET/PUT /actors/me/industry-affiliations (007-industry-taxonomy FR-006, FR-007).
/// </summary>
public class IndustryAffiliationsTests : IDisposable
{
    private readonly HttpClient _client;
    private readonly WebApplicationFactory<Program> _factory;
    private readonly Guid _manufacturingActorId = new Guid("11111111-1111-1111-1111-111111111111");
    private readonly Guid _ideaGeneratorId = new Guid("22222222-2222-2222-2222-222222222222");
    private const string EligibleSubsectorId = "TEST-AFF-SUB";
    private const string EarlierNamedSubsectorId = "TEST-AFF-SUB-2";
    private const string DisabledSubsectorId = "TEST-AFF-DISABLED";

    public IndustryAffiliationsTests()
    {
        _factory = CreateFactory();
        _client = _factory.CreateClient();
        SeedTestData();
    }

    private WebApplicationFactory<Program> CreateFactory()
    {
        var databaseName = $"TestDb_IndustryAffiliations_{Guid.NewGuid()}";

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

        var manufacturingActor = new Actor(_manufacturingActorId)
        {
            FirstName = "John",
            LastName = "Smith",
            Email = "test-manufacturing@innoventity.dev",
            ActorType = ActorType.Manufacturing,
            AccountStatus = AccountStatus.Active,
            PasswordHash = passwordHasher.HashPassword("Test123!@#"),
            PasswordSalt = "somesalt",
            ContactAddress = new Address { Address1 = "1 Factory Rd", City = "Factory City", PostCode = "11111", CountryCode = "US" },
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        context.Actors.Add(manufacturingActor);

        var ideaGenerator = new Actor(_ideaGeneratorId)
        {
            FirstName = "Sarah",
            LastName = "Chen",
            Email = "test-generator@innoventity.dev",
            ActorType = ActorType.IdeaGenerator,
            AccountStatus = AccountStatus.Active,
            PasswordHash = passwordHasher.HashPassword("Test123!@#"),
            PasswordSalt = "somesalt",
            ContactAddress = new Address { Address1 = "2 Lab St", City = "Research City", PostCode = "22222", CountryCode = "US" },
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        context.Actors.Add(ideaGenerator);

        var industry = new Industry("TEST-AFF-IND") { Name = "Test Affiliation Industry" };
        var superSector = new IndustrySuperSector("TEST-AFF-SS") { Name = "Test SS", IndustryId = industry.Id };
        var sector = new IndustrySector("TEST-AFF-SC") { Name = "Test Sector", SuperSectorId = superSector.Id };
        var eligibleSubsector = new IndustrySubsector(EligibleSubsectorId) { Name = "Test Affiliation Subsector", SectorId = sector.Id };
        var disabledSubsector = new IndustrySubsector(DisabledSubsectorId) { Name = "Disabled Subsector", SectorId = sector.Id, IsEnabled = false };

        var earlierNamedSubsector = new IndustrySubsector(EarlierNamedSubsectorId) { Name = "Another Subsector", SectorId = sector.Id };

        context.AddRange(industry, superSector, sector, eligibleSubsector, earlierNamedSubsector, disabledSubsector);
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

    [Fact]
    public async Task GetAffiliations_EligibleActorWithNoSelections_ReturnsEmptyList()
    {
        var token = await GetAccessToken("test-manufacturing@innoventity.dev", "Manufacturing");

        var response = await _client.GetWithAuthAsync("/actors/me/industry-affiliations", token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var affiliations = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(0, affiliations.GetArrayLength());
    }

    [Fact]
    public async Task PutAffiliations_EligibleActor_UpdatesSuccessfully()
    {
        var token = await GetAccessToken("test-manufacturing@innoventity.dev", "Manufacturing");

        var putResponse = await _client.PutWithAuthAsync(
            "/actors/me/industry-affiliations",
            JsonContent.Create(new { subsectorIds = new[] { EligibleSubsectorId } }),
            token);

        Assert.Equal(HttpStatusCode.OK, putResponse.StatusCode);

        var getResponse = await _client.GetWithAuthAsync("/actors/me/industry-affiliations", token);
        var affiliations = await getResponse.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(1, affiliations.GetArrayLength());
        Assert.Equal(EligibleSubsectorId, affiliations[0].GetProperty("subsectorId").GetString());
        Assert.Equal("Test Affiliation Subsector", affiliations[0].GetProperty("name").GetString());
    }

    [Fact]
    public async Task PutAffiliations_SeveralSubsectors_ReturnsThemSortedByName()
    {
        var token = await GetAccessToken("test-manufacturing@innoventity.dev", "Manufacturing");

        var response = await _client.PutWithAuthAsync(
            "/actors/me/industry-affiliations",
            JsonContent.Create(new { subsectorIds = new[] { EligibleSubsectorId, EarlierNamedSubsectorId } }),
            token);

        var affiliations = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(
            new[] { EarlierNamedSubsectorId, EligibleSubsectorId },
            affiliations.EnumerateArray().Select(a => a.GetProperty("subsectorId").GetString()));
    }

    /// <summary>One bad ID rejects the whole request, says why, and leaves the stored set alone.</summary>
    [Theory]
    [InlineData(DisabledSubsectorId, "disabled")]
    [InlineData("NO-SUCH-SUBSECTOR", "do not exist")]
    public async Task PutAffiliations_ValidAndInvalidIdsMixed_Returns400AndChangesNothing(string badId, string expectedReason)
    {
        var token = await GetAccessToken("test-manufacturing@innoventity.dev", "Manufacturing");

        var response = await _client.PutWithAuthAsync(
            "/actors/me/industry-affiliations",
            JsonContent.Create(new { subsectorIds = new[] { EligibleSubsectorId, badId } }),
            token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Contains(expectedReason, problem.GetProperty("errors").GetProperty("subsectorIds")[0].GetString());

        var getResponse = await _client.GetWithAuthAsync("/actors/me/industry-affiliations", token);
        Assert.Equal(0, (await getResponse.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength());
    }

    /// <summary>spec.md US3 Acceptance Scenario 2: affiliations can be removed again.</summary>
    [Fact]
    public async Task PutAffiliations_EmptyList_RemovesExisting()
    {
        var token = await GetAccessToken("test-manufacturing@innoventity.dev", "Manufacturing");
        await _client.PutWithAuthAsync("/actors/me/industry-affiliations",
            JsonContent.Create(new { subsectorIds = new[] { EligibleSubsectorId } }), token);

        var response = await _client.PutWithAuthAsync("/actors/me/industry-affiliations",
            JsonContent.Create(new { subsectorIds = Array.Empty<string>() }), token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var getResponse = await _client.GetWithAuthAsync("/actors/me/industry-affiliations", token);
        Assert.Equal(0, (await getResponse.Content.ReadFromJsonAsync<JsonElement>()).GetArrayLength());
    }

    /// <summary>
    /// spec.md US3 Acceptance Scenario 2: removing an affiliation leaves the actor's past bids and
    /// partner selections alone, even on innovations that target the removed Subsector.
    /// </summary>
    [Fact]
    public async Task PutAffiliations_RemovingOne_LeavesBidsAndPartnerSelectionsUnchanged()
    {
        await SeedPendingAndAcceptedBidsAsync();
        var before = await ReadBidsAndSelectionsAsync(); // before any save, so no save can hide in the baseline
        var token = await GetAccessToken("test-manufacturing@innoventity.dev", "Manufacturing");
        await _client.PutWithAuthAsync("/actors/me/industry-affiliations",
            JsonContent.Create(new { subsectorIds = new[] { EligibleSubsectorId, EarlierNamedSubsectorId } }), token);

        var response = await _client.PutWithAuthAsync("/actors/me/industry-affiliations",
            JsonContent.Create(new { subsectorIds = new[] { EarlierNamedSubsectorId } }), token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var remaining = Assert.Single((await response.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray());
        Assert.Equal(EarlierNamedSubsectorId, remaining.GetProperty("subsectorId").GetString());

        var after = await ReadBidsAndSelectionsAsync();
        Assert.Equal([ResponseStatus.Pending, ResponseStatus.Accepted], after.BidStatuses);
        Assert.Equal(before.Bids, after.Bids);
        Assert.Equal(before.Selections, after.Selections);
    }

    /// <summary>
    /// One bid still pending on a published innovation, and one accepted on an innovation whose
    /// partners have been selected. Both innovations target <see cref="EligibleSubsectorId"/>.
    /// </summary>
    private async Task SeedPendingAndAcceptedBidsAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var target = await context.IndustrySubsectors.SingleAsync(s => s.Id == EligibleSubsectorId);
        var selectedOn = DateTimeOffset.UtcNow.AddDays(-1);

        var open = MakeInnovation(new Guid("33333333-3333-3333-3333-333333333331"), InnovationStatus.Published, target);
        var decided = MakeInnovation(new Guid("33333333-3333-3333-3333-333333333332"), InnovationStatus.PartnersSelected, target);
        decided.PartnerSelectionCompletedOn = selectedOn;
        decided.SelectedByActorId = _ideaGeneratorId;

        var pending = MakeBid(new Guid("44444444-4444-4444-4444-444444444441"), open.Id, ResponseStatus.Pending);
        var accepted = MakeBid(new Guid("44444444-4444-4444-4444-444444444442"), decided.Id, ResponseStatus.Accepted);
        accepted.AcceptedAt = selectedOn;

        context.AddRange(open, decided, pending, accepted);
        await context.SaveChangesAsync();
    }

    private Innovation MakeInnovation(Guid id, InnovationStatus status, IndustrySubsector target) => new(id)
    {
        IdeaToken = Guid.NewGuid(),
        OwnerId = _ideaGeneratorId,
        IdeaSummary = new IdeaSummary
        {
            Title = $"Bid Target {id}", ProductType = "P", ResearchBackground = "B",
            ResearchCategory = ResearchCategory.Engineering, IprStatus = "None"
        },
        Product = new Product
        {
            ProductDescription = "d", TechnologyDescription = "d", TargetBeneficiaries = "d",
            ProductAdvantages = "d", DevelopmentPhase = "d", DevelopmentProcess = "d",
            ProductKeywords = "d", AdvantageKeywords = "d"
        },
        Market = new Market { TargetMarket = "m", TargetCustomerBase = "m", TargetCustomerType = "B2B" },
        CollaborationRequirement = new CollaborationRequirement { PartnersNeeded = "Manufacturing" },
        Status = status,
        SubmittedAt = DateTimeOffset.UtcNow.AddDays(-5),
        TargetSubsectors = new List<IndustrySubsector> { target }
    };

    private ManufacturingResponse MakeBid(Guid id, Guid innovationId, ResponseStatus status) => new(id)
    {
        InnovationId = innovationId,
        ActorId = _manufacturingActorId,
        Location = GeographicRegion.Europe,
        ParticipationType = "Manufacturing Partner",
        ParticipationProposal = "Proposal",
        Status = status,
        SubmittedAt = DateTimeOffset.UtcNow.AddDays(-3),
        YearlyManufacturingCosts =
        [
            new YearlyManufacturingCost
            {
                Year = 1, ProductionVolume = 10000, ProductionVolumeRationale = "r",
                UnitCost = 5.50m, UnitCostRationale = "r",
                AverageGlobalDistributionExpense = 1.20m, AvgDistributionExpenseRationale = "r"
            }
        ]
    };

    /// <summary>Everything stored about the actor's bids and the selections made on those innovations.</summary>
    private async Task<(List<ResponseStatus> BidStatuses, string Bids, string Selections)> ReadBidsAndSelectionsAsync()
    {
        using var scope = _factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        var bids = await context.FormalResponses.AsNoTracking()
            .Where(r => r.ActorId == _manufacturingActorId)
            .OrderBy(r => r.Id)
            .ToListAsync();
        var selections = await context.Innovations.AsNoTracking()
            .OrderBy(i => i.Id)
            .Select(i => new
            {
                i.Id, i.Status, i.PartnerSelectionCompletedOn, i.SelectedByActorId,
                Targets = i.TargetSubsectors.Select(s => s.Id).ToList()
            })
            .ToListAsync();

        // Cast to object so that each bid is written with its own type's fields, such as the costs
        return (
            bids.Select(b => b.Status).ToList(),
            JsonSerializer.Serialize(bids.Cast<object>()),
            JsonSerializer.Serialize(selections));
    }

    /// <summary>A body without subsectorIds must not wipe the existing affiliations.</summary>
    [Fact]
    public async Task PutAffiliations_MissingSubsectorIds_Returns400()
    {
        var token = await GetAccessToken("test-manufacturing@innoventity.dev", "Manufacturing");

        var response = await _client.PutWithAuthAsync(
            "/actors/me/industry-affiliations", JsonContent.Create(new { }), token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(
            "subsectorIds is required; send an empty list to remove every affiliation.",
            problem.GetProperty("errors").GetProperty("subsectorIds")[0].GetString());
    }

    /// <summary>FR-009 (reversed clarification): a disabled Subsector ID is rejected with 400.</summary>
    [Fact]
    public async Task PutAffiliations_WithDisabledSubsectorId_Returns400()
    {
        var token = await GetAccessToken("test-manufacturing@innoventity.dev", "Manufacturing");

        var response = await _client.PutWithAuthAsync(
            "/actors/me/industry-affiliations",
            JsonContent.Create(new { subsectorIds = new[] { DisabledSubsectorId } }),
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
    public async Task PutAffiliations_WithSubsectorInDisabledBranch_Returns400(string disabledLevel)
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
        var token = await GetAccessToken("test-manufacturing@innoventity.dev", "Manufacturing");

        var response = await _client.PutWithAuthAsync("/actors/me/industry-affiliations",
            JsonContent.Create(new { subsectorIds = new[] { leafId } }), token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(
            "One or more Subsector IDs are disabled, or belong to a disabled branch.",
            problem.GetProperty("errors").GetProperty("subsectorIds")[0].GetString());
    }

    /// <summary>FR-007: the capability is not offered to actor types other than Manufacturing/SalesMarketing/RD.</summary>
    [Fact]
    public async Task GetAffiliations_IneligibleActorType_Returns403()
    {
        var token = await GetAccessToken("test-generator@innoventity.dev", "IdeaGenerator");

        var response = await _client.GetWithAuthAsync("/actors/me/industry-affiliations", token);

        await AssertForbiddenAsync(response);
    }

    [Fact]
    public async Task PutAffiliations_IneligibleActorType_Returns403()
    {
        var token = await GetAccessToken("test-generator@innoventity.dev", "IdeaGenerator");

        var response = await _client.PutWithAuthAsync(
            "/actors/me/industry-affiliations",
            JsonContent.Create(new { subsectorIds = new[] { EligibleSubsectorId } }),
            token);

        await AssertForbiddenAsync(response);
    }

    private static async Task AssertForbiddenAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Forbidden", problem.GetProperty("title").GetString());
        Assert.Equal(
            "Only Manufacturing, Sales & Marketing, and R&D actors may declare industry affiliations.",
            problem.GetProperty("detail").GetString());
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }
}
