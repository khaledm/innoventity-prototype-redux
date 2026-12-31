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
using Xunit;

namespace Innoventity.API.Tests.Integration.Features.Innovations;

/// <summary>
/// Integration tests for GET /innovations endpoint (T008, extended for 007-industry-taxonomy FR-005)
/// Tests innovation discovery with taxonomy-node filtering, pagination, and the empty-results state.
/// </summary>
public class ListInnovationsTests : IDisposable
{
    private readonly HttpClient _client;
    private readonly WebApplicationFactory<Program> _factory;
    private readonly Guid _ideaGeneratorId = new Guid("11111111-1111-1111-1111-111111111111");
    private readonly Guid _manufacturingActorId = new Guid("22222222-2222-2222-2222-222222222222");
    private readonly Guid _innovation1Id = new Guid("33333333-3333-3333-3333-333333333333");
    private readonly Guid _innovation2Id = new Guid("44444444-4444-4444-4444-444444444444");
    private readonly Guid _innovation3Id = new Guid("55555555-5555-5555-5555-555555555555");
    private readonly Guid _draftInnovationId = new Guid("66666666-6666-6666-6666-666666666666");

    // Isolated taxonomy fixture: Industry A has two sibling leaf Subsectors (SubA1, SubA2)
    // under one Sector; Industry B and C each have one unused/other leaf.
    private const string IndustryAId = "TEST-A-IND";
    private const string SectorAId = "TEST-A-SC";
    private const string SubA1Id = "TEST-A-SUB1"; // targeted by innovation1 + innovation2
    private const string SubA2Id = "TEST-A-SUB2"; // targeted by innovation3 (sibling of SubA1)
    private const string IndustryBId = "TEST-B-IND";
    private const string SubB1Id = "TEST-B-SUB1"; // targeted by innovation1 (cross-industry, FR-003)
    private const string IndustryCId = "TEST-C-IND";
    private const string SubC1Id = "TEST-C-SUB1"; // targeted by nothing — empty-results case

    public ListInnovationsTests()
    {
        _factory = CreateFactory();
        _client = _factory.CreateClient();
        SeedTestData();
    }

    private WebApplicationFactory<Program> CreateFactory()
    {
        var databaseName = $"TestDb_ListInnovations_{Guid.NewGuid()}";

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
            ContactAddress = new Address { Address1 = "123 Test St", City = "Test City", PostCode = "12345", CountryCode = "US" },
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        context.Actors.Add(ideaGenerator);

        var manufacturingActor = new Actor(_manufacturingActorId)
        {
            FirstName = "John",
            LastName = "Doe",
            Email = "test-manufacturing@innoventity.dev",
            ActorType = ActorType.Manufacturing,
            AccountStatus = AccountStatus.Active,
            PasswordHash = passwordHasher.HashPassword("Test123!@#"),
            PasswordSalt = "somesalt",
            ActivationToken = null,
            ContactAddress = new Address { Address1 = "456 Factory Rd", City = "Manufacturing City", PostCode = "54321", CountryCode = "US" },
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        context.Actors.Add(manufacturingActor);

        var industryA = new Industry(IndustryAId) { Name = "Test Industry A" };
        var superSectorA = new IndustrySuperSector("TEST-A-SS") { Name = "Test SuperSector A", IndustryId = IndustryAId };
        var sectorA = new IndustrySector(SectorAId) { Name = "Test Sector A", SuperSectorId = superSectorA.Id };
        var subA1 = new IndustrySubsector(SubA1Id) { Name = "Test Sub A1", SectorId = SectorAId };
        var subA2 = new IndustrySubsector(SubA2Id) { Name = "Test Sub A2", SectorId = SectorAId };

        var industryB = new Industry(IndustryBId) { Name = "Test Industry B" };
        var superSectorB = new IndustrySuperSector("TEST-B-SS") { Name = "Test SuperSector B", IndustryId = IndustryBId };
        var sectorB = new IndustrySector("TEST-B-SC") { Name = "Test Sector B", SuperSectorId = superSectorB.Id };
        var subB1 = new IndustrySubsector(SubB1Id) { Name = "Test Sub B1", SectorId = sectorB.Id };

        var industryC = new Industry(IndustryCId) { Name = "Test Industry C" };
        var superSectorC = new IndustrySuperSector("TEST-C-SS") { Name = "Test SuperSector C", IndustryId = IndustryCId };
        var sectorC = new IndustrySector("TEST-C-SC") { Name = "Test Sector C", SuperSectorId = superSectorC.Id };
        var subC1 = new IndustrySubsector(SubC1Id) { Name = "Test Sub C1", SectorId = sectorC.Id };

        context.AddRange(
            industryA, superSectorA, sectorA, subA1, subA2,
            industryB, superSectorB, sectorB, subB1,
            industryC, superSectorC, sectorC, subC1);

        var innovation1 = new Innovation(_innovation1Id)
        {
            IdeaToken = Guid.NewGuid(),
            OwnerId = _ideaGeneratorId,
            IdeaSummary = new IdeaSummary
            {
                Title = "Quantum Battery Prototype",
                ProductType = "Energy Storage Device",
                ResearchBackground = "Lithium-air battery leveraging quantum tunneling",
                ResearchCategory = ResearchCategory.Engineering,
                IprStatus = "Patent Pending"
            },
            Product = new Product
            {
                ProductDescription = "Next-generation battery technology",
                TechnologyDescription = "Quantum-enhanced battery materials",
                TargetBeneficiaries = "EV manufacturers and renewable energy storage providers",
                ProductAdvantages = "High energy density",
                DevelopmentPhase = "Prototype",
                DevelopmentProcess = "R&D phase",
                ProductKeywords = "battery, quantum, energy",
                AdvantageKeywords = "efficient, high-capacity"
            },
            Market = new Market { TargetMarket = "EV manufacturers", TargetCustomerBase = "Automotive OEMs", TargetCustomerType = "B2B" },
            CollaborationRequirement = new CollaborationRequirement { PartnersNeeded = "RD,Manufacturing" },
            Status = InnovationStatus.Published,
            CreatedAt = DateTimeOffset.UtcNow.AddDays(-5),
            SubmittedAt = DateTimeOffset.UtcNow.AddDays(-4)
        };
        innovation1.TargetSubsectors.Add(subA1); // FR-003: spans two top-level Industries
        innovation1.TargetSubsectors.Add(subB1);
        context.Innovations.Add(innovation1);

        var innovation2 = new Innovation(_innovation2Id)
        {
            IdeaToken = Guid.NewGuid(),
            OwnerId = _ideaGeneratorId,
            IdeaSummary = new IdeaSummary
            {
                Title = "Smart Circuit Optimizer",
                ProductType = "Electronic Component",
                ResearchBackground = "AI-powered circuit design optimization for reduced power consumption",
                ResearchCategory = ResearchCategory.Engineering,
                IprStatus = "Patent Pending"
            },
            Product = new Product
            {
                ProductDescription = "Circuit optimization software",
                TechnologyDescription = "AI-powered circuit design optimization",
                TargetBeneficiaries = "Electronics manufacturers and circuit designers",
                ProductAdvantages = "Reduces power by 30%",
                DevelopmentPhase = "Beta",
                DevelopmentProcess = "Software development",
                ProductKeywords = "circuit, AI, optimization",
                AdvantageKeywords = "efficient, smart"
            },
            Market = new Market { TargetMarket = "Electronics manufacturers", TargetCustomerBase = "Circuit designers", TargetCustomerType = "B2B" },
            CollaborationRequirement = new CollaborationRequirement { PartnersNeeded = "SalesMarketing" },
            Status = InnovationStatus.Published,
            CreatedAt = DateTimeOffset.UtcNow.AddDays(-3),
            SubmittedAt = DateTimeOffset.UtcNow.AddDays(-2)
        };
        innovation2.TargetSubsectors.Add(subA1);
        context.Innovations.Add(innovation2);

        var innovation3 = new Innovation(_innovation3Id)
        {
            IdeaToken = Guid.NewGuid(),
            OwnerId = _ideaGeneratorId,
            IdeaSummary = new IdeaSummary
            {
                Title = "Rapid Diagnostic Test Kit",
                ProductType = "Medical Device",
                ResearchBackground = "Novel biomarker detection for early disease diagnosis",
                ResearchCategory = ResearchCategory.NaturalScience,
                IprStatus = "Patent Pending"
            },
            Product = new Product
            {
                ProductDescription = "Point-of-care diagnostic device",
                TechnologyDescription = "Novel biomarker detection technology",
                TargetBeneficiaries = "Healthcare providers, hospitals, and patients",
                ProductAdvantages = "Results in 5 minutes",
                DevelopmentPhase = "Clinical trials",
                DevelopmentProcess = "FDA approval process",
                ProductKeywords = "diagnostic, rapid, biomarker",
                AdvantageKeywords = "fast, accurate"
            },
            Market = new Market { TargetMarket = "Healthcare providers", TargetCustomerBase = "Hospitals and clinics", TargetCustomerType = "B2B" },
            CollaborationRequirement = new CollaborationRequirement { PartnersNeeded = "Investor" },
            Status = InnovationStatus.Published,
            CreatedAt = DateTimeOffset.UtcNow.AddDays(-2),
            SubmittedAt = DateTimeOffset.UtcNow.AddDays(-1)
        };
        innovation3.TargetSubsectors.Add(subA2); // sibling leaf of subA1, same Sector A
        context.Innovations.Add(innovation3);

        var draftInnovation = new Innovation(_draftInnovationId)
        {
            IdeaToken = Guid.NewGuid(),
            OwnerId = _ideaGeneratorId,
            IdeaSummary = new IdeaSummary
            {
                Title = "Draft Innovation - Should Not Appear",
                ProductType = "Draft Product",
                ResearchBackground = "This is still a draft",
                ResearchCategory = ResearchCategory.Management,
                IprStatus = "None"
            },
            Product = new Product
            {
                ProductDescription = "Draft description",
                TechnologyDescription = "Draft technology",
                TargetBeneficiaries = "Draft beneficiaries",
                ProductAdvantages = "Draft advantages",
                DevelopmentPhase = "Concept",
                DevelopmentProcess = "Planning",
                ProductKeywords = "draft",
                AdvantageKeywords = "none"
            },
            Market = new Market { TargetMarket = "TBD", TargetCustomerBase = "TBD", TargetCustomerType = "B2B" },
            CollaborationRequirement = new CollaborationRequirement(),
            Status = InnovationStatus.Draft,
            CreatedAt = DateTimeOffset.UtcNow.AddDays(-1),
            SubmittedAt = null
        };
        context.Innovations.Add(draftInnovation);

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
    public async Task ListInnovations_NoFilter_ReturnsAllPublished()
    {
        var token = await GetAccessToken("test-manufacturing@innoventity.dev", "Manufacturing");

        var response = await _client.GetWithAuthAsync("/innovations", token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var root = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        var items = root.GetProperty("items");
        Assert.Equal(3, items.GetArrayLength());

        foreach (var item in items.EnumerateArray())
        {
            Assert.Equal("Published", item.GetProperty("status").GetString());
        }
    }

    /// <summary>
    /// FR-005: filtering by a non-leaf node (Industry A) includes every innovation
    /// targeting any descendant Subsector (SubA1 or SubA2) at any depth.
    /// </summary>
    [Fact]
    public async Task ListInnovations_FilterByTaxonomyNode_Industry_ReturnsAllDescendantMatches()
    {
        var token = await GetAccessToken("test-manufacturing@innoventity.dev", "Manufacturing");

        var response = await _client.GetWithAuthAsync($"/innovations?taxonomyNodeId={IndustryAId}", token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var root = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        var items = root.GetProperty("items");
        Assert.Equal(3, items.GetArrayLength()); // innovation1, innovation2 (SubA1) + innovation3 (SubA2)
    }

    /// <summary>FR-005 / SC-002: the two intermediate levels resolve to exactly their own branch.</summary>
    [Theory]
    [InlineData("TEST-A-SS", 3)]
    [InlineData(SectorAId, 3)]
    [InlineData("TEST-B-SS", 1)]
    [InlineData("TEST-B-SC", 1)]
    [InlineData("NO-SUCH-NODE", 0)]
    public async Task ListInnovations_FilterByTaxonomyNode_IntermediateLevels(string nodeId, int expectedCount)
    {
        var token = await GetAccessToken("test-manufacturing@innoventity.dev", "Manufacturing");

        var response = await _client.GetWithAuthAsync($"/innovations?taxonomyNodeId={nodeId}", token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var root = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(expectedCount, root.GetProperty("totalCount").GetInt32());
    }

    /// <summary>
    /// FR-005: filtering by one specific leaf Subsector (SubA1) returns only innovations
    /// targeting that exact Subsector — excludes innovation3, which targets sibling SubA2.
    /// </summary>
    [Fact]
    public async Task ListInnovations_FilterByTaxonomyNode_ExactLeafSubsector_ExcludesSiblingLeaf()
    {
        var token = await GetAccessToken("test-manufacturing@innoventity.dev", "Manufacturing");

        var response = await _client.GetWithAuthAsync($"/innovations?taxonomyNodeId={SubA1Id}", token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var root = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        var items = root.GetProperty("items");
        Assert.Equal(2, items.GetArrayLength());

        var ids = items.EnumerateArray().Select(i => i.GetProperty("innovationId").GetString()).ToList();
        Assert.Contains(_innovation1Id.ToString(), ids);
        Assert.Contains(_innovation2Id.ToString(), ids);
        Assert.DoesNotContain(_innovation3Id.ToString(), ids);
    }

    /// <summary>
    /// spec.md US2 Acceptance Scenario 3: a filter with no matching innovations returns
    /// the empty-results state (empty list, 200 OK), not an error.
    /// </summary>
    [Fact]
    public async Task ListInnovations_FilterByTaxonomyNode_NoMatches_ReturnsEmptyListNotError()
    {
        var token = await GetAccessToken("test-manufacturing@innoventity.dev", "Manufacturing");

        var response = await _client.GetWithAuthAsync($"/innovations?taxonomyNodeId={SubC1Id}", token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var root = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        var items = root.GetProperty("items");
        Assert.Equal(0, items.GetArrayLength());
        Assert.Equal(0, root.GetProperty("totalCount").GetInt32());
    }

    [Fact]
    public async Task ListInnovations_FilterByResearchCategory_ReturnsMatched()
    {
        var token = await GetAccessToken("test-manufacturing@innoventity.dev", "Manufacturing");

        var response = await _client.GetWithAuthAsync("/innovations?researchCategory=Engineering", token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var root = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        var items = root.GetProperty("items");
        Assert.Equal(2, items.GetArrayLength());

        foreach (var item in items.EnumerateArray())
        {
            Assert.Equal("Engineering", item.GetProperty("ideaSummary").GetProperty("researchCategory").GetString());
        }
    }

    [Fact]
    public async Task ListInnovations_Pagination_ReturnsCorrectPage()
    {
        var token = await GetAccessToken("test-manufacturing@innoventity.dev", "Manufacturing");

        var responsePage1 = await _client.GetWithAuthAsync("/innovations?page=1&pageSize=2", token);
        var rootPage1 = JsonDocument.Parse(await responsePage1.Content.ReadAsStringAsync()).RootElement;

        var responsePage2 = await _client.GetWithAuthAsync("/innovations?page=2&pageSize=2", token);
        var rootPage2 = JsonDocument.Parse(await responsePage2.Content.ReadAsStringAsync()).RootElement;

        Assert.Equal(HttpStatusCode.OK, responsePage1.StatusCode);
        Assert.Equal(HttpStatusCode.OK, responsePage2.StatusCode);

        var itemsPage1 = rootPage1.GetProperty("items");
        var itemsPage2 = rootPage2.GetProperty("items");

        Assert.Equal(2, itemsPage1.GetArrayLength());
        Assert.Equal(1, itemsPage2.GetArrayLength());

        var id1 = itemsPage1[0].GetProperty("innovationId").GetString();
        var id2Page2 = itemsPage2[0].GetProperty("innovationId").GetString();
        Assert.NotEqual(id1, id2Page2);

        Assert.Equal(3, rootPage1.GetProperty("totalCount").GetInt32());
        Assert.Equal(1, rootPage1.GetProperty("page").GetInt32());
        Assert.Equal(2, rootPage1.GetProperty("pageSize").GetInt32());
    }

    /// <summary>The OpenAPI contract gives page and pageSize a minimum of 1.</summary>
    [Theory]
    [InlineData("page=0", "page")]
    [InlineData("page=-1", "page")]
    [InlineData("pageSize=0", "pageSize")]
    [InlineData("pageSize=-5", "pageSize")]
    public async Task ListInnovations_PagingBelowMinimum_Returns400NamingTheParameter(string query, string parameter)
    {
        var token = await GetAccessToken("test-manufacturing@innoventity.dev", "Manufacturing");

        var response = await _client.GetWithAuthAsync($"/innovations?{query}", token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var errors = (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors");
        Assert.Equal($"{parameter} must be 1 or greater.", errors.GetProperty(parameter)[0].GetString());
        Assert.Single(errors.EnumerateObject());
    }

    /// <summary>
    /// A page past the end is empty, however far past. The last two offsets do not fit in an int:
    /// one wraps to a negative number (a 500 on SQL Server), the other to 0 (the first page again).
    /// </summary>
    [Theory]
    [InlineData(1000, 20)]
    [InlineData(int.MaxValue, 20)]
    [InlineData(1073741825, 4)]
    public async Task ListInnovations_PagePastTheEnd_ReturnsAnEmptyPage(int page, int pageSize)
    {
        var token = await GetAccessToken("test-manufacturing@innoventity.dev", "Manufacturing");

        var response = await _client.GetWithAuthAsync($"/innovations?page={page}&pageSize={pageSize}", token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var list = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Empty(list.GetProperty("items").EnumerateArray());
        Assert.Equal(3, list.GetProperty("totalCount").GetInt32());
        Assert.Equal(page, list.GetProperty("page").GetInt32());
    }

    [Fact]
    public async Task ListInnovations_PagingAtMinimum_IsAccepted()
    {
        var token = await GetAccessToken("test-manufacturing@innoventity.dev", "Manufacturing");

        var response = await _client.GetWithAuthAsync("/innovations?page=1&pageSize=1", token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var list = await response.Content.ReadFromJsonAsync<JsonElement>();
        var item = Assert.Single(list.GetProperty("items").EnumerateArray());
        Assert.Equal(_innovation3Id, item.GetProperty("innovationId").GetGuid()); // the most recent one
        Assert.Equal(3, list.GetProperty("totalCount").GetInt32());
    }

    /// <summary>
    /// SC-002, zero missing matches: innovations published at the same instant still come back in
    /// one fixed order, so walking the pages meets each of them exactly once.
    /// </summary>
    [Fact]
    public async Task ListInnovations_SameSubmittedAt_PagesFollowAUniqueOrder()
    {
        var publishedAt = DateTimeOffset.UtcNow;
        var ids = Enumerable.Range(1, 5).Select(n => new Guid($"77777777-7777-7777-7777-77777777777{n}")).ToList();
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var leaf = await context.IndustrySubsectors.SingleAsync(s => s.Id == SubC1Id);
            foreach (var id in Enumerable.Reverse(ids)) // stored in the opposite order to the expected one
            {
                context.Innovations.Add(new Innovation(id)
                {
                    IdeaToken = Guid.NewGuid(),
                    OwnerId = _ideaGeneratorId,
                    IdeaSummary = new IdeaSummary
                    {
                        Title = $"Same Instant {id}", ProductType = "P", ResearchBackground = "B",
                        ResearchCategory = ResearchCategory.Management, IprStatus = "None"
                    },
                    Product = new Product
                    {
                        ProductDescription = "d", TechnologyDescription = "d", TargetBeneficiaries = "d",
                        ProductAdvantages = "d", DevelopmentPhase = "d", DevelopmentProcess = "d",
                        ProductKeywords = "d", AdvantageKeywords = "d"
                    },
                    Market = new Market { TargetMarket = "m", TargetCustomerBase = "m", TargetCustomerType = "B2B" },
                    CollaborationRequirement = new CollaborationRequirement { PartnersNeeded = "RD" },
                    Status = InnovationStatus.Published,
                    CreatedAt = publishedAt,
                    SubmittedAt = publishedAt,
                    TargetSubsectors = new List<IndustrySubsector> { leaf }
                });
            }
            await context.SaveChangesAsync();
        }

        var token = await GetAccessToken("test-manufacturing@innoventity.dev", "Manufacturing");
        var seen = new List<Guid>();
        for (var page = 1; page <= 3; page++)
        {
            var response = await _client.GetWithAuthAsync(
                $"/innovations?taxonomyNodeId={SubC1Id}&page={page}&pageSize=2", token);
            var list = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal(page, list.GetProperty("page").GetInt32());
            seen.AddRange(list.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("innovationId").GetGuid()));
        }

        Assert.Equal(ids, seen);
    }

    /// <summary>
    /// The body has exactly the declared shape. The declared properties are all required, so
    /// deserializing fails if the endpoint and its published contract drift apart.
    /// </summary>
    [Fact]
    public async Task ListInnovations_Body_MatchesTheDeclaredResponseType()
    {
        var token = await GetAccessToken("test-manufacturing@innoventity.dev", "Manufacturing");

        var response = await _client.GetWithAuthAsync("/innovations", token);
        var list = await response.Content.ReadFromJsonAsync<ListInnovationsResponse>();

        Assert.Equal(1, list!.Page);
        Assert.Equal(20, list.PageSize);
        Assert.Equal([_innovation3Id, _innovation2Id, _innovation1Id], list.Items.Select(i => i.InnovationId));
        var item = list.Items[^1];
        Assert.Equal(new IdeaSummaryResponse("Quantum Battery Prototype", "Energy Storage Device", "Engineering"), item.IdeaSummary);
        Assert.Equal("Published", item.Status);
        Assert.NotNull(item.SubmittedAt);
        Assert.Equal(
            new OwnerInfo { ActorId = _ideaGeneratorId, FirstName = "Sarah", LastName = "Chen", DisplayName = "Sarah Chen" },
            item.Owner);
        Assert.Equal(["Test Sub A1", "Test Sub B1"], item.TargetSubsectors.Order());
        Assert.Equal(["RD", "Manufacturing"], item.PartnersNeeded);
    }

    /// <summary>An unrecognised category is ignored, and a recognised one matches in any letter case.</summary>
    [Theory]
    [InlineData("naturalscience", 1)]
    [InlineData("NoSuchCategory", 3)]
    public async Task ListInnovations_ResearchCategory_IgnoresCaseAndUnknownValues(string category, int expectedCount)
    {
        var token = await GetAccessToken("test-manufacturing@innoventity.dev", "Manufacturing");

        var response = await _client.GetWithAuthAsync($"/innovations?researchCategory={category}", token);

        var list = await response.Content.ReadFromJsonAsync<ListInnovationsResponse>();
        Assert.Equal(expectedCount, list!.TotalCount);
    }

    [Fact]
    public async Task ListMatchingInnovations_ReturnsOnlyPublished_WithEveryField()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var leaf = await context.IndustrySubsectors.SingleAsync(s => s.Id == SubB1Id);
            var draft = await context.Innovations.SingleAsync(i => i.Id == _draftInnovationId);
            draft.TargetSubsectors.Add(leaf);
            var actor = await context.Actors.SingleAsync(a => a.Id == _manufacturingActorId);
            actor.AffiliatedSubsectors.Add(leaf);
            await context.SaveChangesAsync();
        }
        var token = await GetAccessToken("test-manufacturing@innoventity.dev", "Manufacturing");

        var response = await _client.GetWithAuthAsync("/innovations/matching", token);

        var match = Assert.Single((await response.Content.ReadFromJsonAsync<List<MatchingInnovationResponse>>())!);
        Assert.Equal(_innovation1Id, match.InnovationId);
        Assert.Equal("Quantum Battery Prototype", match.Title);
        Assert.Equal("Energy Storage Device", match.ProductType);
        Assert.Equal(["Test Sub A1", "Test Sub B1"], match.TargetSubsectors.Order());
    }

    /// <summary>FR-008: matching returns published innovations whose target Subsectors intersect the actor's affiliations.</summary>
    [Fact]
    public async Task ListMatchingInnovations_WithAffiliation_ReturnsIntersectingInnovations()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var actor = await context.Actors
                .Include(a => a.AffiliatedSubsectors)
                .FirstAsync(a => a.Id == _manufacturingActorId);
            var subsector = await context.Set<IndustrySubsector>().FirstAsync(s => s.Id == SubA1Id);
            actor.AffiliatedSubsectors.Add(subsector);
            context.SaveChanges();
        }

        var token = await GetAccessToken("test-manufacturing@innoventity.dev", "Manufacturing");

        var response = await _client.GetWithAuthAsync("/innovations/matching", token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var root = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(2, root.GetArrayLength()); // innovation1 + innovation2 target SubA1

        var submitted = root.EnumerateArray().Select(i => i.GetProperty("submittedAt").GetDateTimeOffset()).ToList();
        Assert.True(submitted[0] > submitted[1], "newest match should come first");
        Assert.All(root.EnumerateArray(), i => Assert.Equal("Sarah Chen", i.GetProperty("ownerDisplayName").GetString()));
    }

    /// <summary>spec.md US4 Acceptance Scenario 2: no declared affiliations yields an empty list, not an error.</summary>
    [Fact]
    public async Task ListMatchingInnovations_NoAffiliations_ReturnsEmptyList()
    {
        var token = await GetAccessToken("test-manufacturing@innoventity.dev", "Manufacturing");

        var response = await _client.GetWithAuthAsync("/innovations/matching", token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var root = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(0, root.GetArrayLength());
    }

    /// <summary>FR-008: matching is restricted to the same eligible partner types as affiliation itself.</summary>
    [Fact]
    public async Task ListMatchingInnovations_IneligibleActorType_Returns403()
    {
        var token = await GetAccessToken("test-generator@innoventity.dev", "IdeaGenerator");

        var response = await _client.GetWithAuthAsync("/innovations/matching", token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Forbidden", problem.GetProperty("title").GetString());
        Assert.Equal(
            "Only Manufacturing, Sales & Marketing, and R&D actors can view matching innovations.",
            problem.GetProperty("detail").GetString());
    }

    /// <summary>
    /// SC-003: a freshly-updated affiliation is reflected in the very next matching
    /// request with no stale results.
    /// </summary>
    [Fact]
    public async Task ListMatchingInnovations_AfterAffiliationUpdate_ReflectsChangeImmediately()
    {
        var token = await GetAccessToken("test-manufacturing@innoventity.dev", "Manufacturing");

        var beforeResponse = await _client.GetWithAuthAsync("/innovations/matching", token);
        var beforeRoot = JsonDocument.Parse(await beforeResponse.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(0, beforeRoot.GetArrayLength());

        var putResponse = await _client.PutWithAuthAsync(
            "/actors/me/industry-affiliations",
            JsonContent.Create(new { subsectorIds = new[] { SubA1Id } }),
            token);
        Assert.Equal(HttpStatusCode.OK, putResponse.StatusCode);

        var afterResponse = await _client.GetWithAuthAsync("/innovations/matching", token);
        var afterRoot = JsonDocument.Parse(await afterResponse.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal(2, afterRoot.GetArrayLength());
    }

    public void Dispose()
    {
        _client?.Dispose();
        _factory?.Dispose();
    }
}
