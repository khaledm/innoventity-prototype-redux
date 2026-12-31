# Blueprint: Industry Taxonomy (4-Level Hierarchy)

**Branch**: `007-industry-taxonomy` | **Date**: 2026-12-28
**Mode**: doc-only
**Total Tasks**: 59 | **Files**: 34 new, 47 modified, 0 deleted
**Phase 8 (T050–T059)**: 10 new, 43 modified, 0 deleted

## Key Decisions

- The taxonomy hierarchy is stored as four concrete EF entities (`Industry`, `IndustrySuperSector`, `IndustrySector`, `IndustrySubsector`), each with explicit parent FK properties and `IsEnabled` → T008, T009, T010, T011
- Seed data (10/20/41/114 nodes) is transcribed from research.md's canonical JSON into a compact tuple table in a new `IndustryTaxonomySeed.cs`, with deterministic positional IDs (`IND01`, `IND01-SS01`, `IND01-SS01-SC01`, `IND01-SS01-SC01-SB01`) computed by a pure builder method — avoids hand-assigning ~185 unique string codes while staying well under the 50-character `Id` limit → T015, T016, T017, T018, T019
- FR-009's "in use" guard lives on the domain entities themselves as a `Disable()` method: `IndustrySubsector.Disable()` checks its own `TargetingInnovations`/`AffiliatedActors` inverse navigation collections directly; `Industry`/`IndustrySuperSector`/`IndustrySector.Disable()` check transitively through descendant Subsectors. The guard requires the caller to have `.Include()`d the relevant navigation graph (standard EF Core pattern — no lazy-loading proxies are configured in this project) → T007, T008, T009, T010, T011
- A disabled Subsector ID submitted to Create/UpdateInnovation or the affiliation endpoint is rejected server-side with 400, matching the existing OpenAPI contract's documented response and the spec's final (reversed) clarification → T023, T025, T037, T038
- `GetIndustries` filters out any disabled node at any level from its response tree, since that endpoint is the sole data source for the picker (FR-011) and existing references don't need it (they read names directly off the Innovation's/Actor's own loaded `TargetSubsectors`/`AffiliatedSubsectors`, not from this endpoint) → T034
- The Angular client has no existing innovation create/edit form, industry-affiliation UI, or matching-innovations view; all three are new features built here, not modifications → T029, T030, T039, T042
- The client's `ActorType` enum (`user.model.ts`) uses the value `'RDOrganization'` while the backend's `ActorType.RD` enum serializes as the string `"RD"` — a pre-existing mismatch unrelated to this feature. New Angular eligibility checks compare the raw string `'RD'` (not the enum member) to avoid being silently broken by this mismatch → T039
- EF migrations in this repository are generated via `dotnet ef migrations add`, never hand-authored (every existing migration file, including ones with empty `Up`/`Down` bodies, was tool-generated against the compiled model). T021/T022 are documented as the exact command to run after T008-T020 are in place, rather than hand-written `MigrationBuilder` code that could diverge from the real compiled model → T021, T022

### Phase 8 decisions

- The client's `ActorType` enum takes the API's own value: `RDOrganization = 'RDOrganization'` becomes `RD = 'RD'`. This replaces the T039 decision above to compare raw `'RD'` strings. It changes sign-in, so `AGENTS.md` requires a human review → T050
- A 400 from the submit endpoint keeps every message: `Result<T>` gains an optional `validationErrors`, so the owner sees all unmet rules at once instead of the first → T051
- The API's CORS policy allowed `GET`, `POST`, `PUT` and `DELETE` but not `PATCH`. Submitting works through the dev proxy and would be blocked by the browser wherever the client and API have different origins, so `PATCH` is added with a preflight test → T051
- One navigation component in `AppComponent` decides which links an actor type sees. Hiding a link is a convenience; the API keeps enforcing the same rules → T052
- `page` and `pageSize` below 1 become a 400, as the OpenAPI contract states. A caller that sends 0 today will notice → T053
- The usage of a taxonomy node is passed in, not read from navigations. `Disable()` and `EnsureDeletable()` need a `TaxonomyNodeUsage`, which `AppDbContext.GetTaxonomyNodeUsageAsync` reads from the database. Forgetting an `.Include()` can no longer look like "unreferenced". This replaces the T007-T011 decision above that callers must load the navigation graph → T054, T055
- Deletion is checked in `AppDbContext.SaveChanges`, so every caller is covered and gets a message saying the node is in use. `DeleteBehavior.Restrict` stays as the last line of defence. `data-model.md` accepts the database rule as enough; this follows FR-009 instead. If you prefer `data-model.md`, amend FR-009 and skip T055 → T055
- The shared `TaxonomyNode` base class is not an EF entity. Tables, columns and keys stay the same, so Phase 8 needs **no migration** and has nothing to roll back in the database → T054, T055
- A Subsector inside a disabled branch is refused when it is submitted. Existing references stay as they are → T057
- The typed response records now match the JSON already on the wire. Only the OpenAPI description changes, not the responses → T059
- Execution order is T050 to T055, T057, T059, T056, T058. The tests in T056 use the response types from T059, and T058 drives the finished client → T056, T057, T058, T059

## Implementation Order

```
Phase 1 (Setup, already complete) → Phase 2 (Foundational: entities, guard, seed, migration)
  → Phase 3 (US1: target-Subsector selection, picker, create/edit form)  [MVP]
    → Phase 4 (US2: discovery filtering, reuses US1's picker)
    → Phase 5 (US3: partner affiliations, reuses US1's picker)
      → Phase 6 (US4: matching, depends on US2 + US3)
        → Phase 7 (Polish: seed-graph verification, fixture cleanup, full test/build run)
          → Phase 8 (Convergence: gaps found by /speckit-converge after Phases 1-7 were built)
```

---

## Phase 1: Setup (Shared Infrastructure)

### Pre-completed Tasks

| Task | File | Status |
|------|------|--------|
| T001: Verify active feature directory/branch | `specs/007-industry-taxonomy/plan.md` | Already complete — branch `007-industry-taxonomy` and directory confirmed repeatedly this session |
| T002: Record canonical seed source | `specs/007-industry-taxonomy/research.md` | Already complete — canonical JSON is in place |
| T003: Inventory existing flat Industry references | `src/Innoventity.API/`, `src/Innoventity.Client/` | Already complete — this session's file reads confirmed: backend touchpoints are `Industry.cs`, `Innovation.cs` (`TargetIndustries`), `AppDbContext.cs`, `SeedData.cs`, `CreateInnovation.cs`, `UpdateInnovation.cs`, `SubmitInnovation.cs`, `GetInnovation.cs`, `ListInnovations.cs`, `GetIndustries.cs`; the Angular client has **no** create/edit innovation form and **no** actor-affiliation UI at all today |

---

## Phase 2: Foundational (Blocking Prerequisites)

### T004: Seed-integrity and sibling-uniqueness red tests

**File**: `tests/Innoventity.API.Tests/Integration/Features/Industries/GetIndustriesTests.cs` (modify — replace entire file)

**Requirements**: FR-001, FR-010

**Dependencies**: none (red test, written before T008-T019 exist)

**Replace entire file**:

```csharp
using System.Linq;
using System.Net;
using System.Net.Http.Json;
using Innoventity.API.Domain.Entities;
using Innoventity.API.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Innoventity.API.Tests.Integration.Features.Industries;

/// <summary>
/// Seed-integrity and taxonomy-tree contract tests for GET /industries (007-industry-taxonomy).
/// Spec: FR-001 (hierarchy + sibling uniqueness), FR-010 (10/20/41/114 seed graph).
/// </summary>
public class GetIndustriesTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factoryBase;

    public GetIndustriesTests(WebApplicationFactory<Program> factory)
    {
        _factoryBase = factory;
    }

    private WebApplicationFactory<Program> CreateFactory()
    {
        var dbName = $"TestDb_GetIndustries_{Guid.NewGuid()}";

        return _factoryBase.WithWebHostBuilder(builder =>
        {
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
                    options.UseInMemoryDatabase(dbName);
                });
            });
        });
    }

    /// <summary>
    /// FR-010: the seeded taxonomy contains exactly 10 Industries, 20 Supersectors,
    /// 41 Sectors, and 114 Subsectors, with "Pharmaceuticals" under "Pharmaceuticals &amp; Biotechnology".
    /// </summary>
    [Fact]
    public async Task Seed_Contains_Exact_Taxonomy_Counts()
    {
        var factory = CreateFactory();

        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await context.Database.EnsureCreatedAsync();

        var industryCount = await context.Set<Industry>().CountAsync();
        var superSectorCount = await context.Set<IndustrySuperSector>().CountAsync();
        var sectorCount = await context.Set<IndustrySector>().CountAsync();
        var subsectorCount = await context.Set<IndustrySubsector>().CountAsync();

        Assert.Equal(10, industryCount);
        Assert.Equal(20, superSectorCount);
        Assert.Equal(41, sectorCount);
        Assert.Equal(114, subsectorCount);

        var pharma = await context.Set<IndustrySubsector>()
            .Include(s => s.Sector)
            .FirstAsync(s => s.Name == "Pharmaceuticals");
        Assert.Equal("Pharmaceuticals & Biotechnology", pharma.Sector!.Name);

        await context.Database.EnsureDeletedAsync();
    }

    /// <summary>
    /// FR-001: no two sibling nodes under the same parent share a name, at any level.
    /// </summary>
    [Fact]
    public async Task Seed_Has_No_Duplicate_Sibling_Names_At_Any_Level()
    {
        var factory = CreateFactory();

        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await context.Database.EnsureCreatedAsync();

        var industryNames = await context.Set<Industry>().Select(i => i.Name).ToListAsync();
        Assert.Equal(industryNames.Count, industryNames.Distinct().Count());

        var superSectorGroups = await context.Set<IndustrySuperSector>()
            .GroupBy(ss => ss.IndustryId)
            .Select(g => g.Select(ss => ss.Name).ToList())
            .ToListAsync();
        Assert.All(superSectorGroups, names => Assert.Equal(names.Count, names.Distinct().Count()));

        var sectorGroups = await context.Set<IndustrySector>()
            .GroupBy(s => s.SuperSectorId)
            .Select(g => g.Select(s => s.Name).ToList())
            .ToListAsync();
        Assert.All(sectorGroups, names => Assert.Equal(names.Count, names.Distinct().Count()));

        var subsectorGroups = await context.Set<IndustrySubsector>()
            .GroupBy(s => s.SectorId)
            .Select(g => g.Select(s => s.Name).ToList())
            .ToListAsync();
        Assert.All(subsectorGroups, names => Assert.Equal(names.Count, names.Distinct().Count()));

        await context.Database.EnsureDeletedAsync();
    }

    /// <summary>
    /// GET /industries returns the full nested tree (FR-005 descendant filtering depends on this shape).
    /// Spec: contracts/industry-taxonomy.openapi.yaml Industry/IndustrySuperSector/IndustrySector/IndustrySubsector schemas.
    /// </summary>
    [Fact]
    public async Task GetIndustries_Returns_Nested_Tree_With_All_Levels()
    {
        var factory = CreateFactory();
        var client = factory.CreateClient();

        var response = await client.GetAsync("/industries");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var tree = await response.Content.ReadFromJsonAsync<List<IndustryTreeResponse>>();
        Assert.NotNull(tree);
        Assert.Equal(10, tree!.Count);

        var oilAndGas = tree.First(i => i.Name == "Oil & Gas");
        Assert.Single(oilAndGas.SuperSectors);
        var oilAndGasSuperSector = oilAndGas.SuperSectors[0];
        Assert.Equal(3, oilAndGasSuperSector.Sectors.Count);
        var producers = oilAndGasSuperSector.Sectors.First(s => s.Name == "Oil & Gas Producers");
        Assert.Equal(2, producers.Subsectors.Count);
        Assert.Contains(producers.Subsectors, s => s.Name == "Exploration & Production");
    }

    private record IndustryTreeResponse(string Id, string Name, List<SuperSectorTreeResponse> SuperSectors);
    private record SuperSectorTreeResponse(string Id, string Name, List<SectorTreeResponse> Sectors);
    private record SectorTreeResponse(string Id, string Name, List<SubsectorTreeResponse> Subsectors);
    private record SubsectorTreeResponse(string Id, string Name);
}
```

**Verification**: `dotnet test --filter GetIndustriesTests` fails (red) until T008-T019 and T034 exist; passes (green) once they're implemented.

---

### T005: Hierarchy-parent unit tests

**File**: `tests/Innoventity.API.Tests/Unit/Domain/Entities/IndustryTests.cs` (new)

**Requirements**: FR-001

**Dependencies**: none (red test; file does not exist on disk today)

```csharp
using Innoventity.API.Domain.Entities;

namespace Innoventity.API.Tests.Unit.Domain.Entities;

/// <summary>
/// Unit tests for the 4-level taxonomy hierarchy's required parent relationships (FR-001).
/// </summary>
public class IndustryTests
{
    [Fact]
    public void Industry_Should_Have_Required_Name_And_DefaultEnabled()
    {
        var industry = new Industry("IND01") { Name = "Oil & Gas" };

        Assert.Equal("IND01", industry.Id);
        Assert.Equal("Oil & Gas", industry.Name);
        Assert.True(industry.IsEnabled);
        Assert.NotNull(industry.SuperSectors);
        Assert.Empty(industry.SuperSectors);
    }

    [Fact]
    public void IndustrySuperSector_Should_RequireParentIndustryId()
    {
        var superSector = new IndustrySuperSector("IND01-SS01")
        {
            Name = "Oil & Gas",
            IndustryId = "IND01"
        };

        Assert.Equal("IND01", superSector.IndustryId);
        Assert.True(superSector.IsEnabled);
        Assert.Empty(superSector.Sectors);
    }

    [Fact]
    public void IndustrySector_Should_RequireParentSuperSectorId()
    {
        var sector = new IndustrySector("IND01-SS01-SC01")
        {
            Name = "Oil & Gas Producers",
            SuperSectorId = "IND01-SS01"
        };

        Assert.Equal("IND01-SS01", sector.SuperSectorId);
        Assert.True(sector.IsEnabled);
        Assert.Empty(sector.Subsectors);
    }

    [Fact]
    public void IndustrySubsector_Should_RequireParentSectorId_And_Have_No_Children()
    {
        var subsector = new IndustrySubsector("IND01-SS01-SC01-SB01")
        {
            Name = "Exploration & Production",
            SectorId = "IND01-SS01-SC01"
        };

        Assert.Equal("IND01-SS01-SC01", subsector.SectorId);
        Assert.True(subsector.IsEnabled);
        Assert.NotNull(subsector.TargetingInnovations);
        Assert.NotNull(subsector.AffiliatedActors);
    }

    [Fact]
    public void FourLevelChain_Should_LinkViaExplicitForeignKeys()
    {
        var industry = new Industry("IND01") { Name = "Oil & Gas" };
        var superSector = new IndustrySuperSector("IND01-SS01") { Name = "Oil & Gas", IndustryId = industry.Id };
        var sector = new IndustrySector("IND01-SS01-SC01") { Name = "Oil & Gas Producers", SuperSectorId = superSector.Id };
        var subsector = new IndustrySubsector("IND01-SS01-SC01-SB01") { Name = "Exploration & Production", SectorId = sector.Id };

        industry.SuperSectors.Add(superSector);
        superSector.Sectors.Add(sector);
        sector.Subsectors.Add(subsector);

        Assert.Equal(industry.Id, superSector.IndustryId);
        Assert.Equal(superSector.Id, sector.SuperSectorId);
        Assert.Equal(sector.Id, subsector.SectorId);
        Assert.Single(industry.SuperSectors);
        Assert.Single(superSector.Sectors);
        Assert.Single(sector.Subsectors);
    }
}
```

**Verification**: `dotnet test --filter IndustryTests` fails to compile (red) until T008-T011 exist; passes once implemented.

---

### T006: `Innovation.TargetSubsectors` and submission-readiness red tests

**File**: `tests/Innoventity.API.Tests/Unit/Domain/Entities/InnovationTests.cs` (modify — replace entire file; nearly every existing test references the removed `TargetIndustries`/`Industry` types)

**Requirements**: FR-002, FR-004

**Dependencies**: T012 (entity changes land after this red test)

**Replace entire file**:

```csharp
using Innoventity.API.Domain.Entities;

namespace Innoventity.API.Tests.Unit.Domain.Entities;

public class InnovationTests
{
    private static Innovation CreateValidInnovation(Guid? id = null)
    {
        return new Innovation(id ?? Guid.NewGuid())
        {
            IdeaToken = Guid.NewGuid(),
            OwnerId = Guid.NewGuid(),
            IdeaSummary = new IdeaSummary
            {
                Title = "Quantum Battery Prototype",
                ProductType = "Energy Storage Device",
                ResearchBackground = "Lithium-air battery leveraging quantum tunneling for enhanced storage",
                ResearchCategory = ResearchCategory.Engineering,
                IprStatus = "Patent Pending"
            },
            Product = new Product
            {
                ProductDescription = "Next-generation battery technology",
                TechnologyDescription = "Quantum tunneling mechanism for enhanced energy storage",
                ProductAdvantages = "10x energy density, 50% faster charging",
                DevelopmentPhase = "Prototype",
                DevelopmentProcess = "Laboratory validation complete",
                TargetBeneficiaries = "Electric vehicle manufacturers and renewable energy providers",
                ProductKeywords = "battery, energy storage, electric vehicle",
                AdvantageKeywords = "energy density, fast charging"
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
            Status = InnovationStatus.Published,
            CreatedAt = DateTimeOffset.UtcNow,
            SubmittedAt = DateTimeOffset.UtcNow
        };
    }

    private static IndustrySubsector CreateLeafSubsector(string id = "IND01-SS01-SC01-SB01") =>
        new(id) { Name = "Exploration & Production", SectorId = "IND01-SS01-SC01" };

    [Fact]
    public void Innovation_Should_AllowValidConstruction()
    {
        var innovation = CreateValidInnovation();

        Assert.NotNull(innovation);
        Assert.Equal("Quantum Battery Prototype", innovation.IdeaSummary.Title);
        Assert.Equal(ResearchCategory.Engineering, innovation.IdeaSummary.ResearchCategory);
        Assert.Equal(InnovationStatus.Published, innovation.Status);
    }

    [Fact]
    public void Innovation_Should_InitializeTargetSubsectorsCollection()
    {
        var innovation = CreateValidInnovation();

        Assert.NotNull(innovation.TargetSubsectors);
        Assert.Empty(innovation.TargetSubsectors);
    }

    [Fact]
    public void Innovation_Should_Preserve_Root_Properties()
    {
        var id = Guid.NewGuid();
        var innovation = CreateValidInnovation(id);

        Assert.Equal(id, innovation.Id);
        Assert.NotEqual(Guid.Empty, innovation.IdeaToken);
        Assert.NotEqual(Guid.Empty, innovation.OwnerId);
        Assert.Equal(InnovationStatus.Published, innovation.Status);
        Assert.NotEqual(default, innovation.CreatedAt);
        Assert.NotNull(innovation.SubmittedAt);
    }

    [Fact]
    public void Innovation_Should_ReportComplete_When_AllOwnedSectionsComplete()
    {
        var innovation = CreateValidInnovation();
        innovation.TargetSubsectors.Add(CreateLeafSubsector());

        Assert.True(innovation.IsIdeaSummaryComplete());
        Assert.True(innovation.IsProductDetailsComplete());
        Assert.True(innovation.IsMarketDetailsSectionComplete());
        Assert.True(innovation.IsReadyForSubmission());
    }

    [Fact]
    public void Innovation_Should_NotBeReadyForSubmission_When_NoTargetSubsectors()
    {
        var innovation = CreateValidInnovation();

        Assert.False(innovation.IsReadyForSubmission());
    }

    /// <summary>FR-003: Subsectors from different top-level Industries may both be targeted.</summary>
    [Fact]
    public void Innovation_Should_AllowTargetSubsectors_AcrossDifferentIndustries()
    {
        var innovation = CreateValidInnovation();
        var healthSubsector = new IndustrySubsector("IND03-SS01-SC02-SB01")
        {
            Name = "Pharmaceuticals",
            SectorId = "IND03-SS01-SC02"
        };
        var energySubsector = CreateLeafSubsector();

        innovation.TargetSubsectors.Add(healthSubsector);
        innovation.TargetSubsectors.Add(energySubsector);

        Assert.Equal(2, innovation.TargetSubsectors.Count);
        Assert.True(innovation.IsReadyForSubmission());
    }

    [Fact]
    public void Innovation_Should_NotBeProductDetailsComplete_When_ProductDescriptionMissing()
    {
        var innovation = CreateValidInnovation();
        innovation.TargetSubsectors.Add(CreateLeafSubsector());
        innovation.Product = new Product
        {
            ProductDescription = "", // broken
            TechnologyDescription = "Channel tunneling mechanism for enhanced energy storage",
            ProductAdvantages = "10x energy density",
            DevelopmentPhase = "Prototype",
            DevelopmentProcess = "Laboratory validation complete",
            TargetBeneficiaries = "Electric vehicle manufacturers",
            ProductKeywords = "battery",
            AdvantageKeywords = "energy density"
        };

        Assert.True(innovation.IsIdeaSummaryComplete());
        Assert.False(innovation.IsProductDetailsComplete());
        Assert.False(innovation.IsReadyForSubmission());
    }

    [Fact]
    public void Innovation_Should_NotBeMarketDetailsSectionComplete_When_RelevantMarketSizeIsZero()
    {
        var innovation = CreateValidInnovation();
        innovation.TargetSubsectors.Add(CreateLeafSubsector());
        innovation.Market = new Market
        {
            TargetMarket = "Electric vehicle manufacturers",
            TargetCustomerBase = "Automotive OEMs",
            TargetCustomerType = "B2B",
            RelevantMarketSize = 0m,  // broken
            PotentialMarketSize = 150000000000m
        };

        Assert.True(innovation.IsProductDetailsComplete());
        Assert.False(innovation.IsMarketDetailsSectionComplete());
        Assert.False(innovation.IsReadyForSubmission());
    }

    [Fact]
    public void Innovation_Should_NotBeReadyForSubmission_When_PartnersNeededIsWhitespace()
    {
        var innovation = CreateValidInnovation();
        innovation.TargetSubsectors.Add(CreateLeafSubsector());
        innovation.CollaborationRequirement = new CollaborationRequirement { PartnersNeeded = "       " };

        Assert.False(innovation.IsReadyForSubmission());
    }
}
```

**Verification**: `dotnet test --filter InnovationTests` fails to compile (red) until T011/T012 exist; passes once implemented.

---

### T007: FR-009 domain-guard red tests

**File**: `tests/Innoventity.API.Tests/Integration/Features/Industries/TaxonomyNodeGuardTests.cs` (new)

**Requirements**: FR-009

**Dependencies**: T008, T009, T010, T011 (entities + guard must exist to compile; this test is still red-first since it's authored before those tasks run)

```csharp
using Innoventity.API.Domain.Entities;
using Innoventity.API.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Innoventity.API.Tests.Integration.Features.Industries;

/// <summary>
/// FR-009: a taxonomy node at any level cannot be disabled while referenced by an
/// Innovation's target Subsectors or an Actor's affiliations, enforced by each
/// entity's own Disable() guard (not solely EF's DeleteBehavior.Restrict).
/// </summary>
public class TaxonomyNodeGuardTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factoryBase;

    public TaxonomyNodeGuardTests(WebApplicationFactory<Program> factory)
    {
        _factoryBase = factory;
    }

    private WebApplicationFactory<Program> CreateFactory()
    {
        var dbName = $"TestDb_TaxonomyGuard_{Guid.NewGuid()}";

        return _factoryBase.WithWebHostBuilder(builder =>
        {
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
                    options.UseInMemoryDatabase(dbName);
                });
            });
        });
    }

    private static Innovation BuildMinimalInnovation(Guid ownerId) => new(Guid.NewGuid())
    {
        IdeaToken = Guid.NewGuid(),
        OwnerId = ownerId,
        IdeaSummary = new IdeaSummary
        {
            Title = "Guard Test Innovation",
            ProductType = "Test",
            ResearchBackground = "Background long enough to pass any length checks in this fixture.",
            ResearchCategory = ResearchCategory.Engineering,
            IprStatus = "None"
        },
        Product = new Product
        {
            ProductDescription = "d", TechnologyDescription = "d", ProductAdvantages = "d",
            DevelopmentPhase = "d", DevelopmentProcess = "d", TargetBeneficiaries = "d",
            ProductKeywords = "d", AdvantageKeywords = "d"
        },
        Market = new Market { TargetMarket = "m", TargetCustomerBase = "m", TargetCustomerType = "B2B" },
        CollaborationRequirement = new CollaborationRequirement { PartnersNeeded = "RD" },
        Status = InnovationStatus.Draft,
        CreatedAt = DateTimeOffset.UtcNow
    };

    [Fact]
    public async Task Subsector_Disable_Should_Throw_When_Referenced_By_Innovation()
    {
        var factory = CreateFactory();
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await context.Database.EnsureCreatedAsync();

        var subsector = await context.Set<IndustrySubsector>().FirstAsync();
        var innovation = BuildMinimalInnovation(Guid.NewGuid());
        innovation.TargetSubsectors.Add(subsector);
        context.Innovations.Add(innovation);
        await context.SaveChangesAsync();

        var reloaded = await context.Set<IndustrySubsector>()
            .Include(s => s.TargetingInnovations)
            .Include(s => s.AffiliatedActors)
            .FirstAsync(s => s.Id == subsector.Id);

        Assert.Throws<InvalidOperationException>(() => reloaded.Disable());
        Assert.True(reloaded.IsEnabled);

        await context.Database.EnsureDeletedAsync();
    }

    [Fact]
    public async Task Subsector_Disable_Should_Succeed_When_Unreferenced()
    {
        var factory = CreateFactory();
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await context.Database.EnsureCreatedAsync();

        var subsector = await context.Set<IndustrySubsector>()
            .Include(s => s.TargetingInnovations)
            .Include(s => s.AffiliatedActors)
            .FirstAsync();

        subsector.Disable();
        await context.SaveChangesAsync();

        Assert.False(subsector.IsEnabled);

        await context.Database.EnsureDeletedAsync();
    }

    [Fact]
    public async Task Industry_Disable_Should_Throw_When_Descendant_Subsector_Is_Referenced()
    {
        var factory = CreateFactory();
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await context.Database.EnsureCreatedAsync();

        var subsector = await context.Set<IndustrySubsector>().FirstAsync();
        var innovation = BuildMinimalInnovation(Guid.NewGuid());
        innovation.TargetSubsectors.Add(subsector);
        context.Innovations.Add(innovation);
        await context.SaveChangesAsync();

        var industry = await context.Set<Industry>()
            .Include(i => i.SuperSectors)
                .ThenInclude(ss => ss.Sectors)
                    .ThenInclude(s => s.Subsectors)
                        .ThenInclude(sub => sub.TargetingInnovations)
            .Include(i => i.SuperSectors)
                .ThenInclude(ss => ss.Sectors)
                    .ThenInclude(s => s.Subsectors)
                        .ThenInclude(sub => sub.AffiliatedActors)
            .FirstAsync(i => i.SuperSectors.Any(ss => ss.Sectors.Any(s => s.Subsectors.Any(sub => sub.Id == subsector.Id))));

        Assert.Throws<InvalidOperationException>(() => industry.Disable());

        await context.Database.EnsureDeletedAsync();
    }

    [Fact]
    public async Task Subsector_Disable_Should_Throw_When_Referenced_By_Actor_Affiliation()
    {
        var factory = CreateFactory();
        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await context.Database.EnsureCreatedAsync();

        var subsector = await context.Set<IndustrySubsector>().FirstAsync();
        var actor = new Actor(Guid.NewGuid())
        {
            Email = "guard-test@innoventity.dev",
            FirstName = "Guard",
            LastName = "Tester",
            ActorType = ActorType.Manufacturing,
            PasswordHash = "hash",
            PasswordSalt = "salt"
        };
        actor.AffiliatedSubsectors.Add(subsector);
        context.Actors.Add(actor);
        await context.SaveChangesAsync();

        var reloaded = await context.Set<IndustrySubsector>()
            .Include(s => s.TargetingInnovations)
            .Include(s => s.AffiliatedActors)
            .FirstAsync(s => s.Id == subsector.Id);

        Assert.Throws<InvalidOperationException>(() => reloaded.Disable());

        await context.Database.EnsureDeletedAsync();
    }
}
```

**Verification**: `dotnet test --filter TaxonomyNodeGuardTests` fails to compile (red) until T008-T013 exist; passes once the guard is implemented.

---

### T008: `Industry` becomes the hierarchy root

**File**: `src/Innoventity.API/Domain/Entities/Industry.cs` (modify)

**Requirements**: `data-model.md` `Industry.Id`, `Industry.Name`, `Industry.IsEnabled`, `Industry.SuperSectors`; FR-001, FR-009

**Dependencies**: none

**Replace entire file**:

```csharp
using System.ComponentModel.DataAnnotations;
using Innoventity.API.Domain.Common;

namespace Innoventity.API.Domain.Entities;

/// <summary>
/// Top-level industry classification node; root of the 4-level taxonomy hierarchy
/// (Industry -&gt; IndustrySuperSector -&gt; IndustrySector -&gt; IndustrySubsector) (007-industry-taxonomy FR-001).
/// Inherits identity-based equality from EntityBase&lt;string&gt; (R9.1).
/// </summary>
public class Industry : EntityBase<string>
{
    public Industry() : base()
    {
    }

    public Industry(string id) : base(id)
    {
    }

    [Required]
    [MaxLength(200)]
    public required string Name { get; set; }

    /// <summary>
    /// Enabled by default; disabled nodes are excluded from the picker but remain
    /// valid for existing references (FR-009 Edge Case).
    /// </summary>
    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// Zero or more child Supersectors.
    /// </summary>
    public ICollection<IndustrySuperSector> SuperSectors { get; set; } = new List<IndustrySuperSector>();

    /// <summary>
    /// Disables this Industry, unless any descendant Subsector is still referenced
    /// by an Innovation's target Subsectors or an Actor's affiliations (FR-009).
    /// Callers must have loaded SuperSectors.Sectors.Subsectors.TargetingInnovations/AffiliatedActors.
    /// </summary>
    public void Disable()
    {
        var hasReferencedDescendant = SuperSectors
            .SelectMany(ss => ss.Sectors)
            .SelectMany(s => s.Subsectors)
            .Any(sub => sub.TargetingInnovations.Count > 0 || sub.AffiliatedActors.Count > 0);

        if (hasReferencedDescendant)
        {
            throw new InvalidOperationException(
                $"Cannot disable Industry '{Name}': a descendant Subsector is still referenced by at least one Innovation or Actor.");
        }

        IsEnabled = false;
    }
}
```

**Verification**: `dotnet build`; T005's `IndustryTests` compile and pass.

---

### T009: `IndustrySuperSector` entity

**File**: `src/Innoventity.API/Domain/Entities/IndustrySuperSector.cs` (new)

**Requirements**: `data-model.md` `IndustrySuperSector.Id`, `.Name`, `.IsEnabled`, `.IndustryId`, `.Sectors`; FR-001, FR-009

**Dependencies**: T008 (`Industry` must exist for the FK relationship to compile)

```csharp
using System.ComponentModel.DataAnnotations;
using Innoventity.API.Domain.Common;

namespace Innoventity.API.Domain.Entities;

/// <summary>
/// Second-level taxonomy node; belongs to exactly one Industry (007-industry-taxonomy FR-001).
/// </summary>
public class IndustrySuperSector : EntityBase<string>
{
    public IndustrySuperSector() : base()
    {
    }

    public IndustrySuperSector(string id) : base(id)
    {
    }

    [Required]
    [MaxLength(200)]
    public required string Name { get; set; }

    public bool IsEnabled { get; set; } = true;

    [Required]
    public required string IndustryId { get; set; }

    public Industry? Industry { get; set; }

    public ICollection<IndustrySector> Sectors { get; set; } = new List<IndustrySector>();

    /// <summary>
    /// Disables this Supersector, unless any descendant Subsector is still referenced
    /// by an Innovation's target Subsectors or an Actor's affiliations (FR-009).
    /// Callers must have loaded Sectors.Subsectors.TargetingInnovations/AffiliatedActors.
    /// </summary>
    public void Disable()
    {
        var hasReferencedDescendant = Sectors
            .SelectMany(s => s.Subsectors)
            .Any(sub => sub.TargetingInnovations.Count > 0 || sub.AffiliatedActors.Count > 0);

        if (hasReferencedDescendant)
        {
            throw new InvalidOperationException(
                $"Cannot disable Supersector '{Name}': a descendant Subsector is still referenced by at least one Innovation or Actor.");
        }

        IsEnabled = false;
    }
}
```

**Verification**: `dotnet build`; T005's `IndustryTests` compile and pass.

---

### T010: `IndustrySector` entity

**File**: `src/Innoventity.API/Domain/Entities/IndustrySector.cs` (new)

**Requirements**: `data-model.md` `IndustrySector.Id`, `.Name`, `.IsEnabled`, `.SuperSectorId`, `.Subsectors`; FR-001, FR-009

**Dependencies**: T009

```csharp
using System.ComponentModel.DataAnnotations;
using Innoventity.API.Domain.Common;

namespace Innoventity.API.Domain.Entities;

/// <summary>
/// Third-level taxonomy node; belongs to exactly one Supersector (007-industry-taxonomy FR-001).
/// </summary>
public class IndustrySector : EntityBase<string>
{
    public IndustrySector() : base()
    {
    }

    public IndustrySector(string id) : base(id)
    {
    }

    [Required]
    [MaxLength(200)]
    public required string Name { get; set; }

    public bool IsEnabled { get; set; } = true;

    [Required]
    public required string SuperSectorId { get; set; }

    public IndustrySuperSector? SuperSector { get; set; }

    public ICollection<IndustrySubsector> Subsectors { get; set; } = new List<IndustrySubsector>();

    /// <summary>
    /// Disables this Sector, unless any child Subsector is still referenced by an
    /// Innovation's target Subsectors or an Actor's affiliations (FR-009).
    /// Callers must have loaded Subsectors.TargetingInnovations/AffiliatedActors.
    /// </summary>
    public void Disable()
    {
        var hasReferencedChild = Subsectors
            .Any(sub => sub.TargetingInnovations.Count > 0 || sub.AffiliatedActors.Count > 0);

        if (hasReferencedChild)
        {
            throw new InvalidOperationException(
                $"Cannot disable Sector '{Name}': a child Subsector is still referenced by at least one Innovation or Actor.");
        }

        IsEnabled = false;
    }
}
```

**Verification**: `dotnet build`; T005's `IndustryTests` compile and pass.

---

### T011: `IndustrySubsector` entity (leaf)

**File**: `src/Innoventity.API/Domain/Entities/IndustrySubsector.cs` (new)

**Requirements**: `data-model.md` `IndustrySubsector.Id`, `.Name`, `.IsEnabled`, `.SectorId`; FR-001, FR-009

**Dependencies**: T010

```csharp
using System.ComponentModel.DataAnnotations;
using Innoventity.API.Domain.Common;

namespace Innoventity.API.Domain.Entities;

/// <summary>
/// Leaf-level taxonomy node targeted by Innovations and declared by Actors
/// (007-industry-taxonomy FR-001, FR-002, FR-006). Belongs to exactly one Sector.
/// </summary>
public class IndustrySubsector : EntityBase<string>
{
    public IndustrySubsector() : base()
    {
    }

    public IndustrySubsector(string id) : base(id)
    {
    }

    [Required]
    [MaxLength(200)]
    public required string Name { get; set; }

    public bool IsEnabled { get; set; } = true;

    [Required]
    public required string SectorId { get; set; }

    public IndustrySector? Sector { get; set; }

    /// <summary>
    /// Inverse navigation: Innovations whose target Subsectors include this node.
    /// Populated only when explicitly included; required for the FR-009 Disable() guard.
    /// </summary>
    public ICollection<Innovation> TargetingInnovations { get; set; } = new List<Innovation>();

    /// <summary>
    /// Inverse navigation: Actors whose affiliations include this node.
    /// Populated only when explicitly included; required for the FR-009 Disable() guard.
    /// </summary>
    public ICollection<Actor> AffiliatedActors { get; set; } = new List<Actor>();

    /// <summary>
    /// Disables this Subsector, unless it is still referenced by at least one
    /// Innovation's target Subsectors or Actor's affiliations (FR-009).
    /// Callers must have loaded TargetingInnovations and AffiliatedActors.
    /// </summary>
    public void Disable()
    {
        if (TargetingInnovations.Count > 0 || AffiliatedActors.Count > 0)
        {
            throw new InvalidOperationException(
                $"Cannot disable Subsector '{Name}': it is still referenced by at least one Innovation's target Subsectors or Actor's affiliations.");
        }

        IsEnabled = false;
    }
}
```

**Verification**: `dotnet build`; T005's `IndustryTests` and T007's `TaxonomyNodeGuardTests` compile and pass.

---

### T012: Replace `Innovation.TargetIndustries` with `Innovation.TargetSubsectors`

**File**: `src/Innoventity.API/Domain/Entities/Innovation.cs` (modify)

**Requirements**: `data-model.md` `Innovation.TargetSubsectors`; FR-002, FR-004

**Dependencies**: T011

**Before** (line 91):

```csharp
    public bool IsMarketDetailsSectionComplete() =>
        Market.IsComplete() && TargetIndustries.Count > 0;
```

**After**:

```csharp
    public bool IsMarketDetailsSectionComplete() =>
        Market.IsComplete() && TargetSubsectors.Count > 0;
```

**Before** (line 59):

```csharp
    /// <summary>
    /// Target industries for this innovation (many-to-many relationship)
    /// </summary>
    public ICollection<Industry> TargetIndustries { get; set; } = new List<Industry>();
```

**After**:

```csharp
    /// <summary>
    /// Target leaf Subsectors for this innovation (many-to-many relationship).
    /// Replaces the flat TargetIndustries association (007-industry-taxonomy FR-002).
    /// </summary>
    public ICollection<IndustrySubsector> TargetSubsectors { get; set; } = new List<IndustrySubsector>();
```

**Verification**: `dotnet build`; T006's `InnovationTests` compile and pass.

---

### T013: Add `Actor.AffiliatedSubsectors`

**File**: `src/Innoventity.API/Domain/Entities/Actor.cs` (modify)

**Requirements**: `data-model.md` `Actor.AffiliatedSubsectors`; FR-006, FR-007

**Dependencies**: T011

**Before** (line 163):

```csharp
    /// <summary>
    /// Computed property for sortable name (LastName, FirstName)
    /// Not stored in database
    /// </summary>
    public string SortableName => $"{LastName}, {FirstName}";
}
```

**After**:

```csharp
    /// <summary>
    /// Computed property for sortable name (LastName, FirstName)
    /// Not stored in database
    /// </summary>
    public string SortableName => $"{LastName}, {FirstName}";

    /// <summary>
    /// Industry Subsectors this actor is affiliated with (007-industry-taxonomy FR-006).
    /// Populated only for Manufacturing, SalesMarketing, and RD actor types
    /// (enforced at the API layer, see IsEligibleForIndustryAffiliation below) — the
    /// collection exists on every Actor row but is only ever written for eligible types.
    /// </summary>
    public ICollection<IndustrySubsector> AffiliatedSubsectors { get; set; } = new List<IndustrySubsector>();

    /// <summary>
    /// True for the partner actor types allowed to declare industry affiliations (FR-006, FR-007).
    /// </summary>
    public bool IsEligibleForIndustryAffiliation() =>
        ActorType is ActorType.Manufacturing or ActorType.SalesMarketing or ActorType.RD;
}
```

**Verification**: `dotnet build`.

---

### T014: Configure the taxonomy hierarchy, join tables, and `DeleteBehavior.Restrict` in `AppDbContext`

**File**: `src/Innoventity.API/Infrastructure/Persistence/AppDbContext.cs` (modify)

**Requirements**: `data-model.md` Seed Constraints (unique `(ParentId, Name)` indexes), FR-001, FR-002, FR-006

**Dependencies**: T008, T009, T010, T011, T012, T013, T019 (the `IndustryTaxonomySeed` helper referenced here is introduced in T019 below; both land in the same commit)

**Before** (line 268, the whole "Configure Industry entity" block — highest line number, replaced first):

```csharp
        // Configure Industry entity
        modelBuilder.Entity<Industry>(entity =>
        {
            entity.HasKey(i => i.Id);  // Renamed from IndustryId (R9.1)

            entity.Property(i => i.Id)  // Renamed from IndustryId (R9.1)
                  .IsRequired()
                  .HasMaxLength(50);

            entity.Property(i => i.Name)
                  .IsRequired()
                  .HasMaxLength(200);

            // Seed industry master list (Phase 0 - flat structure)
            // Based on legacy SchemaBuilder/GetCommonLookupSql ICB taxonomy
            // Future: Expand to hierarchical SuperSector → Sector → Subsector structure
            entity.HasData(
                // Core industries (Phase 0 minimum requirement)
                new Industry("HLTH-001") { Name = "Health Care" },
                new Industry("TECH-001") { Name = "Technology" },
                new Industry("ENRG-001") { Name = "Oil & Gas" },  // Includes Renewable Energy subsector
                new Industry("AUTO-001") { Name = "Consumer Goods" },  // Includes Automobiles subsector

                // Additional industries (production completeness)
                new Industry("INDU-001") { Name = "Industrials" },
                new Industry("FIN-001") { Name = "Financials" },
                new Industry("TCOM-001") { Name = "Telecommunications" },
                new Industry("CSVC-001") { Name = "Consumer Services" },
                new Industry("UTIL-001") { Name = "Utilities" },
                new Industry("MTRL-001") { Name = "Basic Materials" }
            );
        });
```

**After**:

```csharp
        // Configure the 4-level taxonomy hierarchy (007-industry-taxonomy FR-001, FR-002, FR-006, FR-009, FR-010)
        modelBuilder.Entity<Industry>(entity =>
        {
            entity.HasKey(i => i.Id);

            entity.Property(i => i.Id)
                  .IsRequired()
                  .HasMaxLength(50);

            entity.Property(i => i.Name)
                  .IsRequired()
                  .HasMaxLength(200);

            entity.Property(i => i.IsEnabled)
                  .IsRequired()
                  .HasDefaultValue(true);

            // FR-001: top-level sibling names must be unique
            entity.HasIndex(i => i.Name)
                  .IsUnique()
                  .HasDatabaseName("IX_Industry_Name");
        });

        modelBuilder.Entity<IndustrySuperSector>(entity =>
        {
            entity.HasKey(ss => ss.Id);

            entity.Property(ss => ss.Id)
                  .IsRequired()
                  .HasMaxLength(50);

            entity.Property(ss => ss.Name)
                  .IsRequired()
                  .HasMaxLength(200);

            entity.Property(ss => ss.IsEnabled)
                  .IsRequired()
                  .HasDefaultValue(true);

            entity.HasOne(ss => ss.Industry)
                  .WithMany(i => i.SuperSectors)
                  .HasForeignKey(ss => ss.IndustryId)
                  .OnDelete(DeleteBehavior.Restrict);

            // FR-001: sibling Supersector names must be unique within their parent Industry
            entity.HasIndex(ss => new { ss.IndustryId, ss.Name })
                  .IsUnique()
                  .HasDatabaseName("IX_IndustrySuperSector_IndustryId_Name");
        });

        modelBuilder.Entity<IndustrySector>(entity =>
        {
            entity.HasKey(s => s.Id);

            entity.Property(s => s.Id)
                  .IsRequired()
                  .HasMaxLength(50);

            entity.Property(s => s.Name)
                  .IsRequired()
                  .HasMaxLength(200);

            entity.Property(s => s.IsEnabled)
                  .IsRequired()
                  .HasDefaultValue(true);

            entity.HasOne(s => s.SuperSector)
                  .WithMany(ss => ss.Sectors)
                  .HasForeignKey(s => s.SuperSectorId)
                  .OnDelete(DeleteBehavior.Restrict);

            // FR-001: sibling Sector names must be unique within their parent Supersector
            entity.HasIndex(s => new { s.SuperSectorId, s.Name })
                  .IsUnique()
                  .HasDatabaseName("IX_IndustrySector_SuperSectorId_Name");
        });

        modelBuilder.Entity<IndustrySubsector>(entity =>
        {
            entity.HasKey(sub => sub.Id);

            entity.Property(sub => sub.Id)
                  .IsRequired()
                  .HasMaxLength(50);

            entity.Property(sub => sub.Name)
                  .IsRequired()
                  .HasMaxLength(200);

            entity.Property(sub => sub.IsEnabled)
                  .IsRequired()
                  .HasDefaultValue(true);

            entity.HasOne(sub => sub.Sector)
                  .WithMany(s => s.Subsectors)
                  .HasForeignKey(sub => sub.SectorId)
                  .OnDelete(DeleteBehavior.Restrict);

            // FR-001: sibling Subsector names must be unique within their parent Sector
            entity.HasIndex(sub => new { sub.SectorId, sub.Name })
                  .IsUnique()
                  .HasDatabaseName("IX_IndustrySubsector_SectorId_Name");

            // FR-002: Innovation <-> IndustrySubsector (replaces the former InnovationIndustry join table)
            entity.HasMany(sub => sub.TargetingInnovations)
                  .WithMany(i => i.TargetSubsectors)
                  .UsingEntity<Dictionary<string, object>>(
                      "InnovationTargetSubsector",
                      j => j.HasOne<Innovation>()
                            .WithMany()
                            .HasForeignKey("InnovationId")
                            .OnDelete(DeleteBehavior.Cascade),
                      j => j.HasOne<IndustrySubsector>()
                            .WithMany()
                            .HasForeignKey("IndustrySubsectorId")
                            .OnDelete(DeleteBehavior.Restrict));

            // FR-006: Actor <-> IndustrySubsector (partner affiliations)
            entity.HasMany(sub => sub.AffiliatedActors)
                  .WithMany(a => a.AffiliatedSubsectors)
                  .UsingEntity<Dictionary<string, object>>(
                      "ActorIndustrySubsector",
                      j => j.HasOne<Actor>()
                            .WithMany()
                            .HasForeignKey("ActorId")
                            .OnDelete(DeleteBehavior.Cascade),
                      j => j.HasOne<IndustrySubsector>()
                            .WithMany()
                            .HasForeignKey("IndustrySubsectorId")
                            .OnDelete(DeleteBehavior.Restrict));
        });

        // Seed the complete 10/20/41/114 taxonomy graph (FR-010); see IndustryTaxonomySeed.cs (T019)
        var (seedIndustries, seedSuperSectors, seedSectors, seedSubsectors) = IndustryTaxonomySeed.BuildSeedEntities();
        modelBuilder.Entity<Industry>().HasData(seedIndustries);
        modelBuilder.Entity<IndustrySuperSector>().HasData(seedSuperSectors);
        modelBuilder.Entity<IndustrySector>().HasData(seedSectors);
        modelBuilder.Entity<IndustrySubsector>().HasData(seedSubsectors);
```

**Before** (line 253, the Innovation entity's old many-to-many block — lower line number, replaced second):

```csharp
            // Configure many-to-many relationship with Industry
            entity.HasMany(i => i.TargetIndustries)
                  .WithMany()
                  .UsingEntity<Dictionary<string, object>>(
                      "InnovationIndustry",
                      j => j.HasOne<Industry>()
                            .WithMany()
                            .HasForeignKey("IndustryId")
                            .OnDelete(DeleteBehavior.Cascade),
                      j => j.HasOne<Innovation>()
                            .WithMany()
                            .HasForeignKey("InnovationId")
                            .OnDelete(DeleteBehavior.Cascade));
        });
```

**After**:

```csharp
            // Innovation <-> IndustrySubsector many-to-many is configured from the
            // IndustrySubsector side below (007-industry-taxonomy FR-002), replacing
            // the former flat InnovationIndustry join table.
        });
```

**Verification**: `dotnet build`; T004's `GetIndustriesTests` and T007's `TaxonomyNodeGuardTests` compile. Do not run `dotnet ef migrations add` yet — T019 (the seed helper this block calls) must land first, or `OnModelCreating` will fail to compile.

---

### T015: Map every canonical-JSON `industries` entry

**File**: `src/Innoventity.API/Infrastructure/Persistence/IndustryTaxonomySeed.cs` (new)

**Requirements**: FR-010; research.md canonical JSON (10 Industries)

**Dependencies**: T011

This single file satisfies T015 (Industries), T016 (Supersectors), T017 (Sectors), and T018 (Subsectors) together, since all four levels come from one literal transcription of research.md's JSON — see T016/T017/T018 below for where each level's mapping lives within it.

```csharp
using Innoventity.API.Domain.Entities;

namespace Innoventity.API.Infrastructure.Persistence;

/// <summary>
/// Canonical 10/20/41/114 industry taxonomy seed, transcribed directly from the
/// JSON in research.md (007-industry-taxonomy FR-010). Every (Industry, Supersector,
/// Sector, Subsector[]) tuple below is a literal, complete copy of that source —
/// no node, parent relationship, or name is invented or substituted.
///
/// IDs are generated positionally (IND01, IND01-SS01, IND01-SS01-SC01,
/// IND01-SS01-SC01-SB01, ...) rather than derived from names, so they stay well
/// under the 50-character Id limit (data-model.md) regardless of name length —
/// the longest possible Id here is 20 characters.
/// </summary>
public static class IndustryTaxonomySeed
{
    private static readonly (string Name, (string Name, (string Name, string[] Subsectors)[] Sectors)[] SuperSectors)[] Taxonomy = new[]
    {
        ("Oil & Gas", new[]
        {
            ("Oil & Gas", new[]
            {
                ("Oil & Gas Producers", new[] { "Exploration & Production", "Integrated Oil & Gas" }),
                ("Equipment, Services & Distribution", new[] { "Oil Equipment & Services", "Pipelines" }),
                ("Alternative Energy", new[] { "Renewable Energy Equipment", "Alternative Fuels" }),
            }),
        }),
        ("Industrials", new[]
        {
            ("Construction & Materials", new[]
            {
                ("Construction & Materials", new[] { "Building Materials & Fixtures", "Heavy Construction" }),
            }),
            ("Industrial Goods & Services", new[]
            {
                ("Aerospace & Defense", new[] { "Aerospace", "Defense" }),
                ("General Industrials", new[] { "Containers & Packaging", "Diversified Industrials" }),
                ("Electronic & Electrical Equipment", new[] { "Electrical Components & Equipment", "Electronic Equipment" }),
                ("Industrial Engineering", new[] { "Commercial Vehicles & Trucks", "Industrial Machinery" }),
                ("Industrial Transportation", new[] { "Delivery Services", "Marine Transportation", "Railroads", "Transportation Services", "Trucking" }),
                ("Support Services", new[] { "Business Support Services", "Business Training & Employment Agencies", "Financial Administration", "Industrial Suppliers", "Waste & Disposal Services" }),
            }),
        }),
        ("Health Care", new[]
        {
            ("Health Care", new[]
            {
                ("Health Care Equipment & Services", new[] { "Health Care Providers", "Medical Equipment", "Medical Supplies" }),
                ("Pharmaceuticals & Biotechnology", new[] { "Pharmaceuticals", "Biotechnology" }),
            }),
        }),
        ("Technology", new[]
        {
            ("Technology", new[]
            {
                ("Software & Computer Services", new[] { "Computer Services", "Internet", "Software" }),
                ("Technology Hardware & Equipment", new[] { "Computer Hardware", "Electronic Office Equipment", "Semiconductors", "Telecommunications Equipment" }),
            }),
        }),
        ("Financials", new[]
        {
            ("Banks", new[]
            {
                ("Banks", new[] { "Banks" }),
            }),
            ("Insurance", new[]
            {
                ("Nonlife Insurance", new[] { "Full Line Insurance", "Insurance Brokers", "Property & Casualty Insurance", "Reinsurance" }),
                ("Life Insurance", new[] { "Life Insurance" }),
            }),
            ("Real Estate", new[]
            {
                ("Real Estate Investment & Services", new[] { "Real Estate Holding & Development", "Real Estate Services" }),
                ("Real Estate Investment Trusts", new[] { "Industrial & Office REITs", "Retail REITs", "Residential REITs", "Diversified REITs", "Specialty REITs", "Mortgage REITs", "Hotel & Lodging REITs" }),
            }),
            ("Financial Services", new[]
            {
                ("Financial Services", new[] { "Asset Managers", "Consumer Finance", "Specialty Finance", "Investment Services", "Mortgage Finance" }),
            }),
            ("Equity/Non-Equity Investment Instruments", new[]
            {
                ("Equity Investment Instruments", new[] { "Equity Investment Instruments" }),
                ("Nonequity Investment Instruments", new[] { "Nonequity Investment Instruments" }),
            }),
        }),
        ("Telecommunications", new[]
        {
            ("Telecommunications", new[]
            {
                ("Fixed Line Telecommunications", new[] { "Fixed Line Telecommunications" }),
                ("Mobile Telecommunications", new[] { "Mobile Telecommunications" }),
            }),
        }),
        ("Consumer Services", new[]
        {
            ("Retail", new[]
            {
                ("Food & Drug Retailers", new[] { "Drug Retailers", "Food Retailers & Wholesalers" }),
                ("General Retailers", new[] { "Apparel Retailers", "Broadline Retailers", "Home Improvement Retailers", "Specialized Consumer Services", "Specialty Retailers" }),
            }),
            ("Media", new[]
            {
                ("Media", new[] { "Broadcasting & Entertainment", "Media Agencies", "Publishing" }),
            }),
            ("Travel & Leisure", new[]
            {
                ("Travel & Leisure", new[] { "Airlines", "Gambling", "Hotels", "Recreational Services", "Restaurants & Bars", "Travel & Tourism" }),
            }),
        }),
        ("Utilities", new[]
        {
            ("Utilities", new[]
            {
                ("Electricity", new[] { "Conventional Electricity", "Alternative Electricity" }),
                ("Gas, Water & Multiutilities", new[] { "Gas Distribution", "Multiutilities", "Water" }),
            }),
        }),
        ("Basic Materials", new[]
        {
            ("Chemicals", new[]
            {
                ("Chemicals", new[] { "Commodity Chemicals", "Specialty Chemicals" }),
            }),
            ("Basic Resources", new[]
            {
                ("Forestry & Paper", new[] { "Forestry", "Paper" }),
                ("Industrial Metals & Mining", new[] { "Aluminum", "Nonferrous Metals", "Iron & Steel" }),
                ("Mining", new[] { "Coal", "Diamonds & Gemstones", "General Mining", "Gold Mining", "Platinum & Precious Metals" }),
            }),
        }),
        ("Consumer Goods", new[]
        {
            ("Automobiles & Parts", new[]
            {
                ("Automobiles & Parts", new[] { "Automobiles", "Auto Parts", "Tires" }),
            }),
            ("Food & Beverage", new[]
            {
                ("Beverages", new[] { "Brewers", "Distillers & Vintners", "Soft Drinks" }),
                ("Food Producers", new[] { "Farming & Fishing", "Food Products" }),
            }),
            ("Personal & Household Goods", new[]
            {
                ("Household Goods & Home Construction", new[] { "Durable Household Products", "Nondurable Household Products", "Furnishings", "Home Construction" }),
                ("Leisure Goods", new[] { "Consumer Electronics", "Recreational Products", "Toys" }),
                ("Personal Goods", new[] { "Clothing & Accessories", "Footwear", "Personal Products" }),
                ("Tobacco", new[] { "Tobacco" }),
            }),
        }),
    };

    private readonly record struct SeedRow(
        string IndustryId, string IndustryName,
        string SuperSectorId, string SuperSectorName,
        string SectorId, string SectorName,
        string SubsectorId, string SubsectorName);

    /// <summary>
    /// Pure flattening of <see cref="Taxonomy"/> into one row per Subsector, computing
    /// every ancestor's positional ID along the way. Each entity array below is a plain
    /// projection of this single sequence rather than four separate mutable builds.
    /// </summary>
    private static IEnumerable<SeedRow> FlattenTaxonomy() =>
        Taxonomy.SelectMany((industry, i) =>
        {
            var industryId = $"IND{i + 1:D2}";
            return industry.SuperSectors.SelectMany((superSector, ss) =>
            {
                var superSectorId = $"{industryId}-SS{ss + 1:D2}";
                return superSector.Sectors.SelectMany((sector, sc) =>
                {
                    var sectorId = $"{superSectorId}-SC{sc + 1:D2}";
                    return sector.Subsectors.Select((subsectorName, sb) =>
                        new SeedRow(
                            industryId, industry.Name,
                            superSectorId, superSector.Name,
                            sectorId, sector.Name,
                            $"{sectorId}-SB{sb + 1:D2}", subsectorName));
                });
            });
        });

    /// <summary>
    /// Projects <see cref="FlattenTaxonomy"/> into the four flat, explicitly-keyed entity
    /// arrays EF Core's HasData requires — one call per entity type, FK values set
    /// directly rather than via shared object graphs (T014 passes these to HasData).
    /// </summary>
    public static (Industry[] Industries, IndustrySuperSector[] SuperSectors, IndustrySector[] Sectors, IndustrySubsector[] Subsectors) BuildSeedEntities()
    {
        var rows = FlattenTaxonomy().ToArray();

        var industries = rows
            .DistinctBy(r => r.IndustryId)
            .Select(r => new Industry(r.IndustryId) { Name = r.IndustryName })
            .ToArray();

        var superSectors = rows
            .DistinctBy(r => r.SuperSectorId)
            .Select(r => new IndustrySuperSector(r.SuperSectorId) { Name = r.SuperSectorName, IndustryId = r.IndustryId })
            .ToArray();

        var sectors = rows
            .DistinctBy(r => r.SectorId)
            .Select(r => new IndustrySector(r.SectorId) { Name = r.SectorName, SuperSectorId = r.SuperSectorId })
            .ToArray();

        var subsectors = rows
            .Select(r => new IndustrySubsector(r.SubsectorId) { Name = r.SubsectorName, SectorId = r.SectorId })
            .ToArray();

        return (industries, superSectors, sectors, subsectors);
    }
}
```

**Verification**: `dotnet build`; T004's `Seed_Contains_Exact_Taxonomy_Counts` test (once T014's `HasData` calls are wired in) confirms 10/20/41/114 and the Pharmaceuticals placement.

---

### T016: Map every canonical-JSON `superSectors` entry to its exact parent Industry

**File**: `src/Innoventity.API/Infrastructure/Persistence/IndustryTaxonomySeed.cs` (same file as T015)

**Requirements**: FR-010 (20 Supersectors, each correctly parented)

**Dependencies**: T015

Satisfied by the second tuple element of each `Taxonomy` row (the `SuperSectors` array shown under T015) and the `superSectorId = $"{industryId}-SS{ss + 1:D2}"` / `IndustryId = industryId` assignment in `BuildSeedEntities()`'s outer loop.

**Verification**: Covered by T004's `Seed_Contains_Exact_Taxonomy_Counts` (count = 20) and `GetIndustries_Returns_Nested_Tree_With_All_Levels` (parent linkage).

---

### T017: Map every canonical-JSON `sectors` entry to its exact parent Supersector

**File**: `src/Innoventity.API/Infrastructure/Persistence/IndustryTaxonomySeed.cs` (same file as T015)

**Requirements**: FR-010 (41 Sectors, each correctly parented)

**Dependencies**: T016

Satisfied by each Supersector tuple's `Sectors` array (shown under T015) and the `sectorId = $"{superSectorId}-SC{sc + 1:D2}"` / `SuperSectorId = superSectorId` assignment in `BuildSeedEntities()`'s middle loop.

**Verification**: Covered by T004's `Seed_Contains_Exact_Taxonomy_Counts` (count = 41).

---

### T018: Map every canonical-JSON `subsectors` entry to its exact parent Sector

**File**: `src/Innoventity.API/Infrastructure/Persistence/IndustryTaxonomySeed.cs` (same file as T015)

**Requirements**: FR-010 (114 Subsectors, each correctly parented); `"Pharmaceuticals"` under `"Pharmaceuticals & Biotechnology"`

**Dependencies**: T017

Satisfied by each Sector tuple's `Subsectors` string array (shown under T015 — note `("Pharmaceuticals & Biotechnology", new[] { "Pharmaceuticals", "Biotechnology" })` already carries the corrected placement) and the `subsectorId = $"{sectorId}-SB{sb + 1:D2}"` / `SectorId = sectorId` assignment in `BuildSeedEntities()`'s innermost loop.

**Verification**: Covered by T004's `Seed_Contains_Exact_Taxonomy_Counts` (count = 114, Pharmaceuticals placement assertion).

---

### T019: Deterministic seed methods, called from EF model configuration

**File**: `src/Innoventity.API/Infrastructure/Persistence/IndustryTaxonomySeed.cs` (`BuildSeedEntities()`, shown under T015) and `src/Innoventity.API/Infrastructure/Persistence/AppDbContext.cs` (the call site, shown under T014)

**Requirements**: FR-010 (deterministic seed)

**Dependencies**: T015, T014

`BuildSeedEntities()` is a pure function of the literal `Taxonomy` table — same input, same output, every time `OnModelCreating` runs (including when `dotnet ef migrations add` evaluates the model to generate T021's migration). No `SeedData.cs` changes are needed for the taxonomy itself; `SeedData.cs`'s own change (replacing the legacy Electronics/Energy references on the demo Innovation) is T020 below.

**Verification**: Already covered by T014's and T015's verification steps — this task has no additional content of its own.

---

### T020: Replace legacy Electronics/Renewable-Energy demo-seed references

**File**: `src/Innoventity.API/Infrastructure/Persistence/SeedData.cs` (modify)

**Requirements**: FR-002, FR-010; SC-004

**Dependencies**: T015-T018 (the real Subsector rows this references must exist)

**Before** (line 112, the demo Innovation's target association — highest line number, replaced first):

```csharp
            TargetIndustries = new List<Industry> { electronicsIndustry, energyIndustry }
```

**After**:

```csharp
            TargetSubsectors = new List<IndustrySubsector> { computerHardwareSubsector, renewableEnergySubsector }
```

**Before** (line 32, the legacy flat Industry seed rows — lower line number, replaced second):

```csharp
        // Seed Industries
        var electronicsIndustry = new Industry("ELEC-001")
        {
            Name = "Electronics"
        };

        var energyIndustry = new Industry("ENRG-001")
        {
            Name = "Renewable Energy"
        };

        context.Set<Industry>().AddRange(electronicsIndustry, energyIndustry);
```

**After**:

```csharp
        // Reference real taxonomy leaf Subsectors (007-industry-taxonomy) instead of the
        // legacy flat Electronics/Renewable-Energy Industry rows this demo Innovation used to target.
        var computerHardwareSubsector = await context.Set<IndustrySubsector>()
            .FirstAsync(s => s.Id == "IND04-SS01-SC02-SB01"); // Technology > Technology Hardware & Equipment > Computer Hardware

        var renewableEnergySubsector = await context.Set<IndustrySubsector>()
            .FirstAsync(s => s.Id == "IND01-SS01-SC03-SB01"); // Oil & Gas > Alternative Energy > Renewable Energy Equipment
```

**Verification**: `dotnet build`; T043's E2E seed-graph check confirms the demo Innovation has valid, enabled target Subsectors (SC-004).

---

### T021: Generate the EF Core migration

**File**: `src/Innoventity.API/Infrastructure/Persistence/Migrations/<timestamp>_AddIndustryTaxonomyHierarchy.cs` (new — generated, not hand-written)

**Requirements**: data-model.md Relationships/Seed Constraints; FR-001, FR-002, FR-006, FR-009, FR-010

**Dependencies**: T008-T020 (the full compiled model must reflect every entity, relationship, and seed-data change before the migration is generated)

Every existing migration in this repository (including ones with empty `Up`/`Down` bodies, like `20260823142911_ComposeInnovationSections.cs`) was produced by the EF Core CLI against the actual compiled model — never hand-authored. Hand-writing `MigrationBuilder` calls for a change this size (four new tables, two new join tables, a dropped join table, several unique indexes, and 185 seeded rows) risks producing a migration that doesn't match what `dotnet ef` would generate from the real model, which breaks `dotnet ef database update` with a "pending model changes" error. Run the real tool instead:

```powershell
cd src/Innoventity.API
dotnet ef migrations add AddIndustryTaxonomyHierarchy --project . --startup-project .
```

This single command creates both the migration file and its `.Designer.cs` companion, and is expected to:
- `CreateTable` for `IndustrySuperSectors`, `IndustrySectors`, `IndustrySubsectors`
- `DropTable` for the old `InnovationIndustry` join table and `CreateTable` for `InnovationTargetSubsector` and `ActorIndustrySubsector`
- Add the `IsEnabled` column (default `1`) to the `Industries` table
- Add the four unique indexes from T014 (`IX_Industry_Name`, `IX_IndustrySuperSector_IndustryId_Name`, `IX_IndustrySector_SuperSectorId_Name`, `IX_IndustrySubsector_SectorId_Name`)
- Insert all 185 `HasData` rows from T015-T018 as literal `InsertData` calls

**Verification**: After running the command, `dotnet build` succeeds and `git status` shows the new migration + `.Designer.cs` pair alongside an updated `AppDbContextModelSnapshot.cs` (T022 — generated automatically by this same command, not a separate manual step).

---

### T022: Model snapshot update

**File**: `src/Innoventity.API/Infrastructure/Persistence/Migrations/AppDbContextModelSnapshot.cs` (modify — generated automatically)

**Requirements**: Keep the snapshot in sync with the compiled model

**Dependencies**: T021

`dotnet ef migrations add` (T021) regenerates this file automatically as part of the same command — there is no separate manual edit. This task exists in `tasks.md` only to flag that the generated snapshot diff must be reviewed and committed alongside the migration, not skipped.

**Verification**: `git diff` on `AppDbContextModelSnapshot.cs` shows the four new entity types and the updated `Innovations`/`Actors` relationships; `dotnet ef migrations list` shows no pending model changes after the command.

---

## Phase 3: User Story 1 - Idea Owner Targets Subsectors

### T023: Create/update Subsector-targeting red tests, including disabled-ID rejection

**File**: `tests/Innoventity.API.Tests/Integration/Features/Innovations/CreateInnovationTests.cs` (modify — replace entire file) and `tests/Innoventity.API.Tests/Integration/Features/Innovations/UpdateInnovationTests.cs` (modify — insert new tests)

**Requirements**: FR-002, FR-003; spec.md US1 Acceptance Scenario 2; FR-009 Edge Case (disabled-ID 400)

**Dependencies**: T012 (compiles against `TargetSubsectors`)

Following this codebase's existing convention (`CreateInnovationTests.SeedTestData` already builds its own isolated `Industry` fixtures rather than depending on production `HasData` seed rows, since the in-memory test database isn't `EnsureCreated()` before seeding), the fixture builds its own minimal 4-level taxonomy chain rather than relying on T015-T018's real seed data.

**Replace entire file** (`CreateInnovationTests.cs`):

```csharp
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
```

**Before** (`UpdateInnovationTests.cs`, line 351 — insertion point, nothing removed):

```csharp
    public void Dispose()
    {
        _client?.Dispose();
        _factory?.Dispose();
    }
}
```

**After**:

```csharp
    /// <summary>
    /// FR-009 Edge Case (reversed clarification): updating a draft with a disabled
    /// Subsector ID is rejected with 400, regardless of the picker UI's filtering.
    /// </summary>
    [Fact]
    public async Task UpdateInnovation_WithDisabledSubsectorId_Returns400()
    {
        using (var scope = _factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var sector = new IndustrySector("TEST-UPD-SC") { Name = "Test Sector", SuperSectorId = "TEST-UPD-SS" };
            var superSector = new IndustrySuperSector("TEST-UPD-SS") { Name = "Test SuperSector", IndustryId = "TEST-UPD-IND" };
            var industry = new Industry("TEST-UPD-IND") { Name = "Test Industry" };
            var disabledSubsector = new IndustrySubsector("TEST-UPD-DISABLED")
            {
                Name = "Disabled Leaf",
                SectorId = sector.Id,
                IsEnabled = false
            };
            context.AddRange(industry, superSector, sector, disabledSubsector);
            context.SaveChanges();
        }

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

    public void Dispose()
    {
        _client?.Dispose();
        _factory?.Dispose();
    }
}
```

**Verification**: `dotnet test --filter "CreateInnovationTests|UpdateInnovationTests"` fails (red) until T025 implements the Subsector targeting + 400 rejection; passes once implemented.

---

### T024: Submission zero-Subsector readiness test

**File**: `tests/Innoventity.API.Tests/Integration/Features/Innovations/SubmitInnovationTests.cs` (modify)

**Requirements**: FR-004; spec.md US1 Acceptance Scenario 3

**Dependencies**: T012

This file's existing `_incompleteInnovationId` fixture already has zero target associations (it never set `TargetIndustries`), so the existing completeness test already exercises "zero target Subsectors blocks publication" once `IsReadyForSubmission()` reads `TargetSubsectors` (T012) — no new test method is needed here; this task is satisfied by T012's domain change plus the already-existing `SubmitInnovation_IncompleteInnovation_Returns400` test (unchanged).

**Verification**: `dotnet test --filter SubmitInnovationTests` — the existing incomplete-innovation test continues to pass once T012/T026 land, now exercising the Subsector-based rule instead of the Industry-based one.

---

### T025: Replace create/update target IDs and validation with `Innovation.TargetSubsectors`, rejecting disabled IDs

**File**: `src/Innoventity.API/Features/Innovations/CreateInnovation.cs` and `src/Innoventity.API/Features/Innovations/UpdateInnovation.cs` (modify)

**Requirements**: `InnovationTargetUpdate` schema in contracts/industry-taxonomy.openapi.yaml (`400: Unknown or disabled Subsector ID`); FR-002, FR-003, FR-009

**Dependencies**: T012, T014

#### `CreateInnovation.cs`

**Before** (line 250, the request DTO field — highest line number, replaced first):

```csharp
    /// <summary>
    /// Target industry IDs (optional for drafts - Spec §US2 API Contract)
    /// </summary>
    public List<string>? TargetIndustryIds { get; init; }
```

**After**:

```csharp
    /// <summary>
    /// Target leaf Subsector IDs (optional for drafts - 007-industry-taxonomy FR-002).
    /// </summary>
    public List<string>? TargetSubsectorIds { get; init; }
```

**Before** (line 107, the target-association block — replaced second):

```csharp
            // Add target industries if provided
            if (request.TargetIndustryIds != null && request.TargetIndustryIds.Any())
            {
                var industries = await context.Industries
                    .Where(i => request.TargetIndustryIds.Contains(i.Id))
                    .ToListAsync();

                foreach (var industry in industries)
                {
                    innovation.TargetIndustries.Add(industry);
                }
            }
```

**After**:

```csharp
            // Add target Subsectors if provided (validated for existence/IsEnabled earlier)
            if (request.TargetSubsectorIds != null && request.TargetSubsectorIds.Any())
            {
                var subsectors = await context.Set<IndustrySubsector>()
                    .Where(s => request.TargetSubsectorIds.Contains(s.Id))
                    .ToListAsync();

                foreach (var subsector in subsectors)
                {
                    innovation.TargetSubsectors.Add(subsector);
                }
            }
```

**Before** (line 53, the actor-existence check — replaced third/last):

```csharp
            // Verify actor exists in database
            var actor = await context.Actors.FindAsync(actorId);
            if (actor == null)
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status401Unauthorized,
                    title: "Unauthorized",
                    detail: "Actor not found.");
            }

            // Parse ResearchCategory enum
```

**After**:

```csharp
            // Verify actor exists in database
            var actor = await context.Actors.FindAsync(actorId);
            if (actor == null)
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status401Unauthorized,
                    title: "Unauthorized",
                    detail: "Actor not found.");
            }

            // FR-009: reject unknown or disabled target Subsector IDs (400), independent
            // of whatever the picker UI displays (contracts/industry-taxonomy.openapi.yaml).
            if (request.TargetSubsectorIds != null && request.TargetSubsectorIds.Any())
            {
                var matchedSubsectors = await context.Set<IndustrySubsector>()
                    .Where(s => request.TargetSubsectorIds.Contains(s.Id))
                    .ToListAsync();

                if (matchedSubsectors.Count != request.TargetSubsectorIds.Distinct().Count())
                {
                    return Results.ValidationProblem(new Dictionary<string, string[]>
                    {
                        ["targetSubsectorIds"] = new[] { "One or more target Subsector IDs do not exist." }
                    });
                }

                if (matchedSubsectors.Any(s => !s.IsEnabled))
                {
                    return Results.ValidationProblem(new Dictionary<string, string[]>
                    {
                        ["targetSubsectorIds"] = new[] { "One or more target Subsector IDs are disabled." }
                    });
                }
            }

            // Parse ResearchCategory enum
```

#### `UpdateInnovation.cs`

**Before** (line 265, the request DTO field — replaced first):

```csharp
    /// <summary>
    /// Target industry IDs (optional - null = no change, empty list = clear all)
    /// </summary>
    public List<string>? TargetIndustryIds { get; init; }
```

**After**:

```csharp
    /// <summary>
    /// Target leaf Subsector IDs (optional - null = no change, empty list = clear all) (007-industry-taxonomy FR-002).
    /// </summary>
    public List<string>? TargetSubsectorIds { get; init; }
```

**Before** (line 115, the target-association block — replaced second):

```csharp
            // Update target industries if provided
            if (request.TargetIndustryIds != null)
            {
                // Clear existing and add new ones
                innovation.TargetIndustries.Clear();

                if (request.TargetIndustryIds.Any())
                {
                    var industries = await context.Industries
                        .Where(i => request.TargetIndustryIds.Contains(i.Id))
                        .ToListAsync();

                    foreach (var industry in industries)
                    {
                        innovation.TargetIndustries.Add(industry);
                    }
                }
            }
```

**After**:

```csharp
            // Update target Subsectors if provided (validated for existence/IsEnabled earlier)
            if (request.TargetSubsectorIds != null)
            {
                innovation.TargetSubsectors.Clear();

                if (request.TargetSubsectorIds.Any())
                {
                    var subsectors = await context.Set<IndustrySubsector>()
                        .Where(s => request.TargetSubsectorIds.Contains(s.Id))
                        .ToListAsync();

                    foreach (var subsector in subsectors)
                    {
                        innovation.TargetSubsectors.Add(subsector);
                    }
                }
            }
```

**Before** (line 37, the innovation lookup — replaced third/last):

```csharp
            // Query innovation from database
            var innovation = await context.Innovations
                .Include(i => i.TargetIndustries)
                .FirstOrDefaultAsync(i => i.Id == id);
```

**After**:

```csharp
            // FR-009: reject unknown or disabled target Subsector IDs (400), independent
            // of whatever the picker UI displays (contracts/industry-taxonomy.openapi.yaml).
            if (request.TargetSubsectorIds != null && request.TargetSubsectorIds.Any())
            {
                var matchedSubsectors = await context.Set<IndustrySubsector>()
                    .Where(s => request.TargetSubsectorIds.Contains(s.Id))
                    .ToListAsync();

                if (matchedSubsectors.Count != request.TargetSubsectorIds.Distinct().Count())
                {
                    return Results.ValidationProblem(new Dictionary<string, string[]>
                    {
                        ["targetSubsectorIds"] = new[] { "One or more target Subsector IDs do not exist." }
                    });
                }

                if (matchedSubsectors.Any(s => !s.IsEnabled))
                {
                    return Results.ValidationProblem(new Dictionary<string, string[]>
                    {
                        ["targetSubsectorIds"] = new[] { "One or more target Subsector IDs are disabled." }
                    });
                }
            }

            // Query innovation from database
            var innovation = await context.Innovations
                .Include(i => i.TargetSubsectors)
                .FirstOrDefaultAsync(i => i.Id == id);
```

**Verification**: `dotnet test --filter "CreateInnovationTests|UpdateInnovationTests"` — all tests from T023 pass (green).

---

### T026: Submission validation and leaf-readiness checks

**File**: `src/Innoventity.API/Features/Innovations/SubmitInnovation.cs` (modify)

**Requirements**: `data-model.md` Innovation.TargetSubsectors ("submission validation must read the association count, not parent nodes or display names"); FR-004

**Dependencies**: T012

**Before** (line 36):

```csharp
            // Query innovation from database
            var innovation = await context.Innovations
                .Include(i => i.TargetIndustries)
                .FirstOrDefaultAsync(i => i.Id == id);
```

**After**:

```csharp
            // Query innovation from database
            var innovation = await context.Innovations
                .Include(i => i.TargetSubsectors)
                .FirstOrDefaultAsync(i => i.Id == id);
```

**Before** (line 142):

```csharp
            // Rule 12: TargetIndustries count ≥ 1 (root-level association; logically Market, per FR-010/data-model.md)
            if (innovation.TargetIndustries == null || !innovation.TargetIndustries.Any())
            {
                validationErrors.Add("market.TargetIndustries",
                    new List<string> { "At least one target industry is required" });
            }
```

**After**:

```csharp
            // Rule 12: TargetSubsectors count ≥ 1 (root-level association; logically Market, per FR-004/data-model.md)
            if (innovation.TargetSubsectors == null || !innovation.TargetSubsectors.Any())
            {
                validationErrors.Add("market.TargetSubsectors",
                    new List<string> { "At least one target Subsector is required" });
            }
```

**Verification**: `dotnet test --filter SubmitInnovationTests`; T024's existing incomplete-innovation assertion passes against the Subsector-based rule.

---

### T027: Return leaf Subsector references instead of flat Industry references

**File**: `src/Innoventity.API/Features/Innovations/GetInnovation.cs` (modify)

**Requirements**: FR-002

**Dependencies**: T012

**Before** (line 24):

```csharp
            // T056: Validation for non-existent innovation ID
            var innovation = await context.Innovations
                .Include(i => i.Owner)
                .Include(i => i.TargetIndustries)
                .FirstOrDefaultAsync(i => i.Id == id);
```

**After**:

```csharp
            // T056: Validation for non-existent innovation ID
            var innovation = await context.Innovations
                .Include(i => i.Owner)
                .Include(i => i.TargetSubsectors)
                .FirstOrDefaultAsync(i => i.Id == id);
```

**Before** (line 83):

```csharp
                targetIndustries = innovation.TargetIndustries.Select(i => new
                {
                    industryId = i.Id,  // Renamed from IndustryId (R9.1)
                    name = i.Name
                }).ToList()
```

**After**:

```csharp
                targetSubsectors = innovation.TargetSubsectors.Select(s => new
                {
                    subsectorId = s.Id,
                    name = s.Name
                }).ToList()
```

**Verification**: `dotnet build`; `GET /innovations/{id}` response now exposes `targetSubsectors` instead of `targetIndustries`.

---

### T028: Add `createInnovation`/`updateInnovation` methods and target-Subsector types to the Angular service/model layer

**File**: `src/Innoventity.Client/src/app/core/models/innovation.model.ts` and `src/Innoventity.Client/src/app/core/services/innovations.service.ts` (modify)

**Requirements**: FR-002; `InnovationTargetUpdate` schema in contracts/industry-taxonomy.openapi.yaml

**Dependencies**: T025, T027

#### `innovation.model.ts`

**Before** (line 17):

```typescript
export interface IndustryRef {
  industryId: string;
  name: string;
}
```

**After**:

```typescript
export interface SubsectorRef {
  subsectorId: string;
  name: string;
}
```

**Before** (line 59, `InnovationDetail` — replaces the `targetIndustries` field):

```typescript
export interface InnovationDetail {
  id: string;
  ideaToken: string;
  ownerId: string;
  owner: OwnerDetail | null;
  ideaSummary: IdeaSummarySection;
  product: ProductSection;
  market: MarketSection;
  collaborationRequirement: CollaborationRequirementSection;
  status: string;
  createdAt: string;
  submittedAt: string | null;
  targetIndustries: IndustryRef[];
}
```

**After**:

```typescript
export interface InnovationDetail {
  id: string;
  ideaToken: string;
  ownerId: string;
  owner: OwnerDetail | null;
  ideaSummary: IdeaSummarySection;
  product: ProductSection;
  market: MarketSection;
  collaborationRequirement: CollaborationRequirementSection;
  status: string;
  createdAt: string;
  submittedAt: string | null;
  targetSubsectors: SubsectorRef[];
}

export interface CreateInnovationRequest {
  title: string;
  productType: string;
  researchCategory: string;
  researchBackground: string;
  hasIPR: boolean;
  hasRightToUse: boolean;
  productDescription?: string;
  technologyDescription?: string;
  productAdvantages?: string;
  developmentPhase?: string;
  developmentProcess?: string;
  targetBeneficiaries?: string;
  relevantMarketSize?: number;
  potentialMarketSize?: number;
  targetMarket?: string;
  targetCustomerBase?: string;
  targetCustomerType?: string;
  productKeywords?: string;
  advantageKeywords?: string;
  targetSubsectorIds?: string[];
  partnersNeeded?: string[];
}

export interface CreateInnovationResponse {
  innovationId: string;
  ideaToken: string;
  status: string;
  createdAt: string;
  ownerId: string;
}

export interface UpdateInnovationRequest {
  title?: string;
  productType?: string;
  researchCategory?: string;
  researchBackground?: string;
  hasIPR?: boolean;
  productDescription?: string;
  technologyDescription?: string;
  productAdvantages?: string;
  developmentPhase?: string;
  developmentProcess?: string;
  targetMarket?: string;
  targetCustomerBase?: string;
  targetBeneficiaries?: string;
  targetCustomerType?: string;
  relevantMarketSize?: number;
  potentialMarketSize?: number;
  productKeywords?: string;
  advantageKeywords?: string;
  targetSubsectorIds?: string[];
  partnersNeeded?: string[];
}

export interface UpdateInnovationResponse {
  innovationId: string;
  title: string;
  productType: string;
  researchCategory: string;
  status: string;
  modifiedAt: string;
  ownerId: string;
}
```

**Before** (line 74, `InnovationListItem` — replaces the `targetIndustries` field):

```typescript
export interface InnovationListItem {
  innovationId: string;
  ideaSummary: IdeaSummaryListItem;
  status: string;
  submittedAt: string | null;
  owner: OwnerListItem;
  targetIndustries: string[];
  partnersNeeded: string[];
}
```

**After**:

```typescript
export interface InnovationListItem {
  innovationId: string;
  ideaSummary: IdeaSummaryListItem;
  status: string;
  submittedAt: string | null;
  owner: OwnerListItem;
  targetSubsectors: string[];
  partnersNeeded: string[];
}
```

#### `innovations.service.ts`

**Before** (line 20, the constructor — insertion point, nothing removed):

```typescript
  constructor(private http: HttpClient) {}
```

**After**:

```typescript
  constructor(private http: HttpClient) {}

  async createInnovation(request: CreateInnovationRequest): Promise<Result<CreateInnovationResponse>> {
    try {
      const response = await firstValueFrom(
        this.http.post<CreateInnovationResponse>(`${environment.apiBaseUrl}/innovations`, request)
      );
      return { success: true, data: response };
    } catch (error) {
      let errorMessage = 'Failed to create innovation.';
      if (error instanceof HttpErrorResponse) {
        if (error.status === 400) {
          errorMessage = this.extractValidationMessage(error) ?? 'One or more fields are invalid.';
        } else if (error.status === 401) {
          errorMessage = 'Please log in to create an innovation.';
        } else if (error.status === 403) {
          errorMessage = 'Only Idea Generator actors can create innovations.';
        }
      }
      return { success: false, error: errorMessage };
    }
  }

  async updateInnovation(id: string, request: UpdateInnovationRequest): Promise<Result<UpdateInnovationResponse>> {
    try {
      const response = await firstValueFrom(
        this.http.put<UpdateInnovationResponse>(`${environment.apiBaseUrl}/innovations/${id}`, request)
      );
      return { success: true, data: response };
    } catch (error) {
      let errorMessage = 'Failed to update innovation.';
      if (error instanceof HttpErrorResponse) {
        if (error.status === 400) {
          errorMessage = this.extractValidationMessage(error) ?? 'One or more fields are invalid.';
        } else if (error.status === 401) {
          errorMessage = 'Please log in to update this innovation.';
        } else if (error.status === 403) {
          errorMessage = 'Only the innovation owner can update this innovation.';
        } else if (error.status === 409) {
          errorMessage = 'Only draft innovations can be edited.';
        }
      }
      return { success: false, error: errorMessage };
    }
  }

  private extractValidationMessage(error: HttpErrorResponse): string | null {
    const errors = error.error?.errors as Record<string, string[]> | undefined;
    if (!errors) return null;
    const firstKey = Object.keys(errors)[0];
    return firstKey ? errors[firstKey][0] : null;
  }
```

**Before** (line 4, the import statement — replaced last since this is the lowest line number):

```typescript
import { InnovationDetail, InnovationListResponse } from '../models/innovation.model';
```

**After**:

```typescript
import {
  InnovationDetail,
  InnovationListResponse,
  CreateInnovationRequest,
  CreateInnovationResponse,
  UpdateInnovationRequest,
  UpdateInnovationResponse
} from '../models/innovation.model';
```

**Verification**: `npm test` (Jest) compiles; `ng build` type-checks the updated models.

---

### T029: `IndustriesService` and the reusable `industry-subsector-picker` component (FR-011)

**File**: `src/Innoventity.Client/src/app/core/services/industries.service.ts`, `src/Innoventity.Client/src/app/features/innovations/industry-subsector-picker/industry-subsector-picker.component.ts`, `.html`, `.scss` (all new)

**Requirements**: FR-011; `GET /industries` schema in contracts/industry-taxonomy.openapi.yaml

**Dependencies**: T034 (the nested-tree `/industries` response this calls)

```typescript
// src/Innoventity.Client/src/app/core/services/industries.service.ts
import { Injectable, signal } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../../environments/environment';

export interface IndustrySubsectorNode {
  id: string;
  name: string;
}

export interface IndustrySectorNode {
  id: string;
  name: string;
  subsectors: IndustrySubsectorNode[];
}

export interface IndustrySuperSectorNode {
  id: string;
  name: string;
  sectors: IndustrySectorNode[];
}

export interface IndustryNode {
  id: string;
  name: string;
  superSectors: IndustrySuperSectorNode[];
}

export interface SubsectorLeaf {
  subsector: IndustrySubsectorNode;
  path: string;
}

@Injectable({ providedIn: 'root' })
export class IndustriesService {
  private treeSignal = signal<IndustryNode[]>([]);
  private loadedSignal = signal(false);

  tree = this.treeSignal.asReadonly();

  constructor(private http: HttpClient) {}

  /**
   * Fetches the full taxonomy tree once and caches it for the session — the picker's
   * live search (FR-011) runs client-side over this cached tree rather than issuing
   * a request per keystroke.
   */
  async loadTree(): Promise<IndustryNode[]> {
    if (this.loadedSignal()) {
      return this.treeSignal();
    }

    const tree = await firstValueFrom(
      this.http.get<IndustryNode[]>(`${environment.apiBaseUrl}/industries`)
    );
    this.treeSignal.set(tree);
    this.loadedSignal.set(true);
    return tree;
  }

  /** Flattens the tree into every leaf Subsector with its full ancestor path, for search. */
  flattenLeaves(tree: IndustryNode[]): SubsectorLeaf[] {
    const leaves: SubsectorLeaf[] = [];
    for (const industry of tree) {
      for (const superSector of industry.superSectors) {
        for (const sector of superSector.sectors) {
          for (const subsector of sector.subsectors) {
            leaves.push({
              subsector,
              path: `${industry.name} > ${superSector.name} > ${sector.name} > ${subsector.name}`
            });
          }
        }
      }
    }
    return leaves;
  }
}
```

```typescript
// src/Innoventity.Client/src/app/features/innovations/industry-subsector-picker/industry-subsector-picker.component.ts
import { Component, EventEmitter, Input, OnInit, Output, computed, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatExpansionModule } from '@angular/material/expansion';
import { MatChipsModule } from '@angular/material/chips';
import { MatIconModule } from '@angular/material/icon';
import { MatButtonModule } from '@angular/material/button';
import { IndustriesService, IndustryNode } from '../../../core/services/industries.service';

/**
 * Guided Subsector-selection picker (FR-011): supports both hierarchical drill-down
 * (Industry -> Supersector -> Sector -> Subsector) and a live client-side name search
 * across every leaf Subsector; either path resolves to a leaf-level selection.
 * Reused by the innovation create/edit form (T030), the discovery filter (T036),
 * and the actor affiliation profile (T039).
 */
@Component({
  selector: 'app-industry-subsector-picker',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    MatFormFieldModule,
    MatInputModule,
    MatExpansionModule,
    MatChipsModule,
    MatIconModule,
    MatButtonModule
  ],
  templateUrl: './industry-subsector-picker.component.html',
  styleUrl: './industry-subsector-picker.component.scss'
})
export class IndustrySubsectorPickerComponent implements OnInit {
  @Input() selectedIds: string[] = [];
  @Output() selectionChange = new EventEmitter<string[]>();

  tree = signal<IndustryNode[]>([]);
  searchTerm = signal('');
  loading = signal(true);

  filteredLeaves = computed(() => {
    const term = this.searchTerm().trim().toLowerCase();
    if (!term) {
      return [];
    }
    return this.industriesService
      .flattenLeaves(this.tree())
      .filter(leaf => leaf.subsector.name.toLowerCase().includes(term))
      .slice(0, 20);
  });

  constructor(private industriesService: IndustriesService) {}

  async ngOnInit(): Promise<void> {
    this.tree.set(await this.industriesService.loadTree());
    this.loading.set(false);
  }

  isSelected(subsectorId: string): boolean {
    return this.selectedIds.includes(subsectorId);
  }

  toggleSelection(subsectorId: string): void {
    const next = this.isSelected(subsectorId)
      ? this.selectedIds.filter(id => id !== subsectorId)
      : [...this.selectedIds, subsectorId];
    this.selectedIds = next;
    this.selectionChange.emit(next);
  }

  removeSelection(subsectorId: string): void {
    const next = this.selectedIds.filter(id => id !== subsectorId);
    this.selectedIds = next;
    this.selectionChange.emit(next);
  }

  onSearchInput(value: string): void {
    this.searchTerm.set(value);
  }

  selectedName(subsectorId: string): string {
    const leaf = this.industriesService.flattenLeaves(this.tree()).find(l => l.subsector.id === subsectorId);
    return leaf ? leaf.subsector.name : subsectorId;
  }
}
```

```html
<!-- src/Innoventity.Client/src/app/features/innovations/industry-subsector-picker/industry-subsector-picker.component.html -->
<div class="picker-container">
  <mat-form-field appearance="outline" class="search-field">
    <mat-label>Search Subsectors by name</mat-label>
    <input matInput [value]="searchTerm()" (input)="onSearchInput($any($event.target).value)" placeholder="e.g. Software">
    <mat-icon matSuffix>search</mat-icon>
  </mat-form-field>

  @if (selectedIds.length > 0) {
    <mat-chip-set class="selected-chips">
      @for (id of selectedIds; track id) {
        <mat-chip (removed)="removeSelection(id)">
          {{ selectedName(id) }}
          <button matChipRemove><mat-icon>cancel</mat-icon></button>
        </mat-chip>
      }
    </mat-chip-set>
  }

  @if (loading()) {
    <p>Loading industry taxonomy...</p>
  } @else if (searchTerm().trim().length > 0) {
    <div class="search-results">
      @for (leaf of filteredLeaves(); track leaf.subsector.id) {
        <button mat-stroked-button class="result-row" (click)="toggleSelection(leaf.subsector.id)">
          <mat-icon>{{ isSelected(leaf.subsector.id) ? 'check_box' : 'check_box_outline_blank' }}</mat-icon>
          <span class="result-name">{{ leaf.subsector.name }}</span>
          <span class="result-path">{{ leaf.path }}</span>
        </button>
      }
      @if (filteredLeaves().length === 0) {
        <p class="no-results">No matching Subsectors.</p>
      }
    </div>
  } @else {
    <div class="drill-down">
      @for (industry of tree(); track industry.id) {
        <mat-expansion-panel>
          <mat-expansion-panel-header>{{ industry.name }}</mat-expansion-panel-header>
          @for (superSector of industry.superSectors; track superSector.id) {
            <mat-expansion-panel>
              <mat-expansion-panel-header>{{ superSector.name }}</mat-expansion-panel-header>
              @for (sector of superSector.sectors; track sector.id) {
                <mat-expansion-panel>
                  <mat-expansion-panel-header>{{ sector.name }}</mat-expansion-panel-header>
                  <div class="subsector-list">
                    @for (subsector of sector.subsectors; track subsector.id) {
                      <button mat-stroked-button class="subsector-row" (click)="toggleSelection(subsector.id)">
                        <mat-icon>{{ isSelected(subsector.id) ? 'check_box' : 'check_box_outline_blank' }}</mat-icon>
                        {{ subsector.name }}
                      </button>
                    }
                  </div>
                </mat-expansion-panel>
              }
            </mat-expansion-panel>
          }
        </mat-expansion-panel>
      }
    </div>
  }
</div>
```

```scss
/* src/Innoventity.Client/src/app/features/innovations/industry-subsector-picker/industry-subsector-picker.component.scss */
.picker-container {
  display: flex;
  flex-direction: column;
  gap: 1rem;
}

.search-field {
  width: 100%;
}

.selected-chips {
  margin-bottom: 0.5rem;
}

.search-results,
.drill-down {
  max-height: 320px;
  overflow-y: auto;
  border: 1px solid rgba(0, 0, 0, 0.12);
  border-radius: 4px;
  padding: 0.5rem;
}

.result-row,
.subsector-row {
  display: flex;
  align-items: center;
  gap: 0.5rem;
  width: 100%;
  justify-content: flex-start;
  text-align: left;
  margin-bottom: 0.25rem;
}

.result-path {
  margin-left: auto;
  font-size: 0.75rem;
  color: rgba(0, 0, 0, 0.6);
}

.subsector-list {
  display: flex;
  flex-direction: column;
  gap: 0.25rem;
  padding-left: 1rem;
}

.no-results {
  color: rgba(0, 0, 0, 0.6);
  font-style: italic;
}
```

**Verification**: `npm test`; manually confirm the quickstart.md step 6 flow (drill-down and search both resolve to a leaf selection).

---

### T030: Innovation create/edit form hosting the picker

**File**: `src/Innoventity.Client/src/app/features/innovations/innovation-form/innovation-form.component.ts`, `.html`, `.scss` (all new), and `src/Innoventity.Client/src/app/app.routes.ts` (modify)

**Requirements**: spec.md US1; SC-001

**Dependencies**: T028, T029

```typescript
// src/Innoventity.Client/src/app/features/innovations/innovation-form/innovation-form.component.ts
import { Component, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { ActivatedRoute, Router } from '@angular/router';
import { FormsModule } from '@angular/forms';
import { MatCardModule } from '@angular/material/card';
import { MatFormFieldModule } from '@angular/material/form-field';
import { MatInputModule } from '@angular/material/input';
import { MatSelectModule } from '@angular/material/select';
import { MatCheckboxModule } from '@angular/material/checkbox';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { IndustrySubsectorPickerComponent } from '../industry-subsector-picker/industry-subsector-picker.component';
import { InnovationsService } from '../../../core/services/innovations.service';

/**
 * Minimal innovation create/edit form (no such form existed in the client before
 * this feature) hosting the guided Subsector picker (FR-011, T029) for target-Subsector
 * selection on creation (spec.md US1) and on subsequent edits of a Draft innovation.
 */
@Component({
  selector: 'app-innovation-form',
  standalone: true,
  imports: [
    CommonModule,
    FormsModule,
    MatCardModule,
    MatFormFieldModule,
    MatInputModule,
    MatSelectModule,
    MatCheckboxModule,
    MatButtonModule,
    MatProgressSpinnerModule,
    IndustrySubsectorPickerComponent
  ],
  templateUrl: './innovation-form.component.html',
  styleUrl: './innovation-form.component.scss'
})
export class InnovationFormComponent implements OnInit {
  innovationId: string | null = null;
  loading = signal(false);
  saving = signal(false);
  error = signal<string | null>(null);

  title = '';
  productType = '';
  researchCategory = 'Engineering';
  researchBackground = '';
  hasIPR = false;
  hasRightToUse = false;
  productDescription = '';
  technologyDescription = '';
  targetBeneficiaries = '';
  targetMarket = '';
  targetCustomerType = 'B2B';
  relevantMarketSize: number | null = null;
  potentialMarketSize: number | null = null;
  targetSubsectorIds: string[] = [];

  readonly researchCategories = ['Management', 'Engineering', 'NaturalScience'];
  readonly customerTypes = ['B2B', 'B2C', 'B2G'];

  constructor(
    private route: ActivatedRoute,
    private router: Router,
    private innovationsService: InnovationsService
  ) {}

  async ngOnInit(): Promise<void> {
    this.innovationId = this.route.snapshot.paramMap.get('id');
    if (!this.innovationId) {
      return;
    }

    this.loading.set(true);
    const result = await this.innovationsService.getInnovationById(this.innovationId);
    if (result.success && result.data) {
      const innovation = result.data;
      this.title = innovation.ideaSummary.title;
      this.productType = innovation.ideaSummary.productType;
      this.researchCategory = innovation.ideaSummary.researchCategory;
      this.researchBackground = innovation.ideaSummary.researchBackground;
      this.productDescription = innovation.product.productDescription;
      this.technologyDescription = innovation.product.technologyDescription;
      this.targetBeneficiaries = innovation.product.targetBeneficiaries;
      this.targetMarket = innovation.market.targetMarket;
      this.targetCustomerType = innovation.market.targetCustomerType;
      this.relevantMarketSize = innovation.market.relevantMarketSize;
      this.potentialMarketSize = innovation.market.potentialMarketSize;
      this.targetSubsectorIds = innovation.targetSubsectors.map(s => s.subsectorId);
    } else {
      this.error.set(result.error ?? 'Failed to load innovation.');
    }
    this.loading.set(false);
  }

  onSubsectorSelectionChange(ids: string[]): void {
    this.targetSubsectorIds = ids;
  }

  async save(): Promise<void> {
    this.saving.set(true);
    this.error.set(null);

    if (this.innovationId) {
      const result = await this.innovationsService.updateInnovation(this.innovationId, {
        title: this.title,
        productType: this.productType,
        researchCategory: this.researchCategory,
        researchBackground: this.researchBackground,
        productDescription: this.productDescription,
        technologyDescription: this.technologyDescription,
        targetBeneficiaries: this.targetBeneficiaries,
        targetMarket: this.targetMarket,
        targetCustomerType: this.targetCustomerType,
        relevantMarketSize: this.relevantMarketSize ?? undefined,
        potentialMarketSize: this.potentialMarketSize ?? undefined,
        targetSubsectorIds: this.targetSubsectorIds
      });

      this.saving.set(false);
      if (result.success) {
        this.router.navigate(['/innovations', this.innovationId]);
      } else {
        this.error.set(result.error ?? 'Failed to save changes.');
      }
      return;
    }

    const result = await this.innovationsService.createInnovation({
      title: this.title,
      productType: this.productType,
      researchCategory: this.researchCategory,
      researchBackground: this.researchBackground,
      hasIPR: this.hasIPR,
      hasRightToUse: this.hasRightToUse,
      productDescription: this.productDescription,
      technologyDescription: this.technologyDescription,
      targetBeneficiaries: this.targetBeneficiaries,
      targetMarket: this.targetMarket,
      targetCustomerType: this.targetCustomerType,
      relevantMarketSize: this.relevantMarketSize ?? undefined,
      potentialMarketSize: this.potentialMarketSize ?? undefined,
      targetSubsectorIds: this.targetSubsectorIds
    });

    this.saving.set(false);
    if (result.success && result.data) {
      this.router.navigate(['/innovations', result.data.innovationId]);
    } else {
      this.error.set(result.error ?? 'Failed to create innovation.');
    }
  }

  cancel(): void {
    this.router.navigate(['/innovations']);
  }
}
```

```html
<!-- src/Innoventity.Client/src/app/features/innovations/innovation-form/innovation-form.component.html -->
<div class="innovation-form-container">
  <mat-card>
    <mat-card-header>
      <mat-card-title>{{ innovationId ? 'Edit Innovation' : 'New Innovation' }}</mat-card-title>
    </mat-card-header>

    <mat-card-content>
      @if (loading()) {
        <mat-spinner diameter="40"></mat-spinner>
      } @else {
        @if (error()) {
          <p class="error-message">{{ error() }}</p>
        }

        <mat-form-field appearance="outline" class="full-width">
          <mat-label>Title</mat-label>
          <input matInput [(ngModel)]="title" name="title" required>
        </mat-form-field>

        <mat-form-field appearance="outline" class="full-width">
          <mat-label>Product Type</mat-label>
          <input matInput [(ngModel)]="productType" name="productType" required>
        </mat-form-field>

        <mat-form-field appearance="outline" class="full-width">
          <mat-label>Research Category</mat-label>
          <mat-select [(ngModel)]="researchCategory" name="researchCategory" required>
            @for (category of researchCategories; track category) {
              <mat-option [value]="category">{{ category }}</mat-option>
            }
          </mat-select>
        </mat-form-field>

        <mat-form-field appearance="outline" class="full-width">
          <mat-label>Research Background</mat-label>
          <textarea matInput [(ngModel)]="researchBackground" name="researchBackground" rows="4" required></textarea>
        </mat-form-field>

        @if (!innovationId) {
          <mat-checkbox [(ngModel)]="hasIPR" name="hasIPR">Has intellectual property rights</mat-checkbox>
          <mat-checkbox [(ngModel)]="hasRightToUse" name="hasRightToUse">Has the right to use this technology</mat-checkbox>
        }

        <mat-form-field appearance="outline" class="full-width">
          <mat-label>Product Description</mat-label>
          <textarea matInput [(ngModel)]="productDescription" name="productDescription" rows="3"></textarea>
        </mat-form-field>

        <mat-form-field appearance="outline" class="full-width">
          <mat-label>Technology Description</mat-label>
          <textarea matInput [(ngModel)]="technologyDescription" name="technologyDescription" rows="3"></textarea>
        </mat-form-field>

        <mat-form-field appearance="outline" class="full-width">
          <mat-label>Target Beneficiaries</mat-label>
          <input matInput [(ngModel)]="targetBeneficiaries" name="targetBeneficiaries">
        </mat-form-field>

        <mat-form-field appearance="outline" class="full-width">
          <mat-label>Target Market</mat-label>
          <input matInput [(ngModel)]="targetMarket" name="targetMarket">
        </mat-form-field>

        <mat-form-field appearance="outline" class="full-width">
          <mat-label>Target Customer Type</mat-label>
          <mat-select [(ngModel)]="targetCustomerType" name="targetCustomerType">
            @for (type of customerTypes; track type) {
              <mat-option [value]="type">{{ type }}</mat-option>
            }
          </mat-select>
        </mat-form-field>

        <mat-form-field appearance="outline" class="full-width">
          <mat-label>Relevant Market Size (USD)</mat-label>
          <input matInput type="number" [(ngModel)]="relevantMarketSize" name="relevantMarketSize">
        </mat-form-field>

        <mat-form-field appearance="outline" class="full-width">
          <mat-label>Potential Market Size (USD)</mat-label>
          <input matInput type="number" [(ngModel)]="potentialMarketSize" name="potentialMarketSize">
        </mat-form-field>

        <h3>Target Industries</h3>
        <app-industry-subsector-picker
          [selectedIds]="targetSubsectorIds"
          (selectionChange)="onSubsectorSelectionChange($event)">
        </app-industry-subsector-picker>
      }
    </mat-card-content>

    <mat-card-actions>
      <button mat-raised-button color="primary" [disabled]="saving()" (click)="save()">
        {{ saving() ? 'Saving...' : 'Save' }}
      </button>
      <button mat-button [disabled]="saving()" (click)="cancel()">Cancel</button>
    </mat-card-actions>
  </mat-card>
</div>
```

```scss
/* src/Innoventity.Client/src/app/features/innovations/innovation-form/innovation-form.component.scss */
.innovation-form-container {
  max-width: 720px;
  margin: 0 auto;
  padding: 1rem;
}

.full-width {
  width: 100%;
  margin-bottom: 0.5rem;
}

.error-message {
  color: #b00020;
  margin-bottom: 1rem;
}

mat-checkbox {
  display: block;
  margin-bottom: 0.5rem;
}
```

**Before** (`app.routes.ts`, line 13 — the `:id` route must not swallow `/innovations/new`, so the new routes are inserted before it):

```typescript
  // Innovation routes (protected with AuthGuard)
  {
    path: 'innovations',
    loadComponent: () => import('./features/innovations/innovations-list/innovations-list.component').then(m => m.InnovationsListComponent),
    canActivate: [AuthGuard]
  },
  {
    path: 'innovations/:id',
    loadComponent: () => import('./features/innovations/innovation-detail/innovation-detail.component').then(m => m.InnovationDetailComponent),
    canActivate: [AuthGuard]
  },
```

**After**:

```typescript
  // Innovation routes (protected with AuthGuard)
  {
    path: 'innovations',
    loadComponent: () => import('./features/innovations/innovations-list/innovations-list.component').then(m => m.InnovationsListComponent),
    canActivate: [AuthGuard]
  },
  {
    path: 'innovations/new',
    loadComponent: () => import('./features/innovations/innovation-form/innovation-form.component').then(m => m.InnovationFormComponent),
    canActivate: [AuthGuard]
  },
  {
    path: 'innovations/:id/edit',
    loadComponent: () => import('./features/innovations/innovation-form/innovation-form.component').then(m => m.InnovationFormComponent),
    canActivate: [AuthGuard]
  },
  {
    path: 'innovations/:id',
    loadComponent: () => import('./features/innovations/innovation-detail/innovation-detail.component').then(m => m.InnovationDetailComponent),
    canActivate: [AuthGuard]
  },
```

**Verification**: `npm test`; navigate to `/innovations/new`, select Subsectors via both drill-down and search, save, and confirm redirect to the new innovation's detail page. This closes finding C2 from `/speckit-analyze`.

---

## Phase 4: User Story 2 - Actor Filters by Taxonomy Node

### T031: List-filter red tests for descendant branch, exact leaf, and empty-results

**File**: `tests/Innoventity.API.Tests/Integration/Features/Innovations/ListInnovationsTests.cs` (modify — replace entire file; the flat `Industry`/`TargetIndustries` fixture is replaced throughout)

**Requirements**: FR-005; SC-002; spec.md US2 Acceptance Scenario 3 (empty-results state)

**Dependencies**: T012

**Replace entire file**:

```csharp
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

    public void Dispose()
    {
        _client?.Dispose();
        _factory?.Dispose();
    }
}
```

**Verification**: `dotnet test --filter ListInnovationsTests` fails (red) until T033 exists; passes once implemented. T040 (Phase 6) adds further matching-specific tests to this same file.

---

### T032: Taxonomy-tree contract tests

**File**: `tests/Innoventity.API.Tests/Integration/Features/Industries/GetIndustriesTests.cs` (same file as T004)

**Requirements**: `GET /industries` schema in contracts/industry-taxonomy.openapi.yaml

**Dependencies**: T004

Already satisfied by T004's `GetIndustries_Returns_Nested_Tree_With_All_Levels` test, which asserts the full nested `Industry -> IndustrySuperSector -> IndustrySector -> IndustrySubsector` shape against the `/industries` response.

**Verification**: Covered by T004's verification step — no additional content.

---

### T033: Replace `industryId` filtering with `taxonomyNodeId` descendant resolution

**File**: `src/Innoventity.API/Features/Innovations/ListInnovations.cs` (modify — replace entire file)

**Requirements**: FR-005; SC-002; `taxonomyNodeId` query parameter in contracts/industry-taxonomy.openapi.yaml

**Dependencies**: T012, T014

**Replace entire file**:

```csharp
using Innoventity.API.Domain.Entities;
using Innoventity.API.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Innoventity.API.Features.Innovations;

/// <summary>
/// GET /innovations - List published innovations with filtering (Phase 0.6: US4; extended by 007-industry-taxonomy FR-005)
/// Spec: §US4, §R3.3 (research category), FR-005 (taxonomy-node descendant filtering)
/// </summary>
public static class ListInnovations
{
    public static void MapListInnovations(this WebApplication app)
    {
        app.MapGet("/innovations", async (
            AppDbContext context,
            [FromQuery] string? taxonomyNodeId,
            [FromQuery] string? researchCategory,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20) =>
        {
            var query = context.Innovations
                .Include(i => i.Owner)
                .Include(i => i.TargetSubsectors)
                .Where(i => i.Status == InnovationStatus.Published)
                .AsQueryable();

            // FR-005: filtering by any hierarchy level resolves to the exact set of
            // descendant leaf Subsector IDs; an unrecognized node yields an empty
            // set, which produces the empty-results state (spec.md US2 Scenario 3)
            // rather than an error.
            if (!string.IsNullOrWhiteSpace(taxonomyNodeId))
            {
                var descendantSubsectorIds = await ResolveDescendantSubsectorIdsAsync(taxonomyNodeId, context);
                query = query.Where(i => i.TargetSubsectors.Any(ts => descendantSubsectorIds.Contains(ts.Id)));
            }

            if (!string.IsNullOrWhiteSpace(researchCategory))
            {
                if (Enum.TryParse<ResearchCategory>(researchCategory, ignoreCase: true, out var category))
                {
                    query = query.Where(i => i.IdeaSummary.ResearchCategory == category);
                }
            }

            var totalCount = await query.CountAsync();

            var skip = (page - 1) * pageSize;
            var innovations = await query
                .OrderByDescending(i => i.SubmittedAt)
                .Skip(skip)
                .Take(pageSize)
                .ToListAsync();

            var items = innovations.Select(i => new
            {
                innovationId = i.Id,
                ideaSummary = new
                {
                    title = i.IdeaSummary.Title,
                    productType = i.IdeaSummary.ProductType,
                    researchCategory = i.IdeaSummary.ResearchCategory.ToString()
                },
                status = i.Status.ToString(),
                submittedAt = i.SubmittedAt,
                owner = new
                {
                    actorId = i.OwnerId,
                    firstName = i.Owner?.FirstName,
                    lastName = i.Owner?.LastName,
                    displayName = $"{i.Owner?.FirstName} {i.Owner?.LastName}".Trim()
                },
                targetSubsectors = i.TargetSubsectors.Select(s => s.Name).ToList(),
                partnersNeeded = (i.CollaborationRequirement.PartnersNeeded ?? string.Empty)
                    .Split(',', StringSplitOptions.RemoveEmptyEntries)
                    .ToList()
            }).ToList();

            return Results.Ok(new { items, totalCount, page, pageSize });
        })
        .RequireAuthorization()
        .WithName("ListInnovations")
        .WithTags("Innovations")
        .WithOpenApi()
        .Produces<ListInnovationsResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized);
    }

    /// <summary>
    /// Resolves a taxonomyNodeId at any hierarchy level to the set of leaf Subsector
    /// IDs beneath it (or itself, if it already is a leaf). Checks the leaf level
    /// first since it's the most common filter and avoids three unnecessary queries.
    /// </summary>
    private static async Task<HashSet<string>> ResolveDescendantSubsectorIdsAsync(string taxonomyNodeId, AppDbContext context)
    {
        if (await context.Set<IndustrySubsector>().AnyAsync(s => s.Id == taxonomyNodeId))
        {
            return new HashSet<string> { taxonomyNodeId };
        }

        var sectorMatch = await context.Set<IndustrySector>()
            .Include(s => s.Subsectors)
            .FirstOrDefaultAsync(s => s.Id == taxonomyNodeId);
        if (sectorMatch != null)
        {
            return sectorMatch.Subsectors.Select(s => s.Id).ToHashSet();
        }

        var superSectorMatch = await context.Set<IndustrySuperSector>()
            .Include(ss => ss.Sectors)
                .ThenInclude(s => s.Subsectors)
            .FirstOrDefaultAsync(ss => ss.Id == taxonomyNodeId);
        if (superSectorMatch != null)
        {
            return superSectorMatch.Sectors.SelectMany(s => s.Subsectors).Select(s => s.Id).ToHashSet();
        }

        var industryMatch = await context.Set<Industry>()
            .Include(i => i.SuperSectors)
                .ThenInclude(ss => ss.Sectors)
                    .ThenInclude(s => s.Subsectors)
            .FirstOrDefaultAsync(i => i.Id == taxonomyNodeId);
        if (industryMatch != null)
        {
            return industryMatch.SuperSectors
                .SelectMany(ss => ss.Sectors)
                .SelectMany(s => s.Subsectors)
                .Select(s => s.Id)
                .ToHashSet();
        }

        // Unknown node: empty set produces the empty-results state, not an error.
        return new HashSet<string>();
    }
}

/// <summary>
/// Response DTO for listing innovations (Spec §US4 API Contract)
/// </summary>
public record ListInnovationsResponse
{
    public required List<InnovationListItem> Items { get; init; }
    public required int TotalCount { get; init; }
    public required int Page { get; init; }
    public required int PageSize { get; init; }
}

/// <summary>
/// Innovation list item DTO (Spec §US4 API Contract, extended by FR-002)
/// </summary>
public record InnovationListItem
{
    public required Guid InnovationId { get; init; }
    public required string Title { get; init; }
    public required string ProductType { get; init; }
    public required string ResearchCategory { get; init; }
    public required string Status { get; init; }
    public required DateTimeOffset? SubmittedAt { get; init; }
    public required OwnerInfo Owner { get; init; }
    public required List<string> TargetSubsectors { get; init; }
    public required List<string> PartnersNeeded { get; init; }
}

/// <summary>
/// Owner information DTO
/// </summary>
public record OwnerInfo
{
    public required Guid ActorId { get; init; }
    public required string FirstName { get; init; }
    public required string LastName { get; init; }
    public required string DisplayName { get; init; }
}
```

**Verification**: `dotnet test --filter ListInnovationsTests` — all tests from T031 pass (green).

---

### T034: Replace the flat `/industries` response with nested taxonomy data (filters out disabled nodes)

**File**: `src/Innoventity.API/Features/Industries/GetIndustries.cs` (modify — replace entire file)

**Requirements**: `Industry`/`IndustrySuperSector`/`IndustrySector`/`IndustrySubsector` schemas in contracts/industry-taxonomy.openapi.yaml; FR-011 (the picker's sole data source)

**Dependencies**: T008-T011

**Replace entire file**:

```csharp
using Innoventity.API.Domain.Entities;
using Innoventity.API.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Innoventity.API.Features.Industries;

/// <summary>
/// GET /industries endpoint - returns the nested 4-level taxonomy tree (007-industry-taxonomy FR-005, FR-011).
/// No authentication required (public reference data). Disabled nodes at any level
/// are excluded, since this endpoint is the sole data source for the FR-011 picker —
/// existing references display their names directly from the owning Innovation/Actor,
/// not from this endpoint.
/// </summary>
public static class GetIndustries
{
    public static void MapGetIndustries(this WebApplication app)
    {
        app.MapGet("/industries", async (AppDbContext context) =>
        {
            var industries = await context.Industries
                .Where(i => i.IsEnabled)
                .Include(i => i.SuperSectors.Where(ss => ss.IsEnabled))
                    .ThenInclude(ss => ss.Sectors.Where(s => s.IsEnabled))
                        .ThenInclude(s => s.Subsectors.Where(sub => sub.IsEnabled))
                .OrderBy(i => i.Name)
                .ToListAsync();

            var tree = industries.Select(ToResponse).ToList();

            return Results.Ok(tree);
        })
        .WithName("GetIndustries")
        .WithTags("Industries")
        .Produces<List<IndustryResponse>>(StatusCodes.Status200OK);
    }

    private static IndustryResponse ToResponse(Industry industry) => new(
        industry.Id,
        industry.Name,
        industry.SuperSectors
            .OrderBy(ss => ss.Name)
            .Select(ss => new IndustrySuperSectorResponse(
                ss.Id,
                ss.Name,
                ss.Sectors
                    .OrderBy(s => s.Name)
                    .Select(s => new IndustrySectorResponse(
                        s.Id,
                        s.Name,
                        s.Subsectors
                            .OrderBy(sub => sub.Name)
                            .Select(sub => new IndustrySubsectorResponse(sub.Id, sub.Name))
                            .ToList()))
                    .ToList()))
            .ToList());
}

/// <param name="Id">Industry identifier</param>
/// <param name="Name">Industry name</param>
/// <param name="SuperSectors">Child Supersectors (empty if none enabled)</param>
public record IndustryResponse(string Id, string Name, List<IndustrySuperSectorResponse> SuperSectors);

/// <param name="Id">Supersector identifier</param>
/// <param name="Name">Supersector name</param>
/// <param name="Sectors">Child Sectors (empty if none enabled)</param>
public record IndustrySuperSectorResponse(string Id, string Name, List<IndustrySectorResponse> Sectors);

/// <param name="Id">Sector identifier</param>
/// <param name="Name">Sector name</param>
/// <param name="Subsectors">Child Subsectors (empty if none enabled)</param>
public record IndustrySectorResponse(string Id, string Name, List<IndustrySubsectorResponse> Subsectors);

/// <param name="Id">Subsector identifier</param>
/// <param name="Name">Subsector name</param>
public record IndustrySubsectorResponse(string Id, string Name);
```

**Verification**: `dotnet test --filter GetIndustriesTests` — T004's and T032's tree-shape tests pass (green).

---

### T035: Update Angular discovery filter parameters (`industryId` → `taxonomyNodeId`)

**File**: `src/Innoventity.Client/src/app/core/services/innovations.service.ts` (modify)

**Requirements**: FR-005

**Dependencies**: T033

**Before**:

```typescript
  async listInnovations(params?: {
    industryId?: string;
    researchCategory?: string;
    page?: number;
    pageSize?: number;
  }): Promise<Result<InnovationListResponse>> {
    let httpParams = new HttpParams();
    if (params?.industryId) httpParams = httpParams.set('industryId', params.industryId);
    if (params?.researchCategory) httpParams = httpParams.set('researchCategory', params.researchCategory);
```

**After**:

```typescript
  async listInnovations(params?: {
    taxonomyNodeId?: string;
    researchCategory?: string;
    page?: number;
    pageSize?: number;
  }): Promise<Result<InnovationListResponse>> {
    let httpParams = new HttpParams();
    if (params?.taxonomyNodeId) httpParams = httpParams.set('taxonomyNodeId', params.taxonomyNodeId);
    if (params?.researchCategory) httpParams = httpParams.set('researchCategory', params.researchCategory);
```

**Verification**: `npm test`; `innovations.service.spec.ts`'s param-forwarding test is updated in T045 (Polish) to assert `taxonomyNodeId` instead of `industryId`.

---

### T036: Discovery UI — filter-mode picker, branch/leaf display, and an explicit empty-results message

**File**: `src/Innoventity.Client/src/app/features/innovations/industry-subsector-picker/industry-subsector-picker.component.ts` (modify, adds filter mode), `.html` (modify — replace entire file), and `src/Innoventity.Client/src/app/features/innovations/innovations-list/innovations-list.component.ts` / `.html` (modify)

**Requirements**: FR-005; SC-002; spec.md US2 Acceptance Scenario 3

**Dependencies**: T029, T033, T035

The picker built in T029 supports multi-leaf selection for targeting/affiliation. Discovery filtering needs a single selection at **any** level (Industry, Supersector, Sector, or Subsector — FR-005), so this task adds an opt-in `filterMode` to the same component rather than building a second one.

#### `industry-subsector-picker.component.ts`

**Before** (the `@Input`/`@Output` declarations):

```typescript
  @Input() selectedIds: string[] = [];
  @Output() selectionChange = new EventEmitter<string[]>();
```

**After**:

```typescript
  @Input() selectedIds: string[] = [];
  @Output() selectionChange = new EventEmitter<string[]>();

  /** When true, clicking any node at any level emits that single node's ID via
   * nodeSelected instead of toggling a multi-leaf selection (FR-005 discovery filter). */
  @Input() filterMode = false;
  @Output() nodeSelected = new EventEmitter<string>();

  selectNode(nodeId: string): void {
    this.nodeSelected.emit(nodeId);
  }
```

#### `industry-subsector-picker.component.html` (replace entire file)

```html
<div class="picker-container">
  <mat-form-field appearance="outline" class="search-field">
    <mat-label>Search Subsectors by name</mat-label>
    <input matInput [value]="searchTerm()" (input)="onSearchInput($any($event.target).value)" placeholder="e.g. Software">
    <mat-icon matSuffix>search</mat-icon>
  </mat-form-field>

  @if (!filterMode && selectedIds.length > 0) {
    <mat-chip-set class="selected-chips">
      @for (id of selectedIds; track id) {
        <mat-chip (removed)="removeSelection(id)">
          {{ selectedName(id) }}
          <button matChipRemove><mat-icon>cancel</mat-icon></button>
        </mat-chip>
      }
    </mat-chip-set>
  }

  @if (loading()) {
    <p>Loading industry taxonomy...</p>
  } @else if (searchTerm().trim().length > 0) {
    <div class="search-results">
      @for (leaf of filteredLeaves(); track leaf.subsector.id) {
        <button mat-stroked-button class="result-row"
                (click)="filterMode ? selectNode(leaf.subsector.id) : toggleSelection(leaf.subsector.id)">
          @if (!filterMode) {
            <mat-icon>{{ isSelected(leaf.subsector.id) ? 'check_box' : 'check_box_outline_blank' }}</mat-icon>
          }
          <span class="result-name">{{ leaf.subsector.name }}</span>
          <span class="result-path">{{ leaf.path }}</span>
        </button>
      }
      @if (filteredLeaves().length === 0) {
        <p class="no-results">No matching Subsectors.</p>
      }
    </div>
  } @else {
    <div class="drill-down">
      @for (industry of tree(); track industry.id) {
        <mat-expansion-panel>
          <mat-expansion-panel-header>{{ industry.name }}</mat-expansion-panel-header>
          @if (filterMode) {
            <button mat-button color="primary" class="branch-filter-button" (click)="selectNode(industry.id)">
              Filter by all of "{{ industry.name }}"
            </button>
          }
          @for (superSector of industry.superSectors; track superSector.id) {
            <mat-expansion-panel>
              <mat-expansion-panel-header>{{ superSector.name }}</mat-expansion-panel-header>
              @if (filterMode) {
                <button mat-button color="primary" class="branch-filter-button" (click)="selectNode(superSector.id)">
                  Filter by all of "{{ superSector.name }}"
                </button>
              }
              @for (sector of superSector.sectors; track sector.id) {
                <mat-expansion-panel>
                  <mat-expansion-panel-header>{{ sector.name }}</mat-expansion-panel-header>
                  @if (filterMode) {
                    <button mat-button color="primary" class="branch-filter-button" (click)="selectNode(sector.id)">
                      Filter by all of "{{ sector.name }}"
                    </button>
                  }
                  <div class="subsector-list">
                    @for (subsector of sector.subsectors; track subsector.id) {
                      <button mat-stroked-button class="subsector-row"
                              (click)="filterMode ? selectNode(subsector.id) : toggleSelection(subsector.id)">
                        @if (!filterMode) {
                          <mat-icon>{{ isSelected(subsector.id) ? 'check_box' : 'check_box_outline_blank' }}</mat-icon>
                        }
                        {{ subsector.name }}
                      </button>
                    }
                  </div>
                </mat-expansion-panel>
              }
            </mat-expansion-panel>
          }
        </mat-expansion-panel>
      }
    </div>
  }
</div>
```

**Before** (`industry-subsector-picker.component.scss`, end of file — insertion point):

```scss
.no-results {
  color: rgba(0, 0, 0, 0.6);
  font-style: italic;
}
```

**After**:

```scss
.no-results {
  color: rgba(0, 0, 0, 0.6);
  font-style: italic;
}

.branch-filter-button {
  display: block;
  margin: 0.25rem 0 0.5rem 0;
}
```

#### `innovations-list.component.ts`

**Before**:

```typescript
export class InnovationsListComponent implements OnInit {
  innovations = signal<InnovationListItem[]>([]);
  totalCount = signal(0);
  loading = signal(true);
  error = signal<string | null>(null);

  constructor(
    private innovationsService: InnovationsService,
    private router: Router
  ) {}

  async ngOnInit(): Promise<void> {
    const result = await this.innovationsService.listInnovations();

    if (result.success && result.data) {
      this.innovations.set(result.data.items);
      this.totalCount.set(result.data.totalCount);
    } else {
      this.error.set(result.error ?? 'Failed to load innovations.');
    }

    this.loading.set(false);
  }

  viewDetail(innovationId: string): void {
    this.router.navigate(['/innovations', innovationId]);
  }
}
```

**After**:

```typescript
export class InnovationsListComponent implements OnInit {
  innovations = signal<InnovationListItem[]>([]);
  totalCount = signal(0);
  loading = signal(true);
  error = signal<string | null>(null);
  activeFilterId = signal<string | null>(null);
  showFilterPicker = signal(false);

  constructor(
    private innovationsService: InnovationsService,
    private router: Router
  ) {}

  async ngOnInit(): Promise<void> {
    await this.reload();
  }

  async reload(): Promise<void> {
    this.loading.set(true);
    const taxonomyNodeId = this.activeFilterId() ?? undefined;
    const result = await this.innovationsService.listInnovations({ taxonomyNodeId });

    if (result.success && result.data) {
      this.innovations.set(result.data.items);
      this.totalCount.set(result.data.totalCount);
    } else {
      this.error.set(result.error ?? 'Failed to load innovations.');
    }

    this.loading.set(false);
  }

  async onFilterNodeSelected(nodeId: string): Promise<void> {
    this.activeFilterId.set(nodeId);
    this.showFilterPicker.set(false);
    await this.reload();
  }

  async clearFilter(): Promise<void> {
    this.activeFilterId.set(null);
    await this.reload();
  }

  viewDetail(innovationId: string): void {
    this.router.navigate(['/innovations', innovationId]);
  }
}
```

**Before** (`innovations-list.component.ts`, imports):

```typescript
import { InnovationsService } from '../../../core/services/innovations.service';
import { InnovationListItem } from '../../../core/models/innovation.model';
```

**After**:

```typescript
import { InnovationsService } from '../../../core/services/innovations.service';
import { InnovationListItem } from '../../../core/models/innovation.model';
import { IndustrySubsectorPickerComponent } from '../industry-subsector-picker/industry-subsector-picker.component';
```

**Before** (`innovations-list.component.ts`, the `@Component` decorator's `imports` array):

```typescript
  imports: [
    CommonModule,
    MatCardModule,
    MatButtonModule,
    MatChipsModule,
    MatProgressSpinnerModule,
    MatIconModule
  ],
```

**After**:

```typescript
  imports: [
    CommonModule,
    MatCardModule,
    MatButtonModule,
    MatChipsModule,
    MatProgressSpinnerModule,
    MatIconModule,
    IndustrySubsectorPickerComponent
  ],
```

#### `innovations-list.component.html`

**Before** (the page title, line 2):

```html
  <h1 class="page-title">Published Innovations</h1>
```

**After**:

```html
  <h1 class="page-title">Published Innovations</h1>

  <div class="filter-bar">
    <button mat-stroked-button (click)="showFilterPicker.set(!showFilterPicker())">
      <mat-icon>filter_list</mat-icon>
      {{ activeFilterId() ? 'Change Filter' : 'Filter by Industry' }}
    </button>
    @if (activeFilterId()) {
      <button mat-button (click)="clearFilter()">
        <mat-icon>close</mat-icon>
        Clear Filter
      </button>
    }
  </div>

  @if (showFilterPicker()) {
    <app-industry-subsector-picker
      [filterMode]="true"
      (nodeSelected)="onFilterNodeSelected($event)">
    </app-industry-subsector-picker>
  }
```

**Before** (the empty-results card — spec.md US2 Scenario 3 requires an explicit empty state, not a generic one):

```html
    @if (innovations().length === 0) {
      <mat-card class="empty-card">
        <mat-card-content>
          <div class="empty-message">
            <mat-icon>lightbulb</mat-icon>
            <h2>No Innovations Found</h2>
            <p>There are no published innovations yet.</p>
          </div>
        </mat-card-content>
      </mat-card>
    } @else {
```

**After**:

```html
    @if (innovations().length === 0) {
      <mat-card class="empty-card">
        <mat-card-content>
          <div class="empty-message">
            <mat-icon>lightbulb</mat-icon>
            <h2>No Innovations Found</h2>
            @if (activeFilterId()) {
              <p>No published innovations match this filter. Try a broader branch or clear the filter.</p>
            } @else {
              <p>There are no published innovations yet.</p>
            }
          </div>
        </mat-card-content>
      </mat-card>
    } @else {
```

**Before** (the per-card industry chips, displaying leaf-level target Subsector names):

```html
                @if (innovation.targetIndustries.length > 0) {
                  <div class="industries">
                    <mat-chip-set>
                      @for (industry of innovation.targetIndustries; track industry) {
                        <mat-chip>{{ industry }}</mat-chip>
                      }
                    </mat-chip-set>
                  </div>
                }
```

**After**:

```html
                @if (innovation.targetSubsectors.length > 0) {
                  <div class="industries">
                    <mat-chip-set>
                      @for (subsector of innovation.targetSubsectors; track subsector) {
                        <mat-chip>{{ subsector }}</mat-chip>
                      }
                    </mat-chip-set>
                  </div>
                }
```

**Verification**: `npm test`; manually confirm: filtering by a non-leaf branch returns its full descendant set, filtering by a leaf returns exact matches, and a filter with zero matches shows the explicit empty-filter message (not the generic "no innovations yet" one).

---

## Phase 5: User Story 3 - Partner Declares Subsector Affiliations

### T037: Affiliation integration red tests, including disabled-ID rejection and ineligible-actor rejection

**File**: `tests/Innoventity.API.Tests/Integration/Features/Actors/IndustryAffiliationsTests.cs` (new)

**Requirements**: FR-006, FR-007; `AffiliationUpdate` schema in contracts/industry-taxonomy.openapi.yaml

**Dependencies**: T013

```csharp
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

        context.AddRange(industry, superSector, sector, eligibleSubsector, disabledSubsector);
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

    /// <summary>FR-007: the capability is not offered to actor types other than Manufacturing/SalesMarketing/RD.</summary>
    [Fact]
    public async Task GetAffiliations_IneligibleActorType_Returns403()
    {
        var token = await GetAccessToken("test-generator@innoventity.dev", "IdeaGenerator");

        var response = await _client.GetWithAuthAsync("/actors/me/industry-affiliations", token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task PutAffiliations_IneligibleActorType_Returns403()
    {
        var token = await GetAccessToken("test-generator@innoventity.dev", "IdeaGenerator");

        var response = await _client.PutWithAuthAsync(
            "/actors/me/industry-affiliations",
            JsonContent.Create(new { subsectorIds = new[] { EligibleSubsectorId } }),
            token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }
}
```

**Verification**: `dotnet test --filter IndustryAffiliationsTests` fails (red) until T038 exists; passes once implemented.

---

### T038: Current-actor affiliation GET/PUT vertical slice

**File**: `src/Innoventity.API/Features/Actors/IndustryAffiliations.cs` (new) and `src/Innoventity.API/Program.cs` (modify — register the endpoint)

**Requirements**: `AffiliationUpdate` schema in contracts/industry-taxonomy.openapi.yaml; `data-model.md` `Actor.AffiliatedSubsectors`; FR-006, FR-007

**Dependencies**: T013, T014

```csharp
// src/Innoventity.API/Features/Actors/IndustryAffiliations.cs
using System.Security.Claims;
using Innoventity.API.Domain.Entities;
using Innoventity.API.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Innoventity.API.Features.Actors;

/// <summary>
/// GET/PUT /actors/me/industry-affiliations - partner actor Subsector affiliations
/// (007-industry-taxonomy FR-006, FR-007).
/// </summary>
public static class IndustryAffiliations
{
    public static void MapGetIndustryAffiliations(this WebApplication app)
    {
        app.MapGet("/actors/me/industry-affiliations", async (
            ClaimsPrincipal user,
            AppDbContext context) =>
        {
            var actor = await ResolveEligibleActorAsync(user, context);
            if (actor is ActorResolutionError error)
            {
                return error.ToResult();
            }

            var resolvedActor = ((ActorResolutionSuccess)actor).Actor;
            var fullActor = await context.Actors
                .Include(a => a.AffiliatedSubsectors)
                .FirstAsync(a => a.Id == resolvedActor.Id);

            var response = fullActor.AffiliatedSubsectors
                .Select(s => new { subsectorId = s.Id, name = s.Name })
                .ToList();

            return Results.Ok(response);
        })
        .RequireAuthorization()
        .WithName("GetIndustryAffiliations")
        .WithTags("Actors")
        .WithOpenApi();
    }

    public static void MapUpdateIndustryAffiliations(this WebApplication app)
    {
        app.MapPut("/actors/me/industry-affiliations", async (
            [FromBody] AffiliationUpdateRequest request,
            ClaimsPrincipal user,
            AppDbContext context) =>
        {
            var actorResult = await ResolveEligibleActorAsync(user, context);
            if (actorResult is ActorResolutionError error)
            {
                return error.ToResult();
            }

            var resolvedActor = ((ActorResolutionSuccess)actorResult).Actor;
            var fullActor = await context.Actors
                .Include(a => a.AffiliatedSubsectors)
                .FirstAsync(a => a.Id == resolvedActor.Id);

            // FR-009: reject unknown or disabled Subsector IDs (400), independent of
            // whatever the picker UI displays (contracts/industry-taxonomy.openapi.yaml).
            var requestedIds = request.SubsectorIds ?? new List<string>();
            if (requestedIds.Count > 0)
            {
                var matched = await context.Set<IndustrySubsector>()
                    .Where(s => requestedIds.Contains(s.Id))
                    .ToListAsync();

                if (matched.Count != requestedIds.Distinct().Count())
                {
                    return Results.ValidationProblem(new Dictionary<string, string[]>
                    {
                        ["subsectorIds"] = new[] { "One or more Subsector IDs do not exist." }
                    });
                }

                if (matched.Any(s => !s.IsEnabled))
                {
                    return Results.ValidationProblem(new Dictionary<string, string[]>
                    {
                        ["subsectorIds"] = new[] { "One or more Subsector IDs are disabled." }
                    });
                }

                fullActor.AffiliatedSubsectors.Clear();
                foreach (var subsector in matched)
                {
                    fullActor.AffiliatedSubsectors.Add(subsector);
                }
            }
            else
            {
                fullActor.AffiliatedSubsectors.Clear();
            }

            await context.SaveChangesAsync();

            return Results.Ok(fullActor.AffiliatedSubsectors
                .Select(s => new { subsectorId = s.Id, name = s.Name })
                .ToList());
        })
        .RequireAuthorization()
        .WithName("UpdateIndustryAffiliations")
        .WithTags("Actors")
        .WithOpenApi();
    }

    /// <summary>FR-007: only Manufacturing, SalesMarketing, and RD actors may access this capability.</summary>
    private static async Task<IActorResolution> ResolveEligibleActorAsync(ClaimsPrincipal user, AppDbContext context)
    {
        var actorIdClaim = user.FindFirst("actorId")?.Value;
        if (actorIdClaim == null || !Guid.TryParse(actorIdClaim, out var actorId))
        {
            return new ActorResolutionError(StatusCodes.Status401Unauthorized, "Unauthorized", "Invalid actor ID in authentication token.");
        }

        var actor = await context.Actors.FindAsync(actorId);
        if (actor == null)
        {
            return new ActorResolutionError(StatusCodes.Status401Unauthorized, "Unauthorized", "Actor not found.");
        }

        if (!actor.IsEligibleForIndustryAffiliation())
        {
            return new ActorResolutionError(
                StatusCodes.Status403Forbidden,
                "Forbidden",
                "Only Manufacturing, Sales & Marketing, and R&D actors may declare industry affiliations.");
        }

        return new ActorResolutionSuccess(actor);
    }

    private interface IActorResolution { }

    private sealed record ActorResolutionSuccess(Actor Actor) : IActorResolution;

    private sealed record ActorResolutionError(int StatusCode, string Title, string Detail) : IActorResolution
    {
        public IResult ToResult() => Results.Problem(statusCode: StatusCode, title: Title, detail: Detail);
    }
}

/// <summary>Request DTO for PUT /actors/me/industry-affiliations (replaces the full affiliation set).</summary>
public record AffiliationUpdateRequest
{
    public List<string>? SubsectorIds { get; init; }
}
```

**Before** (`Program.cs`, the `using` directives — highest line number among the two edit points, replaced first):

```csharp
using Innoventity.API.Features.Authentication;
using Innoventity.API.Features.Bids;
using Innoventity.API.Features.Health;
using Innoventity.API.Features.Industries;
using Innoventity.API.Features.Innovations;
```

**After**:

```csharp
using Innoventity.API.Features.Actors;
using Innoventity.API.Features.Authentication;
using Innoventity.API.Features.Bids;
using Innoventity.API.Features.Health;
using Innoventity.API.Features.Industries;
using Innoventity.API.Features.Innovations;
```

**Before** (`Program.cs`, the endpoint-mapping block):

```csharp
app.MapGetIndustries(); // T009: GET /industries - Industry master list (public, no auth)
```

**After**:

```csharp
app.MapGetIndustries(); // T009: GET /industries - Industry master list (public, no auth)
app.MapGetIndustryAffiliations(); // 007-industry-taxonomy FR-006: GET /actors/me/industry-affiliations
app.MapUpdateIndustryAffiliations(); // 007-industry-taxonomy FR-006: PUT /actors/me/industry-affiliations
```

**Verification**: `dotnet test --filter IndustryAffiliationsTests` — all tests from T037 pass (green).

---

### T039: `ActorAffiliationsService` and the profile `industry-affiliations` component

**File**: `src/Innoventity.Client/src/app/core/services/actor-affiliations.service.ts`, `src/Innoventity.Client/src/app/features/profile/industry-affiliations/industry-affiliations.component.ts`, `.html`, `.scss` (all new), and `src/Innoventity.Client/src/app/app.routes.ts` (modify)

**Requirements**: FR-006, FR-007; `AffiliationUpdate` schema in contracts/industry-taxonomy.openapi.yaml

**Dependencies**: T029, T038

```typescript
// src/Innoventity.Client/src/app/core/services/actor-affiliations.service.ts
import { Injectable } from '@angular/core';
import { HttpClient, HttpErrorResponse } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import { Result } from '../models/result.model';
import { environment } from '../../../environments/environment';

export interface AffiliationItem {
  subsectorId: string;
  name: string;
}

@Injectable({ providedIn: 'root' })
export class ActorAffiliationsService {
  constructor(private http: HttpClient) {}

  async getAffiliations(): Promise<Result<AffiliationItem[]>> {
    try {
      const data = await firstValueFrom(
        this.http.get<AffiliationItem[]>(`${environment.apiBaseUrl}/actors/me/industry-affiliations`)
      );
      return { success: true, data };
    } catch (error) {
      return { success: false, error: this.mapError(error) };
    }
  }

  async updateAffiliations(subsectorIds: string[]): Promise<Result<AffiliationItem[]>> {
    try {
      const data = await firstValueFrom(
        this.http.put<AffiliationItem[]>(`${environment.apiBaseUrl}/actors/me/industry-affiliations`, { subsectorIds })
      );
      return { success: true, data };
    } catch (error) {
      return { success: false, error: this.mapError(error) };
    }
  }

  private mapError(error: unknown): string {
    if (error instanceof HttpErrorResponse) {
      if (error.status === 403) {
        return 'Industry affiliations are only available to Manufacturing, Sales & Marketing, and R&D actors.';
      }
      if (error.status === 400) {
        return 'One or more selected Subsectors are invalid or disabled.';
      }
      if (error.status === 401) {
        return 'Please log in to manage your industry affiliations.';
      }
    }
    return 'Failed to update industry affiliations.';
  }
}
```

```typescript
// src/Innoventity.Client/src/app/features/profile/industry-affiliations/industry-affiliations.component.ts
import { Component, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { MatCardModule } from '@angular/material/card';
import { MatButtonModule } from '@angular/material/button';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { ActorAffiliationsService } from '../../../core/services/actor-affiliations.service';
import { AuthService } from '../../../core/auth/auth.service';
import { IndustrySubsectorPickerComponent } from '../../innovations/industry-subsector-picker/industry-subsector-picker.component';

// Backend ActorType serializes as "RD" (see enum in Domain/Entities/ActorType.cs), while
// the client's ActorType enum (user.model.ts) defines 'RDOrganization' — a pre-existing
// mismatch unrelated to this feature. Comparing against raw strings here avoids being
// silently broken by that mismatch (see blueprint Key Decisions).
const ELIGIBLE_ACTOR_TYPES = ['Manufacturing', 'SalesMarketing', 'RD'];

/**
 * Partner actor profile view for declaring Subsector affiliations (FR-006, FR-007).
 * No actor-profile feature existed in the client before this task.
 */
@Component({
  selector: 'app-industry-affiliations',
  standalone: true,
  imports: [CommonModule, MatCardModule, MatButtonModule, MatProgressSpinnerModule, IndustrySubsectorPickerComponent],
  templateUrl: './industry-affiliations.component.html',
  styleUrl: './industry-affiliations.component.scss'
})
export class IndustryAffiliationsComponent implements OnInit {
  loading = signal(true);
  saving = signal(false);
  error = signal<string | null>(null);
  saved = signal(false);
  selectedIds: string[] = [];

  constructor(
    private affiliationsService: ActorAffiliationsService,
    private authService: AuthService
  ) {}

  isEligible(): boolean {
    const actorType = this.authService.currentUser()?.actorType as unknown as string;
    return ELIGIBLE_ACTOR_TYPES.includes(actorType);
  }

  async ngOnInit(): Promise<void> {
    if (!this.isEligible()) {
      this.loading.set(false);
      return;
    }

    const result = await this.affiliationsService.getAffiliations();
    if (result.success && result.data) {
      this.selectedIds = result.data.map(a => a.subsectorId);
    } else {
      this.error.set(result.error ?? 'Failed to load affiliations.');
    }
    this.loading.set(false);
  }

  onSelectionChange(ids: string[]): void {
    this.selectedIds = ids;
    this.saved.set(false);
  }

  async save(): Promise<void> {
    this.saving.set(true);
    this.error.set(null);

    const result = await this.affiliationsService.updateAffiliations(this.selectedIds);

    this.saving.set(false);
    if (result.success) {
      this.saved.set(true);
    } else {
      this.error.set(result.error ?? 'Failed to save affiliations.');
    }
  }
}
```

```html
<!-- src/Innoventity.Client/src/app/features/profile/industry-affiliations/industry-affiliations.component.html -->
<div class="affiliations-container">
  <mat-card>
    <mat-card-header>
      <mat-card-title>Industry Affiliations</mat-card-title>
    </mat-card-header>
    <mat-card-content>
      @if (loading()) {
        <mat-spinner diameter="40"></mat-spinner>
      } @else if (!isEligible()) {
        <p>Industry affiliations are only available to Manufacturing, Sales &amp; Marketing, and R&amp;D actors.</p>
      } @else {
        @if (error()) {
          <p class="error-message">{{ error() }}</p>
        }
        @if (saved()) {
          <p class="success-message">Affiliations saved.</p>
        }
        <p>Select the Subsectors that describe your specialization. Changes take effect immediately after saving.</p>
        <app-industry-subsector-picker
          [selectedIds]="selectedIds"
          (selectionChange)="onSelectionChange($event)">
        </app-industry-subsector-picker>
      }
    </mat-card-content>
    @if (isEligible() && !loading()) {
      <mat-card-actions>
        <button mat-raised-button color="primary" [disabled]="saving()" (click)="save()">
          {{ saving() ? 'Saving...' : 'Save Affiliations' }}
        </button>
      </mat-card-actions>
    }
  </mat-card>
</div>
```

```scss
/* src/Innoventity.Client/src/app/features/profile/industry-affiliations/industry-affiliations.component.scss */
.affiliations-container {
  max-width: 720px;
  margin: 0 auto;
  padding: 1rem;
}

.error-message {
  color: #b00020;
  margin-bottom: 1rem;
}

.success-message {
  color: #2e7d32;
  margin-bottom: 1rem;
}
```

**Before** (`app.routes.ts`, the fallback route — insertion point, nothing removed):

```typescript
  // Fallback
  { path: '**', redirectTo: '/login' }
```

**After**:

```typescript
  {
    path: 'profile/industry-affiliations',
    loadComponent: () => import('./features/profile/industry-affiliations/industry-affiliations.component').then(m => m.IndustryAffiliationsComponent),
    canActivate: [AuthGuard]
  },

  // Fallback
  { path: '**', redirectTo: '/login' }
```

**Verification**: `npm test`; log in as a Manufacturing/SalesMarketing/RD actor, navigate to `/profile/industry-affiliations`, select and save Subsectors, and confirm an IdeaGenerator/Investor actor sees the "not available" message instead of the picker.

---

## Phase 6: User Story 4 - Partner Sees Matching Innovations

### T040: Matching-integration red tests (intersections, no affiliations, ineligible types, SC-003 no-stale-results)

**File**: `tests/Innoventity.API.Tests/Integration/Features/Innovations/ListInnovationsTests.cs` (same file as T031 — insertion)

**Requirements**: FR-008; SC-003; US4 Acceptance Scenario 2 (empty-affiliations state)

**Dependencies**: T031 (fixture reused), T013, T038 (PUT affiliations used to exercise SC-003)

**Before** (insertion point, nothing removed):

```csharp
    public void Dispose()
    {
        _client?.Dispose();
        _factory?.Dispose();
    }
}
```

**After**:

```csharp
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
```

**Verification**: `dotnet test --filter ListInnovationsTests` fails (red) until T041 exists; passes once implemented.

---

### T041: `/innovations/matching` direct intersection filtering

**File**: `src/Innoventity.API/Features/Innovations/ListMatchingInnovations.cs` (new) and `src/Innoventity.API/Program.cs` (modify)

**Requirements**: FR-008; `/innovations/matching` schema in contracts/industry-taxonomy.openapi.yaml

**Dependencies**: T013, T038

```csharp
// src/Innoventity.API/Features/Innovations/ListMatchingInnovations.cs
using System.Security.Claims;
using Innoventity.API.Domain.Entities;
using Innoventity.API.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Innoventity.API.Features.Innovations;

/// <summary>
/// GET /innovations/matching - published innovations whose target Subsectors
/// intersect the current partner actor's affiliated Subsectors (007-industry-taxonomy
/// FR-008). A plain set-intersection filter — explicitly not a scored/ranked
/// recommendation engine (research.md, spec.md Assumptions).
/// </summary>
public static class ListMatchingInnovations
{
    public static void MapListMatchingInnovations(this WebApplication app)
    {
        app.MapGet("/innovations/matching", async (
            ClaimsPrincipal user,
            AppDbContext context) =>
        {
            var actorIdClaim = user.FindFirst("actorId")?.Value;
            if (actorIdClaim == null || !Guid.TryParse(actorIdClaim, out var actorId))
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Unauthorized", detail: "Invalid actor ID in authentication token.");
            }

            var actor = await context.Actors
                .Include(a => a.AffiliatedSubsectors)
                .FirstOrDefaultAsync(a => a.Id == actorId);
            if (actor == null)
            {
                return Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Unauthorized", detail: "Actor not found.");
            }

            if (!actor.IsEligibleForIndustryAffiliation())
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status403Forbidden,
                    title: "Forbidden",
                    detail: "Only Manufacturing, Sales & Marketing, and R&D actors can view matching innovations.");
            }

            var affiliatedIds = actor.AffiliatedSubsectors.Select(s => s.Id).ToHashSet();

            // SC-003: read fresh from the database on every request — no caching layer,
            // so an affiliation update is reflected on the very next call.
            var matches = await context.Innovations
                .Include(i => i.Owner)
                .Include(i => i.TargetSubsectors)
                .Where(i => i.Status == InnovationStatus.Published)
                .Where(i => i.TargetSubsectors.Any(ts => affiliatedIds.Contains(ts.Id)))
                .OrderByDescending(i => i.SubmittedAt)
                .ToListAsync();

            var response = matches.Select(i => new
            {
                innovationId = i.Id,
                title = i.IdeaSummary.Title,
                productType = i.IdeaSummary.ProductType,
                submittedAt = i.SubmittedAt,
                owner = new
                {
                    displayName = $"{i.Owner?.FirstName} {i.Owner?.LastName}".Trim()
                },
                targetSubsectors = i.TargetSubsectors.Select(s => s.Name).ToList()
            }).ToList();

            return Results.Ok(response);
        })
        .RequireAuthorization()
        .WithName("ListMatchingInnovations")
        .WithTags("Innovations")
        .WithOpenApi();
    }
}
```

**Before** (`Program.cs`, the endpoint-mapping block — insertion point):

```csharp
app.MapSelectPartners(); // T094: POST /innovations/{innovationId}/select-partners - Complete partner selection
```

**After**:

```csharp
app.MapSelectPartners(); // T094: POST /innovations/{innovationId}/select-partners - Complete partner selection
app.MapListMatchingInnovations(); // 007-industry-taxonomy FR-008: GET /innovations/matching
```

**Verification**: `dotnet test --filter ListInnovationsTests` — all four matching tests from T040 pass (green).

---

### T042: Matching-innovations Angular view

**File**: `src/Innoventity.Client/src/app/features/innovations/matching-innovations/matching-innovations.component.ts`, `.html`, `.scss` (all new), and `src/Innoventity.Client/src/app/app.routes.ts` (modify)

**Requirements**: FR-008; spec.md US4 Acceptance Scenario 2 (empty-affiliations state)

**Dependencies**: T039 (affiliations service reused for the empty-state check), T041

```typescript
// src/Innoventity.Client/src/app/features/innovations/matching-innovations/matching-innovations.component.ts
import { Component, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import { Router } from '@angular/router';
import { MatCardModule } from '@angular/material/card';
import { MatButtonModule } from '@angular/material/button';
import { MatChipsModule } from '@angular/material/chips';
import { MatProgressSpinnerModule } from '@angular/material/progress-spinner';
import { MatIconModule } from '@angular/material/icon';
import { ActorAffiliationsService } from '../../../core/services/actor-affiliations.service';
import { environment } from '../../../../environments/environment';

interface MatchingInnovation {
  innovationId: string;
  title: string;
  productType: string;
  submittedAt: string | null;
  owner: { displayName: string };
  targetSubsectors: string[];
}

/**
 * Partner actor view of published innovations intersecting their declared
 * affiliations (FR-008). No matching-innovations feature existed in the client
 * before this task.
 */
@Component({
  selector: 'app-matching-innovations',
  standalone: true,
  imports: [CommonModule, MatCardModule, MatButtonModule, MatChipsModule, MatProgressSpinnerModule, MatIconModule],
  templateUrl: './matching-innovations.component.html',
  styleUrl: './matching-innovations.component.scss'
})
export class MatchingInnovationsComponent implements OnInit {
  loading = signal(true);
  error = signal<string | null>(null);
  hasAffiliations = signal(true);
  matches = signal<MatchingInnovation[]>([]);

  constructor(
    private http: HttpClient,
    private affiliationsService: ActorAffiliationsService,
    private router: Router
  ) {}

  async ngOnInit(): Promise<void> {
    const affiliationsResult = await this.affiliationsService.getAffiliations();
    if (affiliationsResult.success && (affiliationsResult.data?.length ?? 0) === 0) {
      this.hasAffiliations.set(false);
      this.loading.set(false);
      return;
    }

    try {
      const matches = await firstValueFrom(
        this.http.get<MatchingInnovation[]>(`${environment.apiBaseUrl}/innovations/matching`)
      );
      this.matches.set(matches);
    } catch {
      this.error.set('Failed to load matching innovations.');
    }

    this.loading.set(false);
  }

  goToAffiliations(): void {
    this.router.navigate(['/profile/industry-affiliations']);
  }

  viewDetail(innovationId: string): void {
    this.router.navigate(['/innovations', innovationId]);
  }
}
```

```html
<!-- src/Innoventity.Client/src/app/features/innovations/matching-innovations/matching-innovations.component.html -->
<div class="matching-container">
  <h1 class="page-title">Matching Innovations</h1>

  @if (loading()) {
    <mat-spinner diameter="40"></mat-spinner>
  } @else if (!hasAffiliations()) {
    <mat-card class="empty-card">
      <mat-card-content>
        <div class="empty-message">
          <mat-icon>info</mat-icon>
          <h2>Declare Your Affiliations First</h2>
          <p>You haven't declared any industry affiliations yet. Declare at least one to see innovations matching your specialization.</p>
          <button mat-raised-button color="primary" (click)="goToAffiliations()">Declare Affiliations</button>
        </div>
      </mat-card-content>
    </mat-card>
  } @else if (error()) {
    <mat-card class="error-card">
      <mat-card-content>
        <p>{{ error() }}</p>
      </mat-card-content>
    </mat-card>
  } @else if (matches().length === 0) {
    <mat-card class="empty-card">
      <mat-card-content>
        <div class="empty-message">
          <mat-icon>lightbulb</mat-icon>
          <h2>No Matching Innovations</h2>
          <p>No published innovations currently target your affiliated Subsectors.</p>
        </div>
      </mat-card-content>
    </mat-card>
  } @else {
    <div class="matches-grid">
      @for (innovation of matches(); track innovation.innovationId) {
        <mat-card class="match-card">
          <mat-card-header>
            <mat-card-title>{{ innovation.title }}</mat-card-title>
            <mat-card-subtitle>{{ innovation.productType }}</mat-card-subtitle>
          </mat-card-header>
          <mat-card-content>
            <p>{{ innovation.owner.displayName }}</p>
            <mat-chip-set>
              @for (subsector of innovation.targetSubsectors; track subsector) {
                <mat-chip>{{ subsector }}</mat-chip>
              }
            </mat-chip-set>
          </mat-card-content>
          <mat-card-actions>
            <button mat-raised-button color="primary" (click)="viewDetail(innovation.innovationId)">View Details</button>
          </mat-card-actions>
        </mat-card>
      }
    </div>
  }
</div>
```

```scss
/* src/Innoventity.Client/src/app/features/innovations/matching-innovations/matching-innovations.component.scss */
.matching-container {
  padding: 1rem;
}

.matches-grid {
  display: grid;
  grid-template-columns: repeat(auto-fill, minmax(280px, 1fr));
  gap: 1rem;
}

.empty-message {
  text-align: center;
  padding: 2rem;
}
```

**Before** (`app.routes.ts`, the fallback route — insertion point, nothing removed; same anchor as T039, inserted alongside it):

```typescript
  // Fallback
  { path: '**', redirectTo: '/login' }
```

**After**:

```typescript
  {
    path: 'innovations-matching',
    loadComponent: () => import('./features/innovations/matching-innovations/matching-innovations.component').then(m => m.MatchingInnovationsComponent),
    canActivate: [AuthGuard]
  },

  // Fallback
  { path: '**', redirectTo: '/login' }
```

**Verification**: `npm test`; declare an affiliation, navigate to `/innovations-matching`, confirm only intersecting published innovations appear; remove all affiliations and confirm the "Declare Your Affiliations First" empty state (spec.md US4 Acceptance Scenario 2).

---

## Phase 7: Polish & Cross-Cutting Concerns

### T043: Verify every seed innovation has at least one valid leaf Subsector (SC-004)

**File**: `tests/Innoventity.API.Tests/E2E/Journeys/TaxonomySeedIntegrityTests.cs` (new)

**Requirements**: SC-004

**Dependencies**: T015-T020 (the real seed graph and the updated demo `SeedData.cs`)

```csharp
using Innoventity.API.Domain.Entities;
using Innoventity.API.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Innoventity.API.Tests.E2E.Journeys;

/// <summary>
/// Whole-seed-graph integrity checks for 007-industry-taxonomy (SC-004, SC-005),
/// run against the real production HasData taxonomy plus SeedData.cs demo fixtures.
/// </summary>
public class TaxonomySeedIntegrityTests
{
    private static ServiceProvider BuildProvider(string dbName)
    {
        var services = new ServiceCollection();
        services.AddDbContext<AppDbContext>(options => options.UseInMemoryDatabase(dbName));
        services.AddSingleton<Infrastructure.Authentication.PasswordHasher>();
        return services.BuildServiceProvider();
    }

    /// <summary>SC-004: 100% of seeded demo innovations have at least one valid, enabled target Subsector.</summary>
    [Fact]
    public async Task EveryDemoInnovation_Has_AtLeastOne_Valid_Enabled_TargetSubsector()
    {
        using var provider = BuildProvider($"TaxonomySeedIntegrity_{Guid.NewGuid()}");
        using var scope = provider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await context.Database.EnsureCreatedAsync();
        await SeedData.SeedTestDataAsync(context);

        var innovations = await context.Innovations
            .Include(i => i.TargetSubsectors)
            .ToListAsync();

        Assert.NotEmpty(innovations);
        foreach (var innovation in innovations)
        {
            Assert.True(innovation.TargetSubsectors.Count > 0,
                $"Innovation '{innovation.IdeaSummary.Title}' has zero target Subsectors.");
            Assert.All(innovation.TargetSubsectors, s => Assert.True(s.IsEnabled,
                $"Innovation '{innovation.IdeaSummary.Title}' targets disabled Subsector '{s.Name}'."));
        }
    }
}
```

**Verification**: `dotnet test --filter TaxonomySeedIntegrityTests` fails (red) until T020 replaces the legacy Electronics/Energy references; passes once implemented.

---

### T044: Verify no demo actor type or legacy industry scenario hits a dead-end picker (SC-005)

**File**: `tests/Innoventity.API.Tests/E2E/Journeys/TaxonomySeedIntegrityTests.cs` (same file as T043 — insertion)

**Requirements**: SC-005

**Dependencies**: T015-T018 (same shared global taxonomy serves every actor type and every legacy industry scenario, so this reduces to: no branch of the seeded tree is empty)

**Before** (insertion point, nothing removed — end of the class):

```csharp
            Assert.All(innovation.TargetSubsectors, s => Assert.True(s.IsEnabled,
                $"Innovation '{innovation.IdeaSummary.Title}' targets disabled Subsector '{s.Name}'."));
        }
    }
}
```

**After**:

```csharp
            Assert.All(innovation.TargetSubsectors, s => Assert.True(s.IsEnabled,
                $"Innovation '{innovation.IdeaSummary.Title}' targets disabled Subsector '{s.Name}'."));
        }
    }

    /// <summary>
    /// SC-005: no "no options available" dead ends. The industry-affiliation picker and
    /// innovation-targeting picker are both served from the same shared GET /industries
    /// tree (T034) for every actor type (Manufacturing, SalesMarketing, RD) and every
    /// legacy flat-industry scenario — so this reduces to: every Industry and every
    /// Supersector/Sector branch has at least one enabled descendant Subsector.
    /// </summary>
    [Fact]
    public async Task EveryTaxonomyBranch_Has_AtLeastOne_EnabledDescendantSubsector()
    {
        using var provider = BuildProvider($"TaxonomySeedIntegrity_{Guid.NewGuid()}");
        using var scope = provider.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await context.Database.EnsureCreatedAsync();

        var industries = await context.Set<Industry>()
            .Include(i => i.SuperSectors)
                .ThenInclude(ss => ss.Sectors)
                    .ThenInclude(s => s.Subsectors)
            .ToListAsync();

        Assert.Equal(10, industries.Count);

        foreach (var industry in industries)
        {
            var descendantSubsectors = industry.SuperSectors
                .SelectMany(ss => ss.Sectors)
                .SelectMany(s => s.Subsectors)
                .ToList();

            Assert.True(descendantSubsectors.Count > 0,
                $"Industry '{industry.Name}' has zero descendant Subsectors — dead end for every actor type and targeting scenario.");
            Assert.All(descendantSubsectors, s => Assert.True(s.IsEnabled,
                $"Industry '{industry.Name}' has a disabled-only branch with no enabled alternative."));
        }
    }
}
```

**Verification**: `dotnet test --filter TaxonomySeedIntegrityTests` — both tests pass (green), confirming no actor type or legacy industry scenario sees an empty picker.

---

### T045: Update existing flat Industry fixtures and assertions across remaining affected tests

**File**: `tests/Innoventity.API.Tests/Integration/Features/Innovations/GetInnovationTests.cs` and `src/Innoventity.Client/src/app/core/services/innovations.service.spec.ts` (modify)

**Requirements**: Keep all pre-existing tests compiling and passing against the new taxonomy model

**Dependencies**: T012, T033, T035

#### `GetInnovationTests.cs`

**Before** (line 142, the `TargetIndustries` assignment — highest line number, replaced first):

```csharp
            TargetIndustries = new List<Industry> { electronicsIndustry, energyIndustry }
```

**After**:

```csharp
            TargetSubsectors = new List<IndustrySubsector> { testSubsector }
```

**Before** (line 100, the legacy flat Industry seed — replaced second):

```csharp
        // Seed industries (Spec §6)
        var electronicsIndustry = new Industry("ELEC-001") { Name = "Electronics" };
        var energyIndustry = new Industry("ENRG-001") { Name = "Renewable Energy" };
        context.Set<Industry>().AddRange(electronicsIndustry, energyIndustry);
```

**After**:

```csharp
        // Isolated 4-level taxonomy fixture (Spec §6, extended for 007-industry-taxonomy)
        var testIndustry = new Industry("TEST-GET-IND") { Name = "Test Industry" };
        var testSuperSector = new IndustrySuperSector("TEST-GET-SS") { Name = "Test SuperSector", IndustryId = testIndustry.Id };
        var testSector = new IndustrySector("TEST-GET-SC") { Name = "Test Sector", SuperSectorId = testSuperSector.Id };
        var testSubsector = new IndustrySubsector("TEST-GET-SUB") { Name = "Test Subsector", SectorId = testSector.Id };
        context.AddRange(testIndustry, testSuperSector, testSector, testSubsector);
```

#### `innovations.service.spec.ts`

**Before**:

```typescript
    it('should append query params when provided', async () => {
      const listPromise = service.listInnovations({
        industryId: 'HLTH-001',
        researchCategory: 'Engineering',
        page: 2,
        pageSize: 10
      });

      const req = httpMock.expectOne(r =>
        r.url === '/innovations' &&
        r.params.get('industryId') === 'HLTH-001' &&
        r.params.get('researchCategory') === 'Engineering' &&
        r.params.get('page') === '2' &&
        r.params.get('pageSize') === '10'
      );
```

**After**:

```typescript
    it('should append query params when provided', async () => {
      const listPromise = service.listInnovations({
        taxonomyNodeId: 'IND03',
        researchCategory: 'Engineering',
        page: 2,
        pageSize: 10
      });

      const req = httpMock.expectOne(r =>
        r.url === '/innovations' &&
        r.params.get('taxonomyNodeId') === 'IND03' &&
        r.params.get('researchCategory') === 'Engineering' &&
        r.params.get('page') === '2' &&
        r.params.get('pageSize') === '10'
      );
```

**Before** (the mock list response fixture, further down in the same file):

```typescript
        targetIndustries: ['Technology'],
```

**After**:

```typescript
        targetSubsectors: ['Technology'],
```

**Verification**: `dotnet test --filter GetInnovationTests`; `npm test` — all tests compile and pass against the new model.

---

### T046: Run the taxonomy quickstart and document observed counts

**File**: `specs/007-industry-taxonomy/quickstart.md` (no content change — execution only)

**Requirements**: Final acceptance validation

**Dependencies**: All of Phase 2-6

Walk through every step already present in quickstart.md (updated this session to include the FR-011 search path, the FR-009 disable-guard check, and both disabled-ID 400 cases) against a locally running API + Angular client, and record the observed counts (10/20/41/114) alongside the existing documentation.

**Verification**: Every step in quickstart.md's "API validation" and "Partner affiliation validation" sections passes manually.

---

### T047: Backend test suite and release build

**File**: none (command execution only)

**Requirements**: Constitution Quality Standards (zero-warning Release build; full test suite green)

**Dependencies**: T004-T045

```powershell
dotnet test
dotnet build -c Release --no-restore
```

**Verification**: Both commands exit 0 with zero warnings in the Release build.

---

### T048: Frontend test suite and E2E run

**File**: none (command execution only)

**Requirements**: Constitution Quality Standards

**Dependencies**: T028-T042

```powershell
cd src/Innoventity.Client
npm test
npm run e2e
```

**Verification**: Both commands exit 0.

---

### T049: Review the migration and public DTO changes for the breaking flat-Industry replacement

**File**: `specs/007-industry-taxonomy/plan.md` (no content change — human review gate)

**Requirements**: plan.md Constitution Check "Breaking-change control: Attention required"; AGENTS.md's approval-required list

**Dependencies**: T021, T025, T027, T033, T034, T038

Before merging, a human reviewer confirms: the `Innovation.TargetIndustries` → `TargetSubsectors` rename, the `/industries` response shape change, the `industryId` → `taxonomyNodeId` query parameter rename, and the dropped `InnovationIndustry` join table are all intentional, approved breaking changes — not something to silently alias or soften.

**Verification**: Explicit sign-off recorded (e.g., PR approval) before `dotnet ef database update` is run against any shared environment.

---

## Phase 8: Convergence

`/speckit-converge` found these gaps after Phases 1-7 were implemented. Every **Before** block shows the code as it stands after T001-T049, or after an earlier Phase 8 task that touched the same file, so apply the tasks in the order given here: T050, T051, T052, T053, T054, T055, T057, T059, T056, T058.

Within a file, blocks are listed bottom to top. Within a task, test files come first where the test can fail before the change.

---

### T050: Let R&D actors sign in from the client

**Requirements**: FR-006, FR-008; `AGENTS.md` (authentication changes need human review)

**Dependencies**: T039

The login page sends `RDOrganization`, which the API does not recognise, so R&D actors cannot sign in or reach the affiliation and matching pages.

**File**: `src/Innoventity.Client/src/app/features/auth/login/login.component.spec.ts` (modify)

**Before** (line 128):

```typescript
      ActorType.IdeaGenerator
    );
  });
```

**After**:

```typescript
      ActorType.IdeaGenerator
    );
  });

  it("should offer every actor type under the API's own name, so R&D actors can sign in", async () => {
    mockAuthService.login.mockResolvedValue({ success: true });
    const values = component.actorTypes.map(t => t.value as string);
    expect(values.sort()).toEqual(['IdeaGenerator', 'Investor', 'Manufacturing', 'RD', 'SalesMarketing']);

    const rd = component.actorTypes.find(t => t.label === 'R&D Organization')!;
    component.loginForm.patchValue({ email: 'rd@example.com', password: 'password123', actorType: rd.value });
    await component.onSubmit();

    expect(mockAuthService.login).toHaveBeenCalledWith('rd@example.com', 'password123', 'RD');
  });
```

**File**: `src/Innoventity.Client/src/app/core/models/user.model.ts` (modify)

**Before** (line 7):

```typescript
export enum ActorType {
  IdeaGenerator = 'IdeaGenerator',
  Investor = 'Investor',
  RDOrganization = 'RDOrganization',
```

**After**:

```typescript
/** Values match the API's ActorType enum names (Domain/Entities/ActorType.cs), which is what it accepts and returns. */
export enum ActorType {
  IdeaGenerator = 'IdeaGenerator',
  Investor = 'Investor',
  RD = 'RD',
```

**File**: `src/Innoventity.Client/src/app/features/auth/login/login.component.ts` (modify)

**Before** (line 41):

```typescript
    { value: ActorType.Investor, label: 'Investor' },
    { value: ActorType.RDOrganization, label: 'R&D Organization' },
```

**After**:

```typescript
    { value: ActorType.Investor, label: 'Investor' },
    { value: ActorType.RD, label: 'R&D Organization' },
```

**File**: `src/Innoventity.Client/src/app/core/services/actor-affiliations.service.ts` (modify)

**Before** (line 13):

```typescript
// The API serializes R&D actors as "RD" (Domain/Entities/ActorType.cs) but the client's
// ActorType enum says 'RDOrganization', so these are compared as the raw API strings.
const ELIGIBLE_ACTOR_TYPES = ['Manufacturing', 'SalesMarketing', 'RD'];
```

**After**:

```typescript
const ELIGIBLE_ACTOR_TYPES = [ActorType.Manufacturing, ActorType.SalesMarketing, ActorType.RD];
```

**Before** (line 4):

```typescript
import { Result } from '../models/result.model';
import { User } from '../models/user.model';
```

**After**:

```typescript
import { Result } from '../models/result.model';
import { ActorType, User } from '../models/user.model';
```

**File**: `src/Innoventity.Client/src/app/core/services/actor-affiliations.service.spec.ts` (modify)

**Before** (line 59):

```typescript
  // "RD" is what the API sends for R&D actors.
  it.each([
    ['Manufacturing', true], ['SalesMarketing', true], ['RD', true],
    ['IdeaGenerator', false], ['Investor', false]
  ])('%s -> %s', (actorType, expected) => {
    expect(isEligibleForIndustryAffiliation({ actorId: '1', fullName: 'x', actorType } as unknown as User)).toBe(expected);
```

**After**:

```typescript
  it.each([
    [ActorType.Manufacturing, true], [ActorType.SalesMarketing, true], [ActorType.RD, true],
    [ActorType.IdeaGenerator, false], [ActorType.Investor, false]
  ])('%s -> %s', (actorType, expected) => {
    expect(isEligibleForIndustryAffiliation({ actorId: '1', fullName: 'x', actorType })).toBe(expected);
```

**Before** (line 4):

```typescript
import { ActorAffiliationsService, isEligibleForIndustryAffiliation } from './actor-affiliations.service';
import { User } from '../models/user.model';
```

**After**:

```typescript
import { ActorAffiliationsService, isEligibleForIndustryAffiliation } from './actor-affiliations.service';
import { ActorType } from '../models/user.model';
```

**Verification**: `npm test -- login actor-affiliations` in `src/Innoventity.Client` passes. The new login test fails before the `user.model.ts` change. Searching the client for `RDOrganization` finds nothing. A human reviews the sign-in change before merge.

---

### T051: Make a draft publishable from the client

**Requirements**: US1/AC1, US1/AC3, FR-004

**Dependencies**: T026, T028, T030

The API refuses to publish a draft without partners or target industries, but the form has no partner field and no page calls the submit endpoint. The owner now picks partners in the form and publishes from the detail page. A refusal lists every reason.

**File**: `tests/Innoventity.API.Tests/Integration/Api/CorsTests.cs` (new)

```csharp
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
```

**File**: `src/Innoventity.API/Program.cs` (modify)

**Before** (line 41):

```csharp
                  .AllowCredentials()
                  .WithMethods("GET", "POST", "PUT", "DELETE", "OPTIONS")
```

**After**:

```csharp
                  .AllowCredentials()
                  .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE", "OPTIONS")
```

**File**: `src/Innoventity.Client/src/app/core/models/result.model.ts` (modify)

**Before** (line 4):

```typescript
  error?: string;
}
```

**After**:

```typescript
  error?: string;
  /** Every message the API reported, when a request failed validation on several counts. */
  validationErrors?: string[];
}
```

**File**: `src/Innoventity.Client/src/app/core/models/innovation.model.ts` (modify)

**Before** (line 153):

```typescript
  pageSize: number;
}
```

**After**:

```typescript
  pageSize: number;
}

/** Partner types an innovation can ask for, under the API's ActorType names. */
export const PARTNER_TYPES = [
  { value: 'RD', label: 'R&D' },
  { value: 'Manufacturing', label: 'Manufacturing' },
  { value: 'SalesMarketing', label: 'Sales & Marketing' },
  { value: 'Investor', label: 'Investor' }
];
```

**Before** (line 137):

```typescript
}

export interface InnovationListItem {
```

**After**:

```typescript
}

export interface SubmitInnovationResponse {
  innovationId: string;
  status: string;
  submittedAt: string;
}

export interface InnovationListItem {
```

**File**: `src/Innoventity.Client/src/app/core/services/innovations.service.spec.ts` (modify)

**Before** (line 314):

```typescript
  });

  describe('listMatchingInnovations', () => {
```

**After**:

```typescript
  });

  describe('submitInnovation', () => {
    it('should PATCH the submit endpoint and return the published state', async () => {
      const promise = service.submitInnovation('id-1');
      const req = httpMock.expectOne('/innovations/id-1/submit');
      expect(req.request.method).toBe('PATCH');
      const published = { innovationId: 'id-1', status: 'Published', submittedAt: '2026-12-28T00:00:00Z' };
      req.flush(published);

      expect(await promise).toEqual({ success: true, data: published });
    });

    it('should return every validation message on 400', async () => {
      const promise = service.submitInnovation('id-1');
      httpMock.expectOne('/innovations/id-1/submit').flush(
        {
          errors: {
            'market.TargetSubsectors': ['At least one target industry is required'],
            'product.ProductDescription': ['Product description is required']
          }
        },
        { status: 400, statusText: 'Bad Request' });

      expect(await promise).toEqual({
        success: false,
        error: 'This draft is not ready to submit yet.',
        validationErrors: ['At least one target industry is required', 'Product description is required']
      });
    });

    it('should cope with a 400 that carries no details', async () => {
      const promise = service.submitInnovation('id-1');
      httpMock.expectOne('/innovations/id-1/submit').flush(null, { status: 400, statusText: 'Bad Request' });

      expect((await promise).validationErrors).toEqual([]);
    });

    it.each([
      [401, 'Please log in to submit this innovation.'],
      [403, 'Only the innovation owner can submit this innovation.'],
      [409, 'This innovation is already published.'],
      [500, 'Failed to submit innovation.']
    ])('should map status %i to a readable message', async (status, message) => {
      const promise = service.submitInnovation('id-1');
      httpMock.expectOne('/innovations/id-1/submit').flush({}, { status, statusText: 'Error' });

      expect(await promise).toEqual({ success: false, error: message });
    });
  });

  describe('listMatchingInnovations', () => {
```

**File**: `src/Innoventity.Client/src/app/core/services/innovations.service.ts` (modify)

**Before** (line 67):

```typescript
          errorMessage = 'Only draft innovations can be edited.';
        }
```

**After**:

```typescript
          errorMessage = 'Only draft innovations can be edited.';
        }
      }
      return { success: false, error: errorMessage };
    }
  }

  /** Publishes a draft. An incomplete draft fails with one validationErrors message per unmet rule. */
  async submitInnovation(id: string): Promise<Result<SubmitInnovationResponse>> {
    try {
      const response = await firstValueFrom(
        this.http.patch<SubmitInnovationResponse>(`${environment.apiBaseUrl}/innovations/${id}/submit`, null)
      );
      return { success: true, data: response };
    } catch (error) {
      let errorMessage = 'Failed to submit innovation.';
      if (error instanceof HttpErrorResponse) {
        if (error.status === 400) {
          const errors = (error.error?.errors ?? {}) as Record<string, string[]>;
          return {
            success: false,
            error: 'This draft is not ready to submit yet.',
            validationErrors: Object.values(errors).flat()
          };
        } else if (error.status === 401) {
          errorMessage = 'Please log in to submit this innovation.';
        } else if (error.status === 403) {
          errorMessage = 'Only the innovation owner can submit this innovation.';
        } else if (error.status === 409) {
          errorMessage = 'This innovation is already published.';
        }
```

**Before** (line 7):

```typescript
  MatchingInnovation,
  CreateInnovationRequest,
```

**After**:

```typescript
  MatchingInnovation,
  SubmitInnovationResponse,
  CreateInnovationRequest,
```

**File**: `src/Innoventity.Client/src/app/features/innovations/innovation-form/innovation-form.component.spec.ts` (modify)

**Before** (line 99):

```typescript
      expect.objectContaining({ title: 'Draft', targetCustomerType: 'B2C', targetSubsectorIds: ['S2'] }));
    expect(router.navigate).toHaveBeenCalledWith(['/innovations', 'id-1']);
```

**After**:

```typescript
      expect.objectContaining({
        title: 'Draft', targetCustomerType: 'B2C', targetSubsectorIds: ['S2'], partnersNeeded: ['RD', 'Investor']
      }));
    expect(router.navigate).toHaveBeenCalledWith(['/innovations', 'id-1']);
  });

  it('should start with no partners selected when the draft names none', async () => {
    service.getInnovationById.mockResolvedValue(
      { success: true, data: { ...draft, collaborationRequirement: { partnersNeeded: null } } });
    await render('id-1');

    expect(component.partnersNeeded).toEqual([]);
```

**Before** (line 92):

```typescript
    await render('id-1');
    expect(picker().componentInstance.selectedIds).toEqual(['S1']);
```

**After**:

```typescript
    await render('id-1');
    expect(picker().componentInstance.selectedIds).toEqual(['S1']);
    expect(component.partnersNeeded).toEqual(['RD', 'Investor']);
```

**Before** (line 72):

```typescript
    expect(service.createInnovation).toHaveBeenCalledWith(
      expect.objectContaining({ title: 'New', targetSubsectorIds: ['S1', 'S2'], relevantMarketSize: undefined }));
```

**After**:

```typescript
    expect(service.createInnovation).toHaveBeenCalledWith(
      expect.objectContaining({
        title: 'New', targetSubsectorIds: ['S1', 'S2'], partnersNeeded: ['Manufacturing'], relevantMarketSize: undefined
      }));
```

**Before** (line 66):

```typescript
    component.title = 'New';
    picker().componentInstance.selectionChange.emit(['S1', 'S2']);
```

**After**:

```typescript
    component.title = 'New';
    component.partnersNeeded = ['Manufacturing'];
    picker().componentInstance.selectionChange.emit(['S1', 'S2']);
```

**Before** (line 29):

```typescript
    market: { targetMarket: 'TM', targetCustomerType: 'B2C', relevantMarketSize: 1, potentialMarketSize: null },
    targetSubsectors: [{ subsectorId: 'S1', name: 'Software' }]
```

**After**:

```typescript
    market: { targetMarket: 'TM', targetCustomerType: 'B2C', relevantMarketSize: 1, potentialMarketSize: null },
    collaborationRequirement: { partnersNeeded: 'RD,Investor' },
    targetSubsectors: [{ subsectorId: 'S1', name: 'Software' }]
```

**File**: `src/Innoventity.Client/src/app/features/innovations/innovation-form/innovation-form.component.ts` (modify)

**Before** (line 145):

```typescript
      potentialMarketSize: this.potentialMarketSize ?? undefined,
      targetSubsectorIds: this.targetSubsectorIds
```

**After**:

```typescript
      potentialMarketSize: this.potentialMarketSize ?? undefined,
      targetSubsectorIds: this.targetSubsectorIds,
      partnersNeeded: this.partnersNeeded
```

**Before** (line 119):

```typescript
        potentialMarketSize: this.potentialMarketSize ?? undefined,
        targetSubsectorIds: this.targetSubsectorIds
```

**After**:

```typescript
        potentialMarketSize: this.potentialMarketSize ?? undefined,
        targetSubsectorIds: this.targetSubsectorIds,
        partnersNeeded: this.partnersNeeded
```

**Before** (line 91):

```typescript
      this.targetSubsectorIds = innovation.targetSubsectors.map(s => s.subsectorId);
    } else {
```

**After**:

```typescript
      this.targetSubsectorIds = innovation.targetSubsectors.map(s => s.subsectorId);
      this.partnersNeeded = innovation.collaborationRequirement.partnersNeeded?.split(',') ?? [];
    } else {
```

**Before** (line 60):

```typescript

  readonly researchCategories = ['Management', 'Engineering', 'NaturalScience'];
  readonly customerTypes = ['B2B', 'B2C', 'B2G'];
```

**After**:

```typescript
  partnersNeeded: string[] = [];

  readonly researchCategories = ['Management', 'Engineering', 'NaturalScience'];
  readonly customerTypes = ['B2B', 'B2C', 'B2G'];
  readonly partnerTypes = PARTNER_TYPES;
```

**Before** (line 12):

```typescript
import { IndustrySubsectorPickerComponent } from '../industry-subsector-picker/industry-subsector-picker.component';
import { InnovationsService } from '../../../core/services/innovations.service';
```

**After**:

```typescript
import { IndustrySubsectorPickerComponent } from '../industry-subsector-picker/industry-subsector-picker.component';
import { PARTNER_TYPES } from '../../../core/models/innovation.model';
import { InnovationsService } from '../../../core/services/innovations.service';
```

**File**: `src/Innoventity.Client/src/app/features/innovations/innovation-form/innovation-form.component.html` (modify)

**Before** (line 82):

```html
          </mat-form-field>

          <h3>Target Industries</h3>
```

**After**:

```html
          </mat-form-field>

          <mat-form-field appearance="outline" class="full-width">
            <mat-label>Partners Needed</mat-label>
            <mat-select [(ngModel)]="partnersNeeded" name="partnersNeeded" multiple>
              @for (type of partnerTypes; track type.value) {
                <mat-option [value]="type.value">{{ type.label }}</mat-option>
              }
            </mat-select>
          </mat-form-field>

          <h3>Target Industries</h3>
```

**File**: `src/Innoventity.Client/src/app/features/innovations/innovation-detail/innovation-detail.component.spec.ts` (modify)

**Before** (line 359):

```typescript
  });

  describe('goBack', () => {
```

**After**:

```typescript
  });

  describe('draft actions', () => {
    const draft: InnovationDetail = { ...mockInnovation, status: 'Draft', submittedAt: null };

    async function render(innovation: InnovationDetail, actorId: string | null): Promise<void> {
      currentUser.mockReturnValue(actorId ? { actorId, fullName: 'x', actorType: 'IdeaGenerator' } : null);
      mockActivatedRoute.snapshot.paramMap.get.mockReturnValue(innovation.id);
      mockInnovationsService.getInnovationById.mockResolvedValue({ success: true, data: innovation });
      fixture = TestBed.createComponent(InnovationDetailComponent);
      component = fixture.componentInstance;
      await component.ngOnInit();
      fixture.detectChanges();
    }

    const button = (label: string): HTMLButtonElement | undefined =>
      Array.from<HTMLButtonElement>(fixture.nativeElement.querySelectorAll('mat-card-actions button'))
        .find(b => b.textContent!.includes(label));

    it.each([
      ['someone else', draft, 'another-actor'],
      ['an unknown user', draft, null],
      ['the owner once it is published', mockInnovation, mockInnovation.ownerId]
    ])('should not offer publication to %s', async (_who, innovation, actorId) => {
      await render(innovation, actorId);

      expect(button('Submit for Publication')).toBeUndefined();
    });

    it('should publish the draft and drop the draft actions', async () => {
      await render(draft, draft.ownerId);
      mockInnovationsService.submitInnovation.mockResolvedValue({
        success: true, data: { innovationId: draft.id, status: 'Published', submittedAt: '2026-12-28T00:00:00Z' }
      });

      await component.submit();
      fixture.detectChanges();

      expect(mockInnovationsService.submitInnovation).toHaveBeenCalledWith(draft.id);
      expect(component.innovation()!.status).toBe('Published');
      expect(button('Submit for Publication')).toBeUndefined();
    });

    it('should list every reason the API gives for refusing, then clear them on the next attempt', async () => {
      await render(draft, draft.ownerId);
      mockInnovationsService.submitInnovation.mockResolvedValueOnce({
        success: false,
        error: 'This draft is not ready to submit yet.',
        validationErrors: ['At least one target industry is required', 'Product description is required']
      });

      button('Submit for Publication')!.click();
      expect(component.submitting()).toBe(true);
      await fixture.whenStable();
      fixture.detectChanges();

      const alert = fixture.nativeElement.querySelector('[role=alert]');
      expect(alert.textContent).toContain('This draft is not ready to submit yet.');
      expect(Array.from<HTMLElement>(alert.querySelectorAll('li')).map(li => li.textContent)).toEqual([
        'At least one target industry is required', 'Product description is required'
      ]);
      expect(component.submitting()).toBe(false);

      mockInnovationsService.submitInnovation.mockResolvedValueOnce({ success: false });
      await component.submit();

      expect(component.submitError()).toBe('Failed to submit innovation.');
      expect(component.submitValidationErrors()).toEqual([]);
    });
  });

  describe('goBack', () => {
```

**Before** (line 87):

```typescript
        { provide: Router, useValue: mockRouter },
        { provide: ActivatedRoute, useValue: mockActivatedRoute }
```

**After**:

```typescript
        { provide: Router, useValue: mockRouter },
        { provide: AuthService, useValue: { currentUser } },
        { provide: ActivatedRoute, useValue: mockActivatedRoute }
```

**Before** (line 64):

```typescript
      getInnovationById: jest.fn(),
      clearError: jest.fn()
```

**After**:

```typescript
      getInnovationById: jest.fn(),
      submitInnovation: jest.fn(),
      clearError: jest.fn()
```

**Before** (line 13):

```typescript
  let mockRouter: jest.Mocked<Router>;
  let mockActivatedRoute: any;
```

**After**:

```typescript
  let mockRouter: jest.Mocked<Router>;
  let mockActivatedRoute: any;
  const currentUser = jest.fn();
```

**Before** (line 4):

```typescript
import { InnovationDetailComponent } from './innovation-detail.component';
import { InnovationsService } from '../../../core/services/innovations.service';
```

**After**:

```typescript
import { InnovationDetailComponent } from './innovation-detail.component';
import { AuthService } from '../../../core/auth/auth.service';
import { InnovationsService } from '../../../core/services/innovations.service';
```

**File**: `src/Innoventity.Client/src/app/features/innovations/innovation-detail/innovation-detail.component.ts` (modify)

**Before** (line 55):

```typescript
  }

  goBack(): void {
```

**After**:

```typescript
  }

  async submit(): Promise<void> {
    this.submitting.set(true);
    this.submitError.set(null);
    this.submitValidationErrors.set([]);

    const innovation = this.innovation()!;
    const result = await this.innovationsService.submitInnovation(innovation.id);

    if (result.success && result.data) {
      this.innovation.set({ ...innovation, status: result.data.status, submittedAt: result.data.submittedAt });
    } else {
      this.submitError.set(result.error ?? 'Failed to submit innovation.');
      this.submitValidationErrors.set(result.validationErrors ?? []);
    }
    this.submitting.set(false);
  }

  goBack(): void {
```

**Before** (line 30):

```typescript

  constructor(
    private route: ActivatedRoute,
    private router: Router,
    private innovationsService: InnovationsService
```

**After**:

```typescript
  submitting = signal(false);
  submitError = signal<string | null>(null);
  submitValidationErrors = signal<string[]>([]);

  /** Only the owner can submit, and only while the innovation is still a draft. */
  isOwnersDraft = computed(() => {
    const innovation = this.innovation();
    return innovation?.status === 'Draft' && innovation.ownerId === this.authService.currentUser()?.actorId;
  });

  constructor(
    private route: ActivatedRoute,
    private router: Router,
    private innovationsService: InnovationsService,
    private authService: AuthService
```

**Before** (line 8):

```typescript
import { MatIconModule } from '@angular/material/icon';
import { InnovationsService } from '../../../core/services/innovations.service';
```

**After**:

```typescript
import { MatIconModule } from '@angular/material/icon';
import { AuthService } from '../../../core/auth/auth.service';
import { InnovationsService } from '../../../core/services/innovations.service';
```

**Before** (line 1):

```typescript
import { Component, OnInit, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
```

**After**:

```typescript
import { Component, OnInit, computed, signal } from '@angular/core';
import { CommonModule } from '@angular/common';
```

**File**: `src/Innoventity.Client/src/app/features/innovations/innovation-detail/innovation-detail.component.html` (modify)

**Before** (line 176):

```html
      </mat-card-content>

      <mat-card-actions>
```

**After**:

```html

        @if (submitError()) {
          <div class="submit-error" role="alert">
            <p>{{ submitError() }}</p>
            @if (submitValidationErrors().length > 0) {
              <ul>
                @for (message of submitValidationErrors(); track message) {
                  <li>{{ message }}</li>
                }
              </ul>
            }
          </div>
        }
      </mat-card-content>

      <mat-card-actions>
        @if (isOwnersDraft()) {
          <button mat-raised-button color="primary" [disabled]="submitting()" (click)="submit()">
            {{ submitting() ? 'Submitting...' : 'Submit for Publication' }}
          </button>
        }
```

**File**: `src/Innoventity.Client/src/app/features/innovations/innovation-detail/innovation-detail.component.scss` (modify)

**Before** (line 233):

```scss
          }
        }
      }
    }
  }
}
```

**After**:

```scss
          }
        }
      }
    }
  }
}

.submit-error {
  margin-top: 1rem;
  color: #b00020;

  ul {
    margin-top: 0.5rem;
    padding-left: 1.25rem;
  }
}
```

**Verification**: `dotnet test --filter CorsTests` passes; its `PATCH` case fails before the `Program.cs` change. `npm test -- innovations.service innovation-detail innovation-form` passes. In the browser, publishing a draft with no target shows "At least one target industry is required".

---

### T052: Add in-app navigation to the new pages

**Requirements**: US1, US3, US4, FR-007, Constitution 1

**Dependencies**: T050, T051

The new pages open only by typing their URL. A main navigation now links to them, and the detail page gets an "Edit Draft" button for the owner.

**File**: `src/Innoventity.Client/src/app/core/navigation/main-nav/main-nav.component.spec.ts` (new)

```typescript
import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { MainNavComponent } from './main-nav.component';
import { AuthService } from '../../auth/auth.service';
import { ActorType, User } from '../../models/user.model';

describe('MainNavComponent', () => {
  let fixture: ComponentFixture<MainNavComponent>;
  const isAuthenticated = signal(false);
  const currentUser = signal<User | null>(null);

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [MainNavComponent],
      providers: [provideRouter([]), { provide: AuthService, useValue: { isAuthenticated, currentUser } }]
    }).compileComponents();
    fixture = TestBed.createComponent(MainNavComponent);
  });

  function renderedPaths(authenticated: boolean, actorType?: ActorType): (string | null)[] {
    isAuthenticated.set(authenticated);
    currentUser.set(actorType ? { actorId: '1', fullName: 'Test', actorType } : null);
    fixture.detectChanges();
    const anchors: HTMLAnchorElement[] = Array.from(fixture.nativeElement.querySelectorAll('nav a'));
    return anchors.map(a => a.getAttribute('href'));
  }

  const partnerPaths = ['/innovations', '/innovations-matching', '/profile/industry-affiliations'];

  it.each([
    [ActorType.IdeaGenerator, ['/innovations', '/innovations/new']],
    [ActorType.Manufacturing, partnerPaths],
    [ActorType.SalesMarketing, partnerPaths],
    [ActorType.RD, partnerPaths],
    [ActorType.Investor, ['/innovations']]
  ])('should offer %s only the pages that type can use', (actorType, paths) => {
    expect(renderedPaths(true, actorType)).toEqual(paths);
  });

  it('should render nothing before sign-in', () => {
    renderedPaths(false);
    expect(fixture.nativeElement.querySelector('nav')).toBeNull();
  });

  it('should cope with a token whose user was never stored', () => {
    expect(renderedPaths(true)).toEqual(['/innovations']);
  });

  it('should follow sign-in and sign-out without a reload', () => {
    expect(renderedPaths(true, ActorType.RD)).toEqual(partnerPaths);
    expect(renderedPaths(false)).toEqual([]);
  });
});
```

**File**: `src/Innoventity.Client/src/app/core/navigation/main-nav/main-nav.component.ts` (new)

```typescript
import { Component, computed } from '@angular/core';
import { RouterLink, RouterLinkActive } from '@angular/router';
import { AuthService } from '../../auth/auth.service';
import { ActorType } from '../../models/user.model';
import { isEligibleForIndustryAffiliation } from '../../services/actor-affiliations.service';

interface NavLink {
  path: string;
  label: string;
}

/**
 * Site-wide navigation. Offers only the pages the signed-in actor's type can use
 * (007-industry-taxonomy US1, US3, US4, FR-007); the API enforces the same rules.
 */
@Component({
  selector: 'app-main-nav',
  standalone: true,
  imports: [RouterLink, RouterLinkActive],
  templateUrl: './main-nav.component.html',
  styleUrl: './main-nav.component.scss'
})
export class MainNavComponent {
  links = computed<NavLink[]>(() => {
    if (!this.authService.isAuthenticated()) {
      return [];
    }

    const user = this.authService.currentUser();
    const links: NavLink[] = [{ path: '/innovations', label: 'Innovations' }];
    if (user?.actorType === ActorType.IdeaGenerator) {
      links.push({ path: '/innovations/new', label: 'New Innovation' });
    }
    if (isEligibleForIndustryAffiliation(user)) {
      links.push(
        { path: '/innovations-matching', label: 'Matching Innovations' },
        { path: '/profile/industry-affiliations', label: 'Industry Affiliations' }
      );
    }
    return links;
  });

  constructor(private authService: AuthService) {}
}
```

**File**: `src/Innoventity.Client/src/app/core/navigation/main-nav/main-nav.component.html` (new)

```html
@if (links().length > 0) {
  <nav aria-label="Main">
    @for (link of links(); track link.path) {
      <a
        [routerLink]="link.path"
        routerLinkActive="active"
        [routerLinkActiveOptions]="{ exact: true }"
        ariaCurrentWhenActive="page">{{ link.label }}</a>
    }
  </nav>
}
```

**File**: `src/Innoventity.Client/src/app/core/navigation/main-nav/main-nav.component.scss` (new)

```scss
nav {
  display: flex;
  flex-wrap: wrap;
  gap: 0.25rem 1.5rem;
  padding: 0.75rem 1.5rem;
  border-bottom: 1px solid rgba(0, 0, 0, 0.12);
}

a {
  padding: 0.25rem 0;
  color: rgba(0, 0, 0, 0.7);
  text-decoration: none;
  border-bottom: 2px solid transparent;

  &:hover,
  &.active {
    color: var(--mat-sys-primary);
  }

  &.active {
    border-bottom-color: currentColor;
  }
}
```

**File**: `src/Innoventity.Client/src/app/app.component.spec.ts` (modify)

**Before** (line 23):

```typescript
  it('should render router outlet', () => {
    const fixture = TestBed.createComponent(AppComponent);
    fixture.detectChanges();
    const compiled = fixture.nativeElement as HTMLElement;
```

**After**:

```typescript
  it('should render the main navigation and the router outlet', () => {
    const fixture = TestBed.createComponent(AppComponent);
    fixture.detectChanges();
    const compiled = fixture.nativeElement as HTMLElement;
    expect(compiled.querySelector('app-main-nav')).not.toBeNull();
```

**Before** (line 7):

```typescript
      imports: [AppComponent],
    }).compileComponents();
```

**After**:

```typescript
      imports: [AppComponent],
      providers: [provideRouter([]), provideHttpClient()]
    }).compileComponents();
```

**Before** (line 1):

```typescript
import { TestBed } from '@angular/core/testing';
import { AppComponent } from './app.component';
```

**After**:

```typescript
import { provideHttpClient } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AppComponent } from './app.component';
```

**File**: `src/Innoventity.Client/src/app/app.component.ts` (modify)

**Before** (line 3):

```typescript

@Component({
  selector: 'app-root',
  imports: [RouterOutlet],
```

**After**:

```typescript
import { MainNavComponent } from './core/navigation/main-nav/main-nav.component';

@Component({
  selector: 'app-root',
  imports: [RouterOutlet, MainNavComponent],
```

**File**: `src/Innoventity.Client/src/app/app.component.html` (modify)

**Replace entire file**:

```html
<app-main-nav />
<router-outlet />
```

**File**: `src/Innoventity.Client/src/app/features/innovations/innovation-detail/innovation-detail.component.spec.ts` (modify)

**Before** (line 381):

```typescript

    it.each([
      ['someone else', draft, 'another-actor'],
      ['an unknown user', draft, null],
      ['the owner once it is published', mockInnovation, mockInnovation.ownerId]
    ])('should not offer publication to %s', async (_who, innovation, actorId) => {
      await render(innovation, actorId);

      expect(button('Submit for Publication')).toBeUndefined();
```

**After**:

```typescript

    it('should let the owner of a draft edit it', async () => {
      await render(draft, draft.ownerId);

      button('Edit Draft')!.click();

      expect(mockRouter.navigate).toHaveBeenCalledWith(['/innovations', draft.id, 'edit']);
    });

    it.each([
      ['someone else', draft, 'another-actor'],
      ['an unknown user', draft, null],
      ['the owner once it is published', mockInnovation, mockInnovation.ownerId]
    ])('should offer neither action to %s', async (_who, innovation, actorId) => {
      await render(innovation, actorId);

      expect(button('Edit Draft')).toBeUndefined();
      expect(button('Submit for Publication')).toBeUndefined();
```

**File**: `src/Innoventity.Client/src/app/features/innovations/innovation-detail/innovation-detail.component.ts` (modify)

**Before** (line 66):

```typescript
  }

  async submit(): Promise<void> {
```

**After**:

```typescript
  }

  edit(): void {
    this.router.navigate(['/innovations', this.innovation()!.id, 'edit']);
  }

  async submit(): Promise<void> {
```

**Before** (line 34):

```typescript

  /** Only the owner can submit, and only while the innovation is still a draft. */
  isOwnersDraft = computed(() => {
```

**After**:

```typescript

  /** Only the owner can edit or submit, and only while the innovation is still a draft. */
  isOwnersDraft = computed(() => {
```

**File**: `src/Innoventity.Client/src/app/features/innovations/innovation-detail/innovation-detail.component.html` (modify)

**Before** (line 195):

```html
          </button>
        }
```

**After**:

```html
          </button>
          <button mat-button [disabled]="submitting()" (click)="edit()">
            <mat-icon>edit</mat-icon>
            Edit Draft
          </button>
        }
```

**Verification**: `npm test -- main-nav app.component innovation-detail` passes. Signed in as an idea owner you see "New Innovation" and no affiliation links. Signed in as an R&D, Manufacturing or Sales/Marketing partner you see "Matching Innovations" and "Industry Affiliations". An Investor sees only "Innovations". Signed out, there is no navigation.

---

### T053: Make every filtered match reachable

**Requirements**: SC-002; plan.md performance goals; `contracts/industry-taxonomy.openapi.yaml`

**Dependencies**: T033, T036

The list shows only the first 20 matches. It now has pages that keep the active filter. On the API side, innovations submitted at the same moment had no fixed order, so one could repeat or go missing between pages; the ID now breaks the tie.

**File**: `tests/Innoventity.API.Tests/Integration/Features/Innovations/ListInnovationsTests.cs` (modify)

**Before** (line 428):

```csharp
    }

    /// <summary>FR-008: matching returns published innovations whose target Subsectors intersect the actor's affiliations.</summary>
```

**After**:

```csharp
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

    /// <summary>FR-008: matching returns published innovations whose target Subsectors intersect the actor's affiliations.</summary>
```

**File**: `src/Innoventity.API/Features/Innovations/ListInnovations.cs` (modify)

**Before** (line 107):

```csharp
        .Produces<ListInnovationsResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status401Unauthorized);
```

**After**:

```csharp
        .Produces<ListInnovationsResponse>(StatusCodes.Status200OK)
        .ProducesValidationProblem()
        .ProducesProblem(StatusCodes.Status401Unauthorized);
```

**Before** (line 63):

```csharp
                .OrderByDescending(i => i.SubmittedAt) // Most recent first
                .Skip(skip)
```

**After**:

```csharp
                .OrderByDescending(i => i.SubmittedAt) // Most recent first
                .ThenBy(i => i.Id) // Unique tie-breaker: no innovation is repeated or skipped between pages (SC-002)
                .Skip(skip)
```

**Before** (line 25):

```csharp
        {
            // Start with base query: only Published innovations (not Drafts)
```

**After**:

```csharp
        {
            // The contract gives both parameters a minimum of 1 (contracts/industry-taxonomy.openapi.yaml)
            var pagingErrors = new Dictionary<string, string[]>();
            if (page < 1)
            {
                pagingErrors["page"] = ["page must be 1 or greater."];
            }
            if (pageSize < 1)
            {
                pagingErrors["pageSize"] = ["pageSize must be 1 or greater."];
            }
            if (pagingErrors.Count > 0)
            {
                return Results.ValidationProblem(pagingErrors);
            }

            // Start with base query: only Published innovations (not Drafts)
```

**File**: `src/Innoventity.Client/src/app/features/innovations/innovations-list/innovations-list.component.spec.ts` (modify)

**Before** (line 279):

```typescript
    });
  });
});
```

**After**:

```typescript
    });
  });

  describe('paging', () => {
    const technology = { id: 'IND04', name: 'Technology' };
    const manyMatches = { success: true, data: { ...mockListResponse, totalCount: 45 } };
    const paginator = () => fixture.nativeElement.querySelector('mat-paginator');
    const nextButton = (): HTMLButtonElement =>
      fixture.nativeElement.querySelector('button.mat-mdc-paginator-navigation-next');

    async function render(response: unknown): Promise<void> {
      mockInnovationsService.listInnovations.mockResolvedValue(response);
      fixture = TestBed.createComponent(InnovationsListComponent);
      component = fixture.componentInstance;
      fixture.detectChanges();
      await fixture.whenStable();
      fixture.detectChanges();
    }

    it('should reach the later matches of a filter, keeping the filter', async () => {
      await render(manyMatches);
      await component.onFilterNodeSelected(technology);
      fixture.detectChanges();

      nextButton().click();
      await fixture.whenStable();
      fixture.detectChanges();

      expect(mockInnovationsService.listInnovations)
        .toHaveBeenLastCalledWith({ taxonomyNodeId: 'IND04', page: 2, pageSize: 20 });
      expect(paginator().textContent).toContain('21 – 40 of 45');
    });

    it('should return to the first page when the filter changes', async () => {
      await render(manyMatches);
      await component.onPageChange({ pageIndex: 2, pageSize: 20, length: 45 });
      expect(component.page()).toBe(3);

      await component.onFilterNodeSelected(technology);

      expect(mockInnovationsService.listInnovations)
        .toHaveBeenLastCalledWith({ taxonomyNodeId: 'IND04', page: 1, pageSize: 20 });
    });

    it('should offer no pages when everything fits on one', async () => {
      await render({ success: true, data: mockListResponse });

      expect(paginator()).toBeNull();
    });

    it('should ignore a slow response for a page that has since been left', async () => {
      await render(manyMatches);
      let resolveSlow!: (value: unknown) => void;
      mockInnovationsService.listInnovations.mockReturnValueOnce(new Promise(r => (resolveSlow = r)));
      const slow = component.onPageChange({ pageIndex: 1, pageSize: 20, length: 45 });
      await component.onPageChange({ pageIndex: 0, pageSize: 20, length: 45 });

      resolveSlow({ success: true, data: { ...mockListResponse, items: [], totalCount: 0 } });
      await slow;

      expect(component.innovations()).toHaveLength(2);
    });
  });
});
```

**Before** (line 254):

```typescript

      expect(mockInnovationsService.listInnovations).toHaveBeenLastCalledWith({ taxonomyNodeId: undefined });
      expect(component.activeFilter()).toBeNull();
```

**After**:

```typescript

      expect(mockInnovationsService.listInnovations).toHaveBeenLastCalledWith({ taxonomyNodeId: undefined, page: 1, pageSize: 20 });
      expect(component.activeFilter()).toBeNull();
```

**Before** (line 242):

```typescript

      expect(mockInnovationsService.listInnovations).toHaveBeenLastCalledWith({ taxonomyNodeId: 'IND04' });
      expect(component.showFilterPicker()).toBe(false);
```

**After**:

```typescript

      expect(mockInnovationsService.listInnovations).toHaveBeenLastCalledWith({ taxonomyNodeId: 'IND04', page: 1, pageSize: 20 });
      expect(component.showFilterPicker()).toBe(false);
```

**File**: `src/Innoventity.Client/src/app/features/innovations/innovations-list/innovations-list.component.ts` (modify)

**Before** (line 79):

```typescript
  }

  viewDetail(innovationId: string): void {
```

**After**:

```typescript
  }

  /** Loads another page of the same results; the active filter stays in force. */
  async onPageChange(event: PageEvent): Promise<void> {
    this.page.set(event.pageIndex + 1);
    await this.reload();
  }

  viewDetail(innovationId: string): void {
```

**Before** (line 54):

```typescript
    const filter = this.activeFilter();
    const result = await this.innovationsService.listInnovations({ taxonomyNodeId: filter?.id });

    // The filter changed while this request was in flight; the newer request owns the view.
    if (filter !== this.activeFilter()) {
```

**After**:

```typescript
    const request = ++this.latestRequest;
    const result = await this.innovationsService.listInnovations({
      taxonomyNodeId: this.activeFilter()?.id,
      page: this.page(),
      pageSize: this.pageSize
    });

    // The filter or page changed while this request was in flight; the newer request owns the view.
    if (request !== this.latestRequest) {
```

**Before** (line 47):

```typescript
    this.activeFilter.set(filter);
    this.loading.set(true);
```

**After**:

```typescript
    this.activeFilter.set(filter);
    this.page.set(1);
    await this.reload();
  }

  private async reload(): Promise<void> {
    this.loading.set(true);
```

**Before** (line 35):

```typescript
  showFilterPicker = signal(false);

  constructor(
```

**After**:

```typescript
  showFilterPicker = signal(false);

  readonly pageSize = 20;
  /** 1-based, like the API's page parameter. */
  page = signal(1);
  private latestRequest = 0;

  constructor(
```

**Before** (line 23):

```typescript
    MatIconModule,
    IndustrySubsectorPickerComponent
```

**After**:

```typescript
    MatIconModule,
    MatPaginatorModule,
    IndustrySubsectorPickerComponent
```

**Before** (line 8):

```typescript
import { MatIconModule } from '@angular/material/icon';
import { InnovationsService } from '../../../core/services/innovations.service';
```

**After**:

```typescript
import { MatIconModule } from '@angular/material/icon';
import { MatPaginatorModule, PageEvent } from '@angular/material/paginator';
import { InnovationsService } from '../../../core/services/innovations.service';
```

**File**: `src/Innoventity.Client/src/app/features/innovations/innovations-list/innovations-list.component.html` (modify)

**Before** (line 105):

```html
      </div>
    }
  }
```

**After**:

```html
      </div>
    }

    @if (totalCount() > pageSize) {
      <mat-paginator
        aria-label="Pages of innovations"
        [length]="totalCount()"
        [pageSize]="pageSize"
        [pageIndex]="page() - 1"
        [hidePageSize]="true"
        (page)="onPageChange($event)">
      </mat-paginator>
    }
  }
```

**Verification**: `dotnet test --filter ListInnovationsTests` and `npm test -- innovations-list` pass. Before the change, the four paging-limit cases and the tie-break test fail in the API, and the paging tests fail in the client. `GET /innovations?page=0` returns 400 and names `page`.

---

### T054: Stop `Disable()` succeeding when references were not loaded

**Requirements**: FR-009

**Dependencies**: T007, T008, T009, T010, T011, T014

`Disable()` counted loaded navigations, so a referenced node fetched without its references could be disabled. The caller must now supply the usage, and the only code that produces it asks the database. The four levels share this rule through a new `TaxonomyNode` base class.

**File**: `tests/Innoventity.API.Tests/Integration/Features/Industries/TaxonomyNodeGuardTests.cs` (modify)

**Replace entire file**:

```csharp
using Innoventity.API.Domain.Entities;
using Innoventity.API.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Innoventity.API.Tests.Integration.Features.Industries;

/// <summary>
/// FR-009: a taxonomy node at any level cannot be disabled while an Innovation
/// targets, or an Actor is affiliated with, a Subsector in its branch. The rule belongs to the
/// domain model (TaxonomyNode), not solely to EF's DeleteBehavior.Restrict.
/// Every node here is fetched without includes: a caller that forgets to load the references
/// must still be refused.
/// </summary>
public class TaxonomyNodeGuardTests : IDisposable
{
    private const string LeafId = "IND04-SS01-SC01-SB03";

    private readonly DbContextOptions<AppDbContext> _options = new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase($"TestDb_TaxonomyGuard_{Guid.NewGuid()}")
        .Options;

    private readonly AppDbContext _context;

    public TaxonomyNodeGuardTests()
    {
        _context = new AppDbContext(_options);
        _context.Database.EnsureCreated(); // applies the HasData taxonomy seed
        _context.ChangeTracker.Clear();
    }

    public void Dispose()
    {
        _context.Database.EnsureDeleted();
        _context.Dispose();
    }

    /// <summary>The leaf and each of its ancestors, against both kinds of reference.</summary>
    public static TheoryData<string, bool> EveryLevelAndReferenceKind()
    {
        var data = new TheoryData<string, bool>();
        foreach (var nodeId in new[] { "IND04", "IND04-SS01", "IND04-SS01-SC01", LeafId })
        {
            data.Add(nodeId, true);
            data.Add(nodeId, false);
        }
        return data;
    }

    private async Task ReferenceLeafAsync(bool byInnovation)
    {
        // A separate context, so the context under test never sees the reference being made.
        await using var context = new AppDbContext(_options);
        var leaf = await context.IndustrySubsectors.SingleAsync(s => s.Id == LeafId);
        var actor = new Actor(Guid.NewGuid())
        {
            Email = "guard-test@innoventity.dev",
            FirstName = "Guard",
            LastName = "Tester",
            ActorType = byInnovation ? ActorType.IdeaGenerator : ActorType.Manufacturing,
            PasswordHash = "hash",
            PasswordSalt = "salt"
        };
        context.Actors.Add(actor);

        if (byInnovation)
        {
            context.Innovations.Add(BuildInnovation(actor.Id, leaf));
        }
        else
        {
            actor.AffiliatedSubsectors.Add(leaf);
        }
        await context.SaveChangesAsync();
    }

    private static Innovation BuildInnovation(Guid ownerId, IndustrySubsector target) => new(Guid.NewGuid())
    {
        IdeaToken = Guid.NewGuid(),
        OwnerId = ownerId,
        IdeaSummary = new IdeaSummary
        {
            Title = "Guard Test Innovation",
            ProductType = "Test",
            ResearchBackground = "Background",
            ResearchCategory = ResearchCategory.Engineering,
            IprStatus = "None"
        },
        Product = new Product
        {
            ProductDescription = "d", TechnologyDescription = "d", ProductAdvantages = "d",
            DevelopmentPhase = "d", DevelopmentProcess = "d", TargetBeneficiaries = "d",
            ProductKeywords = "d", AdvantageKeywords = "d"
        },
        Market = new Market { TargetMarket = "m", TargetCustomerBase = "m", TargetCustomerType = "B2B" },
        CollaborationRequirement = new CollaborationRequirement { PartnersNeeded = "RD" },
        Status = InnovationStatus.Draft,
        CreatedAt = DateTimeOffset.UtcNow,
        TargetSubsectors = new List<IndustrySubsector> { target }
    };

    private async Task<TaxonomyNode> FetchWithoutIncludesAsync(string nodeId) =>
        (TaxonomyNode?)await _context.Industries.FindAsync(nodeId)
        ?? (TaxonomyNode?)await _context.IndustrySuperSectors.FindAsync(nodeId)
        ?? (TaxonomyNode?)await _context.IndustrySectors.FindAsync(nodeId)
        ?? await _context.IndustrySubsectors.SingleAsync(s => s.Id == nodeId);

    [Theory]
    [MemberData(nameof(EveryLevelAndReferenceKind))]
    public async Task Disable_NodeInUse_Throws(string nodeId, bool byInnovation)
    {
        await ReferenceLeafAsync(byInnovation);
        var node = await FetchWithoutIncludesAsync(nodeId);
        var usage = await _context.GetTaxonomyNodeUsageAsync(nodeId);

        var exception = Assert.Throws<InvalidOperationException>(() => node.Disable(usage));

        Assert.Contains($"Cannot disable '{node.Name}' ({nodeId}): it is in use", exception.Message);
        Assert.True(node.IsEnabled);
    }

    [Theory]
    [InlineData("IND05")]
    [InlineData("IND05-SS01")]
    [InlineData("IND05-SS01-SC01")]
    [InlineData("IND05-SS01-SC01-SB01")]
    public async Task Disable_NodeInAnUnreferencedBranch_Succeeds(string nodeId)
    {
        await ReferenceLeafAsync(byInnovation: true); // a reference in another branch must not block this one
        var node = await FetchWithoutIncludesAsync(nodeId);

        node.Disable(await _context.GetTaxonomyNodeUsageAsync(nodeId));
        await _context.SaveChangesAsync();

        _context.ChangeTracker.Clear();
        Assert.False((await FetchWithoutIncludesAsync(nodeId)).IsEnabled);
    }
}
```

**File**: `tests/Innoventity.API.Tests/Unit/Domain/Entities/IndustryTests.cs` (modify)

**Before** (line 65):

```csharp
    [Fact]
    public void FourLevelChain_Should_LinkViaExplicitForeignKeys()
```

**After**:

```csharp
    [Fact]
    public void Disable_Should_Refuse_A_Referenced_Node()
    {
        var industry = new Industry("IND01") { Name = "Oil & Gas" };
        var inUse = new TaxonomyNodeUsage("IND01", IsReferenced: true);

        Assert.Throws<InvalidOperationException>(() => industry.Disable(inUse));
        Assert.True(industry.IsEnabled);
    }

    [Fact]
    public void Disable_Should_Refuse_Usage_Read_For_A_Different_Node()
    {
        var industry = new Industry("IND01") { Name = "Oil & Gas" };

        var exception = Assert.Throws<ArgumentException>(
            () => industry.Disable(new TaxonomyNodeUsage("IND02", IsReferenced: false)));

        Assert.Contains("Usage of 'IND02' was supplied for node 'IND01'.", exception.Message);
        Assert.True(industry.IsEnabled);
    }

    [Fact]
    public void FourLevelChain_Should_LinkViaExplicitForeignKeys()
```

**File**: `src/Innoventity.API/Domain/Entities/TaxonomyNode.cs` (new)

```csharp
using System.ComponentModel.DataAnnotations;
using Innoventity.API.Domain.Common;

namespace Innoventity.API.Domain.Entities;

/// <summary>
/// What the four taxonomy levels share: a name, an enabled flag, and the FR-009 rule that a
/// node in use cannot be disabled. Not an EF entity itself; each level keeps
/// its own table.
/// </summary>
public abstract class TaxonomyNode : EntityBase<string>
{
    protected TaxonomyNode() : base()
    {
    }

    protected TaxonomyNode(string id) : base(id)
    {
    }

    [Required]
    [MaxLength(200)]
    public required string Name { get; set; }

    /// <summary>
    /// Enabled by default. Init-only: after construction, <see cref="Disable"/> is the only
    /// way to turn a node off, so the FR-009 guard cannot be bypassed.
    /// </summary>
    public bool IsEnabled { get => _isEnabled; init => _isEnabled = value; }
    private bool _isEnabled = true;

    /// <summary>
    /// Disables this node unless it is in use (FR-009). The caller has to supply the usage,
    /// read with <c>AppDbContext.GetTaxonomyNodeUsageAsync</c>, so navigations that were never
    /// loaded cannot be mistaken for "unreferenced".
    /// </summary>
    public void Disable(TaxonomyNodeUsage usage)
    {
        EnsureNotInUse("disable", usage);
        _isEnabled = false;
    }

    private void EnsureNotInUse(string action, TaxonomyNodeUsage usage)
    {
        if (usage.NodeId != Id)
        {
            throw new ArgumentException($"Usage of '{usage.NodeId}' was supplied for node '{Id}'.", nameof(usage));
        }

        if (usage.IsReferenced)
        {
            throw new InvalidOperationException(
                $"Cannot {action} '{Name}' ({Id}): it is in use by at least one Innovation's target Subsectors or Actor's affiliations.");
        }
    }
}

/// <summary>Whether anything references a taxonomy node, directly or through a descendant Subsector.</summary>
/// <param name="NodeId">The node, at any level, that was checked</param>
/// <param name="IsReferenced">True if an Innovation targets, or an Actor is affiliated with, any Subsector in its branch</param>
public sealed record TaxonomyNodeUsage(string NodeId, bool IsReferenced);
```

**File**: `src/Innoventity.API/Domain/Entities/Industry.cs` (modify)

**Replace entire file**:

```csharp
namespace Innoventity.API.Domain.Entities;

/// <summary>
/// Top-level industry classification node; root of the 4-level taxonomy hierarchy
/// (Industry -&gt; IndustrySuperSector -&gt; IndustrySector -&gt; IndustrySubsector) (007-industry-taxonomy FR-001).
/// Inherits identity-based equality from EntityBase&lt;string&gt; (R9.1).
/// </summary>
public class Industry : TaxonomyNode
{
    public Industry() : base()
    {
    }

    public Industry(string id) : base(id)
    {
    }

    /// <summary>
    /// Zero or more child Supersectors.
    /// </summary>
    public ICollection<IndustrySuperSector> SuperSectors { get; set; } = new List<IndustrySuperSector>();
}
```

**File**: `src/Innoventity.API/Domain/Entities/IndustrySuperSector.cs` (modify)

**Replace entire file**:

```csharp
using System.ComponentModel.DataAnnotations;

namespace Innoventity.API.Domain.Entities;

/// <summary>
/// Second-level taxonomy node; belongs to exactly one Industry (007-industry-taxonomy FR-001).
/// </summary>
public class IndustrySuperSector : TaxonomyNode
{
    public IndustrySuperSector() : base()
    {
    }

    public IndustrySuperSector(string id) : base(id)
    {
    }

    [Required]
    public required string IndustryId { get; set; }

    public Industry? Industry { get; set; }

    public ICollection<IndustrySector> Sectors { get; set; } = new List<IndustrySector>();
}
```

**File**: `src/Innoventity.API/Domain/Entities/IndustrySector.cs` (modify)

**Replace entire file**:

```csharp
using System.ComponentModel.DataAnnotations;

namespace Innoventity.API.Domain.Entities;

/// <summary>
/// Third-level taxonomy node; belongs to exactly one Supersector (007-industry-taxonomy FR-001).
/// </summary>
public class IndustrySector : TaxonomyNode
{
    public IndustrySector() : base()
    {
    }

    public IndustrySector(string id) : base(id)
    {
    }

    [Required]
    public required string SuperSectorId { get; set; }

    public IndustrySuperSector? SuperSector { get; set; }

    public ICollection<IndustrySubsector> Subsectors { get; set; } = new List<IndustrySubsector>();
}
```

**File**: `src/Innoventity.API/Domain/Entities/IndustrySubsector.cs` (modify)

**Replace entire file**:

```csharp
using System.ComponentModel.DataAnnotations;

namespace Innoventity.API.Domain.Entities;

/// <summary>
/// Leaf-level taxonomy node targeted by Innovations and declared by Actors
/// (007-industry-taxonomy FR-001, FR-002, FR-006). Belongs to exactly one Sector.
/// </summary>
public class IndustrySubsector : TaxonomyNode
{
    public IndustrySubsector() : base()
    {
    }

    public IndustrySubsector(string id) : base(id)
    {
    }

    [Required]
    public required string SectorId { get; set; }

    public IndustrySector? Sector { get; set; }

    /// <summary>
    /// Inverse navigation: Innovations whose target Subsectors include this node.
    /// Populated only when explicitly included.
    /// </summary>
    public ICollection<Innovation> TargetingInnovations { get; set; } = new List<Innovation>();

    /// <summary>
    /// Inverse navigation: Actors whose affiliations include this node.
    /// Populated only when explicitly included.
    /// </summary>
    public ICollection<Actor> AffiliatedActors { get; set; } = new List<Actor>();
}
```

**File**: `src/Innoventity.API/Infrastructure/Persistence/AppDbContext.cs` (modify)

**Before** (line 40):

```csharp
    /// </summary>
    public DbSet<FormalResponse> FormalResponses => Set<FormalResponse>();
```

**After**:

```csharp
    /// </summary>
    public DbSet<FormalResponse> FormalResponses => Set<FormalResponse>();

    /// <summary>
    /// Reads from the database whether a taxonomy node, at any level, is in use (FR-009).
    /// </summary>
    public async Task<TaxonomyNodeUsage> GetTaxonomyNodeUsageAsync(
        string nodeId, CancellationToken cancellationToken = default) =>
        new(nodeId, await ReferencedSubsectorsIn(nodeId).AnyAsync(cancellationToken));

    /// <summary>Subsectors at or below the node that an Innovation targets or an Actor is affiliated with.</summary>
    private IQueryable<IndustrySubsector> ReferencedSubsectorsIn(string nodeId) =>
        IndustrySubsectors
            .Where(s =>
                s.Id == nodeId ||
                s.SectorId == nodeId ||
                s.Sector!.SuperSectorId == nodeId ||
                s.Sector!.SuperSector!.IndustryId == nodeId)
            .Where(s => s.TargetingInnovations.Any() || s.AffiliatedActors.Any());
```

**File**: `tests/Innoventity.API.Tests/Integration/Features/Industries/GetIndustriesTests.cs` (modify)

**Before** (line 155):

```csharp
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            (await context.Set<IndustrySubsector>().SingleAsync(s => s.Name == "Pipelines")).Disable();
```

**After**:

```csharp
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var pipelines = await context.Set<IndustrySubsector>().SingleAsync(s => s.Name == "Pipelines");
            pipelines.Disable(await context.GetTaxonomyNodeUsageAsync(pipelines.Id));
```

**Verification**: `dotnet test --filter "TaxonomyNodeGuardTests|IndustryTests|GetIndustriesTests"` passes. The new tests do not compile until `TaxonomyNode` exists. They fetch each node without any includes. `dotnet ef migrations has-pending-model-changes` (run with an EF tool version that matches the project) reports no changes.

---

### T055: Guard deletion of a referenced taxonomy node in the domain model

**Requirements**: FR-009, T007

**Dependencies**: T054

Only the database stopped the deletion of a node in use, with an error that does not say why. `AppDbContext` now checks every taxonomy node it is about to delete. EF would otherwise report its own relationship error first, so cascade handling is moved to the save.

**File**: `tests/Innoventity.API.Tests/Integration/Features/Industries/TaxonomyNodeGuardTests.cs` (modify)

**Before** (line 135):

```csharp
        Assert.False((await FetchWithoutIncludesAsync(nodeId)).IsEnabled);
    }
}
```

**After**:

```csharp
        Assert.False((await FetchWithoutIncludesAsync(nodeId)).IsEnabled);
    }

    [Fact]
    public async Task Delete_UnreferencedSubsector_Succeeds()
    {
        const string nodeId = "IND05-SS01-SC01-SB01";
        _context.Remove(await FetchWithoutIncludesAsync(nodeId));

        await _context.SaveChangesAsync();

        Assert.False(await _context.IndustrySubsectors.AnyAsync(s => s.Id == nodeId));
    }
}
```

**Before** (line 121):

```csharp
    [Theory]
    [InlineData("IND05")]
```

**After**:

```csharp
    [Theory]
    [MemberData(nameof(EveryLevelAndReferenceKind))]
    public async Task Delete_NodeInUse_Throws(string nodeId, bool byInnovation)
    {
        await ReferenceLeafAsync(byInnovation);
        var node = await FetchWithoutIncludesAsync(nodeId);
        _context.Remove(node);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => _context.SaveChangesAsync());

        Assert.Contains($"Cannot delete '{node.Name}' ({nodeId}): it is in use", exception.Message);
    }

    [Fact]
    public async Task Delete_NodeInUse_ThroughSynchronousSave_Throws()
    {
        await ReferenceLeafAsync(byInnovation: true);
        _context.Remove(await FetchWithoutIncludesAsync(LeafId));

        var exception = Assert.Throws<InvalidOperationException>(() => _context.SaveChanges());

        Assert.Contains("it is in use", exception.Message);
    }

    /// <summary>With the references tracked, EF has an opinion of its own; the domain message must still win.</summary>
    [Fact]
    public async Task Delete_NodeInUse_WithReferencesLoaded_ThrowsTheSameMessage()
    {
        await ReferenceLeafAsync(byInnovation: true);
        var leaf = await _context.IndustrySubsectors
            .Include(s => s.TargetingInnovations)
            .SingleAsync(s => s.Id == LeafId);
        _context.Remove(leaf);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => _context.SaveChangesAsync());

        Assert.Contains("it is in use", exception.Message);
    }

    [Theory]
    [InlineData("IND05")]
```

**Before** (line 7):

```csharp
/// <summary>
/// FR-009: a taxonomy node at any level cannot be disabled while an Innovation
```

**After**:

```csharp
/// <summary>
/// FR-009: a taxonomy node at any level can be neither disabled nor deleted while an Innovation
```

**File**: `tests/Innoventity.API.Tests/Unit/Domain/Entities/IndustryTests.cs` (modify)

**Before** (line 71):

```csharp
        Assert.Throws<InvalidOperationException>(() => industry.Disable(inUse));
        Assert.True(industry.IsEnabled);
```

**After**:

```csharp
        Assert.Throws<InvalidOperationException>(() => industry.Disable(inUse));
        Assert.Throws<InvalidOperationException>(() => industry.EnsureDeletable(inUse));
        Assert.True(industry.IsEnabled);
```

**Before** (line 65):

```csharp
    [Fact]
    public void Disable_Should_Refuse_A_Referenced_Node()
```

**After**:

```csharp
    [Fact]
    public void Disable_And_EnsureDeletable_Should_Refuse_A_Referenced_Node()
```

**File**: `src/Innoventity.API/Domain/Entities/TaxonomyNode.cs` (modify)

**Before** (line 41):

```csharp
    }

    private void EnsureNotInUse(string action, TaxonomyNodeUsage usage)
```

**After**:

```csharp
    }

    /// <summary>
    /// Throws if this node is in use (FR-009). AppDbContext calls this for every taxonomy node
    /// it is about to delete, whoever asked for the deletion.
    /// </summary>
    public void EnsureDeletable(TaxonomyNodeUsage usage) => EnsureNotInUse("delete", usage);

    private void EnsureNotInUse(string action, TaxonomyNodeUsage usage)
```

**Before** (line 7):

```csharp
/// What the four taxonomy levels share: a name, an enabled flag, and the FR-009 rule that a
/// node in use cannot be disabled. Not an EF entity itself; each level keeps
```

**After**:

```csharp
/// What the four taxonomy levels share: a name, an enabled flag, and the FR-009 rule that a
/// node in use can be neither disabled nor deleted. Not an EF entity itself; each level keeps
```

**File**: `src/Innoventity.API/Infrastructure/Persistence/AppDbContext.cs` (modify)

**Before** (line 47):

```csharp
        string nodeId, CancellationToken cancellationToken = default) =>
        new(nodeId, await ReferencedSubsectorsIn(nodeId).AnyAsync(cancellationToken));
```

**After**:

```csharp
        string nodeId, CancellationToken cancellationToken = default) =>
        new(nodeId, await ReferencedSubsectorsIn(nodeId).AnyAsync(cancellationToken));

    /// <summary>Every save passes through here or the async overload, so no caller can delete a node in use.</summary>
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        foreach (var node in TaxonomyNodesToDelete())
        {
            node.EnsureDeletable(new TaxonomyNodeUsage(node.Id, ReferencedSubsectorsIn(node.Id).Any()));
        }

        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    /// <inheritdoc cref="SaveChanges(bool)"/>
    public override async Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        foreach (var node in TaxonomyNodesToDelete())
        {
            node.EnsureDeletable(await GetTaxonomyNodeUsageAsync(node.Id, cancellationToken));
        }

        return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private List<TaxonomyNode> TaxonomyNodesToDelete() =>
        ChangeTracker.Entries<TaxonomyNode>()
            .Where(entry => entry.State == EntityState.Deleted)
            .Select(entry => entry.Entity)
            .ToList();
```

**Before** (line 9):

```csharp
        : base(options)
    {
    }
```

**After**:

```csharp
        : base(options)
    {
        // Leave EF's own "association has been severed" check until SaveChanges, so that deleting a
        // taxonomy node that is in use always fails with the domain model's message (FR-009).
        ChangeTracker.CascadeDeleteTiming = CascadeTiming.OnSaveChanges;
    }
```

**Before** (line 1):

```csharp
using Innoventity.API.Domain.Entities;
using Microsoft.EntityFrameworkCore;
```

**After**:

```csharp
using Innoventity.API.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
```

**Verification**: `dotnet test --filter "TaxonomyNodeGuardTests|IndustryTests"` passes: all four levels, for Innovation and Actor references, and the synchronous save too. The new tests do not compile until `EnsureDeletable` exists.

---

### T057: Reject a Subsector whose branch is disabled

**Requirements**: FR-009, Edge Case 1

**Dependencies**: T025, T038

The lookup checked only the Subsector itself, so a leaf under a disabled Sector, Supersector or Industry was still accepted although the picker hides it.

**File**: `tests/Innoventity.API.Tests/Integration/Features/Innovations/CreateInnovationTests.cs` (modify)

**Before** (line 271):

```csharp
    }

    /// <summary>Contract: an unknown Subsector ID is rejected with 400 rather than silently dropped.</summary>
```

**After**:

```csharp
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
```

**File**: `tests/Innoventity.API.Tests/Integration/Features/Innovations/UpdateInnovationTests.cs` (modify)

**Before** (line 426):

```csharp
    }

    public void Dispose()
```

**After**:

```csharp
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

    public void Dispose()
```

**File**: `tests/Innoventity.API.Tests/Integration/Features/Actors/IndustryAffiliationsTests.cs` (modify)

**Before** (line 243):

```csharp
    }

    /// <summary>FR-007: the capability is not offered to actor types other than Manufacturing/SalesMarketing/RD.</summary>
```

**After**:

```csharp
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
```

**File**: `src/Innoventity.API/Features/Industries/SubsectorLookup.cs` (modify)

**Replace entire file**:

```csharp
using Innoventity.API.Domain.Entities;
using Innoventity.API.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Innoventity.API.Features.Industries;

/// <summary>
/// Resolves client-supplied leaf Subsector IDs for the endpoints that write them.
/// Unknown and disabled IDs are errors regardless of what the picker UI displayed, and a
/// Subsector counts as disabled when any of its ancestors is (007-industry-taxonomy FR-009 Edge Case).
/// </summary>
public static class SubsectorLookup
{
    /// <returns>The matching Subsectors, or an error message when any ID is unusable.</returns>
    public static async Task<(List<IndustrySubsector> Subsectors, string? Error)> FindSelectableSubsectorsAsync(
        this AppDbContext context, IReadOnlyCollection<string> ids)
    {
        if (ids.Count == 0)
        {
            return ([], null);
        }

        var matches = await context.IndustrySubsectors
            .Where(s => ids.Contains(s.Id))
            .Select(s => new
            {
                Subsector = s,
                IsSelectable = s.IsEnabled
                    && s.Sector!.IsEnabled
                    && s.Sector!.SuperSector!.IsEnabled
                    && s.Sector!.SuperSector!.Industry!.IsEnabled
            })
            .ToListAsync();

        if (matches.Count != ids.Distinct().Count())
        {
            return ([], "One or more Subsector IDs do not exist.");
        }

        return matches.All(m => m.IsSelectable)
            ? (matches.Select(m => m.Subsector).ToList(), null)
            : ([], "One or more Subsector IDs are disabled, or belong to a disabled branch.");
    }
}
```

**Verification**: `dotnet test --filter DisabledBranch` passes for create, update and affiliations at all three ancestor levels. All of these cases fail before the `SubsectorLookup.cs` change.

---

### T059: Align the declared response types and the README with the API

**Requirements**: T028, `AGENTS.md`

**Dependencies**: T053, T057

The list and update handlers returned anonymous objects with a nested `ideaSummary`, while their declared types were flat, so the OpenAPI document described a response the API never sends. The handlers now return the declared types.

**File**: `tests/Innoventity.API.Tests/Integration/Features/Innovations/ListInnovationsTests.cs` (modify)

**Before** (line 515):

```csharp
    }

    /// <summary>FR-008: matching returns published innovations whose target Subsectors intersect the actor's affiliations.</summary>
```

**After**:

```csharp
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

    /// <summary>FR-008: matching returns published innovations whose target Subsectors intersect the actor's affiliations.</summary>
```

**Before** (line 4):

```csharp
using Innoventity.API.Domain.Entities;
using Innoventity.API.Infrastructure.Persistence;
```

**After**:

```csharp
using Innoventity.API.Domain.Entities;
using Innoventity.API.Features.Innovations;
using Innoventity.API.Infrastructure.Persistence;
```

**File**: `tests/Innoventity.API.Tests/Integration/Features/Innovations/UpdateInnovationTests.cs` (modify)

**Before** (line 459):

```csharp
    }

    public void Dispose()
```

**After**:

```csharp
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
```

**Before** (line 4):

```csharp
using Innoventity.API.Domain.Entities;
using Innoventity.API.Infrastructure.Persistence;
```

**After**:

```csharp
using Innoventity.API.Domain.Entities;
using Innoventity.API.Features.Innovations;
using Innoventity.API.Infrastructure.Persistence;
```

**File**: `src/Innoventity.API/Features/Innovations/IdeaSummaryResponse.cs` (new)

```csharp
using Innoventity.API.Domain.Entities;

namespace Innoventity.API.Features.Innovations;

/// <summary>
/// The nested <c>ideaSummary</c> object shared by the update and list responses.
/// </summary>
/// <param name="Title">Innovation title</param>
/// <param name="ProductType">Product type</param>
/// <param name="ResearchCategory">Management, Engineering or NaturalScience</param>
public record IdeaSummaryResponse(string Title, string ProductType, string ResearchCategory)
{
    public static IdeaSummaryResponse From(IdeaSummary summary) =>
        new(summary.Title, summary.ProductType, summary.ResearchCategory.ToString());
}
```

**File**: `src/Innoventity.API/Features/Innovations/ListInnovations.cs` (modify)

**Before** (line 195):

```csharp
    /// <summary>
    /// Target industries
```

**After**:

```csharp
    /// <summary>
    /// Names of the targeted leaf Subsectors
```

**Before** (line 166):

```csharp
    /// Innovation title
    /// </summary>
    public required string Title { get; init; }

    /// <summary>
    /// Product type
    /// </summary>
    public required string ProductType { get; init; }

    /// <summary>
    /// Research category
    /// </summary>
    public required string ResearchCategory { get; init; }
```

**After**:

```csharp
    /// Title, product type and research category
    /// </summary>
    public required IdeaSummaryResponse IdeaSummary { get; init; }
```

**Before** (line 111):

```csharp
            return Results.Ok(new
            {
                items,
                totalCount,
                page,
                pageSize
```

**After**:

```csharp
            return Results.Ok(new ListInnovationsResponse
            {
                Items = items,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize
```

**Before** (line 85):

```csharp
            var items = innovations.Select(i => new
            {
                innovationId = i.Id,
                ideaSummary = new
                {
                    title = i.IdeaSummary.Title,
                    productType = i.IdeaSummary.ProductType,
                    researchCategory = i.IdeaSummary.ResearchCategory.ToString()
                },
                status = i.Status.ToString(),
                submittedAt = i.SubmittedAt,
                owner = new
                {
                    actorId = i.OwnerId,
                    firstName = i.Owner?.FirstName,
                    lastName = i.Owner?.LastName,
                    displayName = $"{i.Owner?.FirstName} {i.Owner?.LastName}".Trim()
                },
                targetSubsectors = i.TargetSubsectors.Select(s => s.Name).ToList(),
                partnersNeeded = (i.CollaborationRequirement.PartnersNeeded ?? string.Empty)
```

**After**:

```csharp
            var items = innovations.Select(i => new InnovationListItem
            {
                InnovationId = i.Id,
                IdeaSummary = IdeaSummaryResponse.From(i.IdeaSummary),
                Status = i.Status.ToString(),
                SubmittedAt = i.SubmittedAt,
                Owner = new OwnerInfo
                {
                    ActorId = i.OwnerId,
                    FirstName = i.Owner!.FirstName,
                    LastName = i.Owner!.LastName,
                    DisplayName = i.Owner!.DisplayName
                },
                TargetSubsectors = i.TargetSubsectors.Select(s => s.Name).ToList(),
                PartnersNeeded = (i.CollaborationRequirement.PartnersNeeded ?? string.Empty)
```

**File**: `src/Innoventity.API/Features/Innovations/UpdateInnovation.cs` (modify)

**Before** (line 291):

```csharp
    /// Updated title
    /// </summary>
    public required string Title { get; init; }

    /// <summary>
    /// Product type
    /// </summary>
    public required string ProductType { get; init; }

    /// <summary>
    /// Research category
    /// </summary>
    public required string ResearchCategory { get; init; }
```

**After**:

```csharp
    /// Updated title, product type and research category
    /// </summary>
    public required IdeaSummaryResponse IdeaSummary { get; init; }
```

**Before** (line 143):

```csharp
            return Results.Ok(new
            {
                innovationId = innovation.Id,
                ideaSummary = new
                {
                    title = innovation.IdeaSummary.Title,
                    productType = innovation.IdeaSummary.ProductType,
                    researchCategory = innovation.IdeaSummary.ResearchCategory.ToString()
                },
                status = innovation.Status.ToString(),
                modifiedAt = DateTimeOffset.UtcNow, // Use current timestamp for response
                ownerId = innovation.OwnerId
```

**After**:

```csharp
            return Results.Ok(new UpdateInnovationResponse
            {
                InnovationId = innovation.Id,
                IdeaSummary = IdeaSummaryResponse.From(innovation.IdeaSummary),
                Status = innovation.Status.ToString(),
                ModifiedAt = DateTimeOffset.UtcNow, // Use current timestamp for response
                OwnerId = innovation.OwnerId
```

**File**: `src/Innoventity.Client/src/app/core/models/innovation.model.ts` (modify)

**Before** (line 130):

```typescript
  innovationId: string;
  title: string;
  productType: string;
  researchCategory: string;
```

**After**:

```typescript
  innovationId: string;
  ideaSummary: IdeaSummaryListItem;
```

**File**: `README.md` (modify)

**Before** (line 206):

```markdown
---

## Architecture Notes
```

**After**:

````markdown
---

## Industry Taxonomy (007-industry-taxonomy)

Industries form a 4-level tree: Industry → Supersector → Sector → Subsector (10 / 20 / 41 / 114 nodes). Innovations target Subsectors, and Manufacturing, R&D and Sales/Marketing partners declare the Subsectors they specialise in.

| Endpoint | Method | Description | Auth |
|----------|--------|-------------|------|
| `/industries` | GET | Nested taxonomy tree; disabled nodes are left out | Public |
| `/innovations?taxonomyNodeId={id}&page={n}&pageSize={n}` | GET | Published innovations at or below a node of any level; `page` and `pageSize` start at 1 | All authenticated |
| `/innovations/matching` | GET | Published innovations that target one of your affiliations | Manufacturing, R&D, SalesMarketing |
| `/actors/me/industry-affiliations` | GET | Your affiliations | Manufacturing, R&D, SalesMarketing |
| `/actors/me/industry-affiliations` | PUT | Replace your affiliations: `{ "subsectorIds": [] }` | Manufacturing, R&D, SalesMarketing |

`GET /industries` returns every level nested:

```json
[
  {
    "id": "IND04",
    "name": "Technology",
    "superSectors": [
      {
        "id": "IND04-SS01",
        "name": "Technology",
        "sectors": [
          {
            "id": "IND04-SS01-SC01",
            "name": "Software & Computer Services",
            "subsectors": [{ "id": "IND04-SS01-SC01-SB03", "name": "Software" }]
          }
        ]
      }
    ]
  }
]
```

**Breaking changes** from the earlier flat industry list:

- Create and update take `targetSubsectorIds` instead of `targetIndustryIds`. An unknown ID, a disabled Subsector, or a Subsector in a disabled branch is refused with 400.
- `GET /innovations` filters with `taxonomyNodeId` instead of `industryId`.
- Innovation responses carry `targetSubsectors` instead of `targetIndustries`.

---

## Architecture Notes
````

**Before** (line 172):

```markdown
| `/innovations` | GET | Discover published innovations | All authenticated |
| `/industries` | GET | Fetch industry reference list | Public |
```

**After**:

```markdown
| `/innovations` | GET | Discover published innovations | All authenticated |
| `/industries` | GET | Fetch the nested industry taxonomy | Public |
```

**Before** (line 120):

```markdown
- Bidding: Submit → View → Update
- Reference Data: Industries list
```

**After**:

```markdown
- Bidding: Submit → View → Update
- Reference Data: Industry taxonomy (see [Industry Taxonomy](#industry-taxonomy-007-industry-taxonomy))
```

**Before** (line 55):

```markdown
      Bids/                 — Bid submission, viewing, updating
      Industries/           — Reference data
```

**After**:

```markdown
      Bids/                 — Bid submission, viewing, updating
      Industries/           — 4-level industry taxonomy (reference data)
      Actors/               — Partner industry affiliations
```

**Verification**: `dotnet test --filter Body_MatchesTheDeclaredResponseType` passes; both tests read the real response into the declared type and check its values. They do not compile until the declared types are nested. `npx tsc --noEmit -p tsconfig.app.json` reports no errors.

---

### T056: Bring the 007 handlers and entities into mutation testing at 80% or more

**Requirements**: Constitution §5, `AGENTS.md`

**Dependencies**: T055, T057, T059

The 007 handlers were missing from the mutation configuration, and the ones measured during implementation scored below 80%. This task lists them and closes the gaps: exact refusal messages, each publishing rule broken on its own, every field stored and kept on update, invalid actor claims, and the published OpenAPI names, tags and responses. The OpenAPI tests start their own host each, because endpoint names are set at startup and Stryker only credits startup code to the test that started the host.

**File**: `src/Innoventity.API/stryker-config.json` (modify)

**Before** (line 19):

```json
      "Domain/Entities/Market.cs",
      "Domain/Entities/CollaborationRequirement.cs"
```

**After**:

```json
      "Domain/Entities/Market.cs",
      "Domain/Entities/CollaborationRequirement.cs",
      "Domain/Entities/TaxonomyNode.cs",
      "Domain/Entities/Industry.cs",
      "Domain/Entities/IndustrySuperSector.cs",
      "Domain/Entities/IndustrySector.cs",
      "Domain/Entities/IndustrySubsector.cs",
      "Features/Actors/IndustryAffiliations.cs",
      "Features/Industries/GetIndustries.cs",
      "Features/Industries/SubsectorLookup.cs",
      "Features/Innovations/CreateInnovation.cs",
      "Features/Innovations/UpdateInnovation.cs",
      "Features/Innovations/SubmitInnovation.cs",
      "Features/Innovations/GetInnovation.cs",
      "Features/Innovations/ListInnovations.cs",
      "Features/Innovations/ListMatchingInnovations.cs",
      "Features/Innovations/IdeaSummaryResponse.cs"
```

**File**: `tests/Innoventity.API.Tests/Integration/Api/OpenApiContractTests.cs` (new)

```csharp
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
```

**File**: `tests/Innoventity.API.Tests/Integration/Features/Innovations/InvalidActorClaimTests.cs` (new)

```csharp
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
/// so the endpoints that write innovations must refuse it.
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
```

**File**: `tests/Innoventity.API.Tests/Integration/Features/Innovations/CreateInnovationTests.cs` (modify)

**Before** (line 381):

```csharp
        var problemDetails = await response.Content.ReadFromJsonAsync<JsonElement>();
        var detail = problemDetails.GetProperty("detail").GetString();
```

**After**:

```csharp
        var problemDetails = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Forbidden", problemDetails.GetProperty("title").GetString());
        var detail = problemDetails.GetProperty("detail").GetString();
```

**Before** (line 334):

```csharp
    }

    /// <summary>
    /// T005 Test 2: Unauthenticated request returns 401 Unauthorized.
```

**After**:

```csharp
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
```

**File**: `tests/Innoventity.API.Tests/Integration/Features/Innovations/UpdateInnovationTests.cs` (modify)

**Before** (line 460):

```csharp
    }

    /// <summary>
    /// The body has exactly the declared shape. The declared properties are all required, so
```

**After**:

```csharp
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
```

**Before** (line 349):

```csharp
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
```

**After**:

```csharp
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Not Found", problem.GetProperty("title").GetString());
        Assert.Equal($"Innovation with ID {nonExistentId} not found.", problem.GetProperty("detail").GetString());
    }
```

**Before** (line 323):

```csharp
        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("published", content, StringComparison.OrdinalIgnoreCase);
```

**After**:

```csharp
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Conflict", problem.GetProperty("title").GetString());
        Assert.Equal("Only draft innovations can be edited. Published innovations cannot be modified.", problem.GetProperty("detail").GetString());
```

**Before** (line 296):

```csharp
        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("Only the innovation owner can update this innovation", content, StringComparison.OrdinalIgnoreCase);
```

**After**:

```csharp
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Forbidden", problem.GetProperty("title").GetString());
        Assert.Equal("Only the innovation owner can update this innovation.", problem.GetProperty("detail").GetString());
```

**File**: `tests/Innoventity.API.Tests/Integration/Features/Innovations/SubmitInnovationTests.cs` (modify)

**Before** (line 447):

```csharp
        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("owner", content, StringComparison.OrdinalIgnoreCase);
```

**After**:

```csharp
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Forbidden", problem.GetProperty("title").GetString());
        Assert.Equal("Only the innovation owner can submit this innovation for publication.", problem.GetProperty("detail").GetString());
```

**Before** (line 429):

```csharp
        var content = await response.Content.ReadAsStringAsync();
        Assert.Contains("already published", content, StringComparison.OrdinalIgnoreCase);
```

**After**:

```csharp
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Conflict", problem.GetProperty("title").GetString());
        Assert.Equal("Innovation is already published. Published innovations cannot be submitted again.", problem.GetProperty("detail").GetString());
```

**Before** (line 343):

```csharp
    }

    [Fact]
    public async Task SubmitInnovation_PlaceholderTitleOnly_Returns400AndMatchesIsReadyForSubmission()
```

**After**:

```csharp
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
```

**File**: `tests/Innoventity.API.Tests/Integration/Features/Innovations/GetInnovationTests.cs` (modify)

**Before** (line 202):

```csharp
        Assert.Equal("Published", innovation.GetProperty("status").GetString());

        var target = Assert.Single(innovation.GetProperty("targetSubsectors").EnumerateArray());
```

**After**:

```csharp
        Assert.Equal("Published", innovation.GetProperty("status").GetString());

        // The edit form is prefilled from this body, so a field that goes missing here is lost on the next save.
        Assert.Equal(_testInnovationId, innovation.GetProperty("id").GetGuid());
        Assert.Equal(_testActorId, innovation.GetProperty("ownerId").GetGuid());
        Assert.Equal("Sarah Chen", innovation.GetProperty("owner").GetProperty("displayName").GetString());
        Assert.Equal("IdeaGenerator", innovation.GetProperty("owner").GetProperty("actorType").GetString());
        Assert.Equal("RD,Manufacturing",
            innovation.GetProperty("collaborationRequirement").GetProperty("partnersNeeded").GetString());
        Assert.Equal("B2B", innovation.GetProperty("market").GetProperty("targetCustomerType").GetString());
        Assert.StartsWith("Next-generation battery",
            innovation.GetProperty("product").GetProperty("productDescription").GetString());

        var target = Assert.Single(innovation.GetProperty("targetSubsectors").EnumerateArray());
```

**File**: `tests/Innoventity.API.Tests/Integration/Features/Innovations/ListInnovationsTests.cs` (modify)

**Before** (line 593):

```csharp
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
```

**After**:

```csharp
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Forbidden", problem.GetProperty("title").GetString());
        Assert.Equal(
            "Only Manufacturing, Sales & Marketing, and R&D actors can view matching innovations.",
            problem.GetProperty("detail").GetString());
    }
```

**Before** (line 542):

```csharp
    }

    /// <summary>FR-008: matching returns published innovations whose target Subsectors intersect the actor's affiliations.</summary>
```

**After**:

```csharp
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
```

**File**: `tests/Innoventity.API.Tests/Integration/Features/Actors/IndustryAffiliationsTests.cs` (modify)

**Before** (line 297):

```csharp
            token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
```

**After**:

```csharp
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
```

**Before** (line 284):

```csharp
        var response = await _client.GetWithAuthAsync("/actors/me/industry-affiliations", token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }
```

**After**:

```csharp
        var response = await _client.GetWithAuthAsync("/actors/me/industry-affiliations", token);

        await AssertForbiddenAsync(response);
    }
```

**Before** (line 226):

```csharp
            "/actors/me/industry-affiliations", JsonContent.Create(new { }), token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
```

**After**:

```csharp
            "/actors/me/industry-affiliations", JsonContent.Create(new { }), token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(
            "subsectorIds is required; send an empty list to remove every affiliation.",
            problem.GetProperty("errors").GetProperty("subsectorIds")[0].GetString());
    }
```

**Verification**: `dotnet test` passes in full. Then run `dotnet stryker` in `src/Innoventity.API`; every 007 file scores 80% or more. Measured while preparing this blueprint: `CreateInnovation` 97%, `UpdateInnovation` 100%, `SubmitInnovation` 94%, `GetInnovation` 90%, `ListInnovations` 96%, `ListMatchingInnovations` 93%, `IndustryAffiliations` 100%, `GetIndustries` 100%, `SubsectorLookup` 89%, `TaxonomyNode` 100%. The four entity files and `IdeaSummaryResponse` hold no logic to mutate. In `SubmitInnovation`, all eight survivors are harmless: seven sit on an `if` with an empty body, and one is a length check in the handler, which only words the error because the entity makes the decision. Expect a long run: these files alone took 40 minutes.

---

### T058: Add Playwright tests for the taxonomy journeys

**Requirements**: plan.md testing; Constitution §5

**Dependencies**: T050, T051, T052, T053

The tests create their accounts and background data through the API and do everything else in the browser, starting from the navigation. They cover drill-down, search, publishing, filtering by branch and leaf, affiliations and matching.

**File**: `src/Innoventity.Client/e2e/industry-taxonomy.spec.ts` (new)

```typescript
import { test, expect, type APIRequestContext, type Locator, type Page } from '@playwright/test';

/**
 * Industry taxonomy journeys (007-industry-taxonomy US1-US4), driven through the UI.
 *
 * Accounts and background data are created through the API; everything a user does with the
 * taxonomy (drill-down, search, filter, affiliate, match) happens in the browser, starting
 * from the main navigation. Needs the API on :5073 with the seeded taxonomy, like journey-1.
 */

const API_BASE_URL = 'http://localhost:5073';
const PASSWORD = 'Test123!@#E2E';
const SEMICONDUCTORS_ID = 'IND04-SS01-SC02-SB03';

type ActorType = 'IdeaGenerator' | 'RD' | 'Manufacturing';

const ACTOR_TYPE_LABELS: Record<ActorType, string> = {
  IdeaGenerator: 'Idea Generator',
  RD: 'R&D Organization',
  Manufacturing: 'Manufacturing'
};

const unique = () => `${Date.now()}-${Math.floor(Math.random() * 1_000_000)}`;

async function createActiveAccount(request: APIRequestContext, actorType: ActorType): Promise<string> {
  const email = `e2e-taxonomy-${unique()}@innoventity.dev`;
  const registered = await request.post(`${API_BASE_URL}/auth/register`, {
    data: { email, firstName: 'Taxonomy', lastName: 'Tester', actorType, password: PASSWORD }
  });
  expect(registered.status(), await registered.text()).toBe(201);

  const { activationToken } = await registered.json();
  const activated = await request.post(`${API_BASE_URL}/auth/activate`, { data: { email, token: activationToken } });
  expect(activated.status(), await activated.text()).toBe(200);
  return email;
}

/** Publishes an innovation that targets Semiconductors, and returns its unique title. */
async function publishSemiconductorInnovation(request: APIRequestContext): Promise<string> {
  const email = await createActiveAccount(request, 'IdeaGenerator');
  const login = await request.post(`${API_BASE_URL}/auth/login`, {
    data: { email, actorType: 'IdeaGenerator', password: PASSWORD }
  });
  const headers = { Authorization: `Bearer ${(await login.json()).accessToken}` };
  const title = `Chip Cooler ${unique()}`;

  const created = await request.post(`${API_BASE_URL}/innovations`, {
    headers,
    data: {
      title,
      productType: 'Component',
      researchCategory: 'Engineering',
      researchBackground: 'Micro-channel cooling that keeps dense chips below their thermal limit.',
      hasIPR: false,
      hasRightToUse: true,
      productDescription: 'A cooling layer',
      technologyDescription: 'Etched micro-channels',
      targetBeneficiaries: 'Chip makers',
      relevantMarketSize: 1000,
      potentialMarketSize: 5000,
      targetSubsectorIds: [SEMICONDUCTORS_ID],
      partnersNeeded: ['RD']
    }
  });
  expect(created.status(), await created.text()).toBe(201);

  const { innovationId } = await created.json();
  const submitted = await request.patch(`${API_BASE_URL}/innovations/${innovationId}/submit`, { headers });
  expect(submitted.status(), await submitted.text()).toBe(200);
  return title;
}

async function signIn(page: Page, email: string, actorType: ActorType): Promise<void> {
  await page.goto('/login');
  await page.getByLabel('Email').fill(email);
  await page.getByLabel('Password').fill(PASSWORD);
  await page.getByLabel('Actor Type').click();
  await page.getByRole('option', { name: ACTOR_TYPE_LABELS[actorType] }).click();
  await page.getByRole('button', { name: 'Log In' }).click();
  await expect(page).toHaveURL(/\/innovations$/);
}

const mainNav = (page: Page): Locator => page.getByRole('navigation', { name: 'Main' });
const picker = (page: Page): Locator => page.locator('app-industry-subsector-picker');

/** Opens the Technology industry and, inside it, the Technology supersector. */
async function drillIntoTechnology(page: Page): Promise<void> {
  const panels = picker(page).getByRole('button', { name: 'Technology', exact: true });
  await panels.first().click();
  await panels.nth(1).click();
}

async function searchSubsector(page: Page, term: string): Promise<void> {
  await picker(page).getByLabel('Search Subsectors by name').fill(term);
}

test.describe('Industry taxonomy', () => {
  test('an idea owner targets Subsectors by drill-down and by search, then publishes', async ({ page, request }) => {
    const title = `Smart Grid ${unique()}`;
    await signIn(page, await createActiveAccount(request, 'IdeaGenerator'), 'IdeaGenerator');

    await mainNav(page).getByRole('link', { name: 'New Innovation' }).click();
    await page.getByRole('textbox', { name: 'Title' }).fill(title);
    await page.getByRole('textbox', { name: 'Product Type' }).fill('Platform');
    await page.getByRole('textbox', { name: 'Research Background' })
      .fill('Forecasts demand on local networks and shifts flexible load automatically.');
    await page.getByRole('textbox', { name: 'Product Description' }).fill('Load-shifting platform');
    await page.getByRole('textbox', { name: 'Technology Description' }).fill('Forecasting models');
    await page.getByRole('textbox', { name: 'Target Beneficiaries' }).fill('Network operators');
    await page.getByLabel('Relevant Market Size (USD)').fill('1000');
    await page.getByLabel('Potential Market Size (USD)').fill('5000');
    await page.getByLabel('Partners Needed').click();
    await page.getByRole('option', { name: 'Manufacturing' }).click();
    await page.keyboard.press('Escape');

    await test.step('publishing without a target is refused with the reason', async () => {
      await page.getByRole('button', { name: 'Save' }).click();
      await page.getByRole('button', { name: 'Submit for Publication' }).click();
      await expect(page.getByRole('alert')).toContainText('At least one target industry is required');
    });

    await page.getByRole('button', { name: 'Edit Draft' }).click();
    await expect(page.getByRole('textbox', { name: 'Title' })).toHaveValue(title);

    await test.step('pick by drill-down', async () => {
      await drillIntoTechnology(page);
      await picker(page).getByRole('button', { name: 'Software & Computer Services' }).click();
      await picker(page).getByRole('button', { name: 'Software', exact: true }).click();
    });

    await test.step('pick from another industry by search', async () => {
      await searchSubsector(page, 'renewable');
      await picker(page).getByRole('button', { name: /^Renewable Energy Equipment/ }).click();
    });

    await page.getByRole('button', { name: 'Save' }).click();

    const targets = page.locator('section.target-industries');
    await expect(targets).toContainText('Software');
    await expect(targets).toContainText('Renewable Energy Equipment');

    await page.getByRole('button', { name: 'Submit for Publication' }).click();
    await expect(page.getByRole('button', { name: 'Submit for Publication' })).toBeHidden();
    await expect(page.locator('mat-card-subtitle')).toContainText('Published');
  });

  test('discovery filters by branch and by leaf', async ({ page, request }) => {
    const title = await publishSemiconductorInnovation(request);
    await signIn(page, await createActiveAccount(request, 'Manufacturing'), 'Manufacturing');
    const result = page.locator('mat-card-title', { hasText: title });

    await test.step('a whole industry includes the innovation', async () => {
      await page.getByRole('button', { name: 'Filter by Industry' }).click();
      await picker(page).getByRole('button', { name: 'Technology', exact: true }).first().click();
      await picker(page).getByRole('button', { name: 'Filter by all of "Technology"' }).first().click();
      await expect(page.getByText('Showing: Technology')).toBeVisible();
      await expect(result).toBeVisible();
    });

    await test.step('a sibling leaf excludes it', async () => {
      await page.getByRole('button', { name: 'Change Filter' }).click();
      await searchSubsector(page, 'computer hardware');
      await picker(page).getByRole('button', { name: /^Computer Hardware/ }).click();
      await expect(page.getByText('Showing: Computer Hardware')).toBeVisible();
      await expect(result).toBeHidden();
    });

    await test.step('its own leaf includes it', async () => {
      await page.getByRole('button', { name: 'Change Filter' }).click();
      await searchSubsector(page, 'semicond');
      await picker(page).getByRole('button', { name: /^Semiconductors/ }).click();
      await expect(page.getByText('Showing: Semiconductors')).toBeVisible();
      await expect(result).toBeVisible();
    });
  });

  test('an R&D partner declares an affiliation and sees the match at once', async ({ page, request }) => {
    const title = await publishSemiconductorInnovation(request);
    await signIn(page, await createActiveAccount(request, 'RD'), 'RD');

    await mainNav(page).getByRole('link', { name: 'Matching Innovations' }).click();
    await page.getByRole('button', { name: 'Declare Affiliations' }).click();

    await searchSubsector(page, 'semicond');
    await picker(page).getByRole('button', { name: /^Semiconductors/ }).click();
    await page.getByRole('button', { name: 'Save Affiliations' }).click();
    await expect(page.getByText('Affiliations saved.')).toBeVisible();

    await mainNav(page).getByRole('link', { name: 'Matching Innovations' }).click();
    await expect(page.locator('mat-card-title', { hasText: title })).toBeVisible();
  });
});
```

**File**: `src/Innoventity.Client/e2e/README.md` (modify)

**Before** (line 170):

```markdown
  4. View innovation detail via UI (Angular innovation-detail component)

## Best Practices Followed
```

**After**:

```markdown
  4. View innovation detail via UI (Angular innovation-detail component)

### Industry Taxonomy: Targeting, Discovery, Affiliations, Matching

- **File**: `e2e/industry-taxonomy.spec.ts`
- **Scenarios**:
  1. An idea owner picks Subsectors by drill-down and by search, then publishes
  2. Discovery filtered by a whole industry, a sibling leaf, and the exact leaf
  3. An R&D partner declares an affiliation and sees the matching innovation

## Best Practices Followed
```

**Verification**: With the API running on port 5073 against a migrated database, `npx playwright test industry-taxonomy journey-1` in `src/Innoventity.Client` passes: three taxonomy tests and three Journey 1 tests. Name the files, because a bare `npm run e2e` also picks up `nightly.spec.ts`, which stops without its production credentials.

---

### Appendix: Final versions of files changed by three or more tasks

Reference copies, identical to applying every block above in order. Nothing here needs applying separately.

**`src/Innoventity.API/Features/Innovations/ListInnovations.cs`** (T033, T053, T059)

```csharp
using Innoventity.API.Domain.Entities;
using Innoventity.API.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Innoventity.API.Features.Innovations;

/// <summary>
/// GET /innovations - List published innovations with filtering (Phase 0.6: US4 - Innovation Discovery)
/// Spec: §US4, §R3.3 (research category); 007-industry-taxonomy FR-005 (taxonomy-node filtering)
/// </summary>
public static class ListInnovations
{
    /// <summary>
    /// Register the GET /innovations endpoint
    /// </summary>
    public static void MapListInnovations(this WebApplication app)
    {
        app.MapGet("/innovations", async (
            AppDbContext context,
            [FromQuery] string? taxonomyNodeId,
            [FromQuery] string? researchCategory,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20) =>
        {
            // The contract gives both parameters a minimum of 1 (contracts/industry-taxonomy.openapi.yaml)
            var pagingErrors = new Dictionary<string, string[]>();
            if (page < 1)
            {
                pagingErrors["page"] = ["page must be 1 or greater."];
            }
            if (pageSize < 1)
            {
                pagingErrors["pageSize"] = ["pageSize must be 1 or greater."];
            }
            if (pagingErrors.Count > 0)
            {
                return Results.ValidationProblem(pagingErrors);
            }

            // Start with base query: only Published innovations (not Drafts)
            // Spec §US4 Scenario 2: "returns all published innovations (not drafts)"
            var query = context.Innovations
                .Include(i => i.Owner)
                .Include(i => i.TargetSubsectors)
                .Where(i => i.Status == InnovationStatus.Published)
                .AsQueryable();

            // Filter by a taxonomy node at any level: a leaf matches exactly, a branch matches every
            // Subsector beneath it (FR-005). Node IDs are unique across levels, so at most one of
            // these comparisons can hold; an unknown ID simply matches nothing.
            if (!string.IsNullOrWhiteSpace(taxonomyNodeId))
            {
                query = query.Where(i => i.TargetSubsectors.Any(s =>
                    s.Id == taxonomyNodeId ||
                    s.SectorId == taxonomyNodeId ||
                    s.Sector!.SuperSectorId == taxonomyNodeId ||
                    s.Sector!.SuperSector!.IndustryId == taxonomyNodeId));
            }

            // Filter by research category if provided
            // Spec §US4 Scenario 3: "researchCategory=Engineering, returns only Engineering category innovations"
            if (!string.IsNullOrWhiteSpace(researchCategory))
            {
                if (Enum.TryParse<ResearchCategory>(researchCategory, ignoreCase: true, out var category))
                {
                    query = query.Where(i => i.IdeaSummary.ResearchCategory == category);
                }
            }

            // Get total count before pagination
            var totalCount = await query.CountAsync();

            // Apply pagination
            // Spec §US4 API Contract: page and pageSize parameters
            var skip = (page - 1) * pageSize;
            var innovations = await query
                .OrderByDescending(i => i.SubmittedAt) // Most recent first
                .ThenBy(i => i.Id) // Unique tie-breaker: no innovation is repeated or skipped between pages (SC-002)
                .Skip(skip)
                .Take(pageSize)
                .ToListAsync();

            // Map to response DTOs
            var items = innovations.Select(i => new InnovationListItem
            {
                InnovationId = i.Id,
                IdeaSummary = IdeaSummaryResponse.From(i.IdeaSummary),
                Status = i.Status.ToString(),
                SubmittedAt = i.SubmittedAt,
                Owner = new OwnerInfo
                {
                    ActorId = i.OwnerId,
                    FirstName = i.Owner!.FirstName,
                    LastName = i.Owner!.LastName,
                    DisplayName = i.Owner!.DisplayName
                },
                TargetSubsectors = i.TargetSubsectors.Select(s => s.Name).ToList(),
                PartnersNeeded = (i.CollaborationRequirement.PartnersNeeded ?? string.Empty)
                    .Split(',', StringSplitOptions.RemoveEmptyEntries)
                    .ToList()
            }).ToList();

            // Return paginated results with metadata
            // Spec §US4 API Contract response format
            return Results.Ok(new ListInnovationsResponse
            {
                Items = items,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize
            });
        })
        .RequireAuthorization() // Spec §US4 Scenario 4: "Unauthenticated request returns 401 Unauthorized"
        .WithName("ListInnovations")
        .WithTags("Innovations")
        .WithOpenApi()
        .Produces<ListInnovationsResponse>(StatusCodes.Status200OK)
        .ProducesValidationProblem()
        .ProducesProblem(StatusCodes.Status401Unauthorized);
    }
}

/// <summary>
/// Response DTO for listing innovations (Spec §US4 API Contract)
/// </summary>
public record ListInnovationsResponse
{
    /// <summary>
    /// List of innovations matching filter criteria
    /// </summary>
    public required List<InnovationListItem> Items { get; init; }

    /// <summary>
    /// Total count of innovations matching filter (before pagination)
    /// </summary>
    public required int TotalCount { get; init; }

    /// <summary>
    /// Current page number (1-based)
    /// </summary>
    public required int Page { get; init; }

    /// <summary>
    /// Page size
    /// </summary>
    public required int PageSize { get; init; }
}

/// <summary>
/// Innovation list item DTO (Spec §US4 API Contract)
/// </summary>
public record InnovationListItem
{
    /// <summary>
    /// Innovation ID
    /// </summary>
    public required Guid InnovationId { get; init; }

    /// <summary>
    /// Title, product type and research category
    /// </summary>
    public required IdeaSummaryResponse IdeaSummary { get; init; }

    /// <summary>
    /// Innovation status (should be "Published" for discovery)
    /// </summary>
    public required string Status { get; init; }

    /// <summary>
    /// Submission timestamp
    /// </summary>
    public required DateTimeOffset? SubmittedAt { get; init; }

    /// <summary>
    /// Innovation owner information
    /// </summary>
    public required OwnerInfo Owner { get; init; }

    /// <summary>
    /// Names of the targeted leaf Subsectors
    /// </summary>
    public required List<string> TargetSubsectors { get; init; }

    /// <summary>
    /// Partners needed (actor types)
    /// </summary>
    public required List<string> PartnersNeeded { get; init; }
}

/// <summary>
/// Owner information DTO
/// </summary>
public record OwnerInfo
{
    /// <summary>
    /// Actor ID
    /// </summary>
    public required Guid ActorId { get; init; }

    /// <summary>
    /// First name
    /// </summary>
    public required string FirstName { get; init; }

    /// <summary>
    /// Last name
    /// </summary>
    public required string LastName { get; init; }

    /// <summary>
    /// Display name
    /// </summary>
    public required string DisplayName { get; init; }
}
```

**`src/Innoventity.API/Infrastructure/Persistence/AppDbContext.cs`** (T014, T019, T054, T055)

```csharp
using Innoventity.API.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace Innoventity.API.Infrastructure.Persistence;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
        // Leave EF's own "association has been severed" check until SaveChanges, so that deleting a
        // taxonomy node that is in use always fails with the domain model's message (FR-009).
        ChangeTracker.CascadeDeleteTiming = CascadeTiming.OnSaveChanges;
    }

    /// <summary>
    /// Actors (users) registered in the platform
    /// </summary>
    public DbSet<Actor> Actors => Set<Actor>();

    /// <summary>
    /// Innovations submitted by IdeaGenerators (Phase 0: read-only, future phases: full CRUD)
    /// </summary>
    public DbSet<Innovation> Innovations => Set<Innovation>();

    /// <summary>
    /// Root nodes of the 4-level industry taxonomy (007-industry-taxonomy)
    /// </summary>
    public DbSet<Industry> Industries => Set<Industry>();

    /// <summary>Second taxonomy level</summary>
    public DbSet<IndustrySuperSector> IndustrySuperSectors => Set<IndustrySuperSector>();

    /// <summary>Third taxonomy level</summary>
    public DbSet<IndustrySector> IndustrySectors => Set<IndustrySector>();

    /// <summary>Leaf taxonomy level: what Innovations target and partner Actors affiliate with</summary>
    public DbSet<IndustrySubsector> IndustrySubsectors => Set<IndustrySubsector>();

    /// <summary>
    /// Formal responses (typed partnership proposals) submitted by actors for innovations.
    /// TPH hierarchy: Manufacturing / SalesMarketing / ResearchDevelopment / Investor (Spec 005).
    /// </summary>
    public DbSet<FormalResponse> FormalResponses => Set<FormalResponse>();

    /// <summary>
    /// Reads from the database whether a taxonomy node, at any level, is in use (FR-009).
    /// </summary>
    public async Task<TaxonomyNodeUsage> GetTaxonomyNodeUsageAsync(
        string nodeId, CancellationToken cancellationToken = default) =>
        new(nodeId, await ReferencedSubsectorsIn(nodeId).AnyAsync(cancellationToken));

    /// <summary>Every save passes through here or the async overload, so no caller can delete a node in use.</summary>
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        foreach (var node in TaxonomyNodesToDelete())
        {
            node.EnsureDeletable(new TaxonomyNodeUsage(node.Id, ReferencedSubsectorsIn(node.Id).Any()));
        }

        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    /// <inheritdoc cref="SaveChanges(bool)"/>
    public override async Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        foreach (var node in TaxonomyNodesToDelete())
        {
            node.EnsureDeletable(await GetTaxonomyNodeUsageAsync(node.Id, cancellationToken));
        }

        return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private List<TaxonomyNode> TaxonomyNodesToDelete() =>
        ChangeTracker.Entries<TaxonomyNode>()
            .Where(entry => entry.State == EntityState.Deleted)
            .Select(entry => entry.Entity)
            .ToList();

    /// <summary>Subsectors at or below the node that an Innovation targets or an Actor is affiliated with.</summary>
    private IQueryable<IndustrySubsector> ReferencedSubsectorsIn(string nodeId) =>
        IndustrySubsectors
            .Where(s =>
                s.Id == nodeId ||
                s.SectorId == nodeId ||
                s.Sector!.SuperSectorId == nodeId ||
                s.Sector!.SuperSector!.IndustryId == nodeId)
            .Where(s => s.TargetingInnovations.Any() || s.AffiliatedActors.Any());

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Configure Actor entity
        modelBuilder.Entity<Actor>(entity =>
        {
            // R1.3: Email must be unique per ActorType
            entity.HasIndex(a => new { a.Email, a.ActorType })
                  .IsUnique()
                  .HasDatabaseName("IX_Actor_Email_ActorType");

            // Configure string lengths and required fields
            entity.Property(a => a.Email)
                  .IsRequired()
                  .HasMaxLength(255);

            // R1.4: FirstName/LastName (replacing FullName)
            entity.Property(a => a.FirstName)
                  .IsRequired()
                  .HasMaxLength(50);

            entity.Property(a => a.LastName)
                  .IsRequired()
                  .HasMaxLength(50);

            // Password security (R8.4, R8.5)
            entity.Property(a => a.PasswordHash)
                  .IsRequired()
                  .HasMaxLength(60); // BCrypt hash length

            entity.Property(a => a.PasswordSalt)
                  .IsRequired()
                  .HasMaxLength(44); // Base64 encoded 32-byte salt

            // Phone (optional, separate from address)
            entity.Property(a => a.Phone)
                  .HasMaxLength(20);

            // R1.5: Configure Address as owned entity
            entity.OwnsOne(a => a.ContactAddress, address =>
            {
                address.Property(ad => ad.Address1)
                       .HasColumnName("ContactAddress_Address1")
                       .IsRequired()
                       .HasMaxLength(100);

                address.Property(ad => ad.Address2)
                       .HasColumnName("ContactAddress_Address2")
                       .HasMaxLength(100);

                address.Property(ad => ad.City)
                       .HasColumnName("ContactAddress_City")
                       .IsRequired()
                       .HasMaxLength(50);

                address.Property(ad => ad.PostCode)
                       .HasColumnName("ContactAddress_PostCode")
                       .IsRequired()
                       .HasMaxLength(20);

                address.Property(ad => ad.CountryCode)
                       .HasColumnName("ContactAddress_CountryCode")
                       .IsRequired()
                       .HasMaxLength(2)
                       .IsFixedLength();
            });

            entity.Property(a => a.ActivationToken)
                  .HasMaxLength(64);

            entity.Property(a => a.ActorType)
                  .IsRequired()
                  .HasConversion<string>();

            entity.Property(a => a.AccountStatus)
                  .IsRequired()
                  .HasConversion<string>();

            // Set default values for timestamps
            entity.Property(a => a.CreatedAt)
                  .HasDefaultValueSql("GETUTCDATE()");

            entity.Property(a => a.UpdatedAt)
                  .HasDefaultValueSql("GETUTCDATE()");

            // Computed properties are not stored (DisplayName, SortableName)
            entity.Ignore(a => a.DisplayName);
            entity.Ignore(a => a.SortableName);
        });

        // Configure Innovation entity
        modelBuilder.Entity<Innovation>(entity =>
        {
            entity.HasKey(i => i.Id);

            entity.Property(i => i.Status)
                  .IsRequired()
                  .HasConversion<string>();

            entity.Property(i => i.CreatedAt)
                  .HasDefaultValueSql("GETUTCDATE()");

            entity.Property(i => i.PartnerSelectionCompletedOn)
                  .IsRequired(false);

            entity.Property(i => i.SelectedByActorId)
                  .IsRequired(false);

            // Configure relationship with Actor (Owner)
            entity.HasOne(i => i.Owner)
                  .WithMany()
                  .HasForeignKey(i => i.OwnerId)
                  .OnDelete(DeleteBehavior.Restrict);
            
            entity.OwnsOne(i => i.IdeaSummary, ideaSummary =>
            {
                  ideaSummary.Property(s=> s.Title)
                  .HasColumnName("Title")
                  .IsRequired()
                  .HasMaxLength(200);

                  ideaSummary.Property(s => s.ProductType)
                  .HasColumnName("ProductType")
                  .IsRequired()
                  .HasMaxLength(200);

                  ideaSummary.Property(s => s.ResearchCategory)
                  .HasColumnName("ResearchCategory")
                  .IsRequired()
                  .HasConversion<string>();

                  ideaSummary.Property(s => s.IprStatus)
                  .HasColumnName("IprStatus")
                  .IsRequired()
                  .HasMaxLength(200);

                  ideaSummary.Property(s => s.ResearchBackground)
                  .HasColumnName("ResearchBackground")
                  .IsRequired()
                  .HasMaxLength(2000);
            });

            entity.OwnsOne(i => i.Product, product =>
            {
                  product.Property(p => p.ProductDescription)
                  .HasColumnName("ProductDescription")
                  .IsRequired()
                  .HasMaxLength(2000);

                  product.Property(p => p.TechnologyDescription)
                  .HasColumnName("TechnologyDescription")
                  .IsRequired()
                  .HasMaxLength(5000);

                  product.Property(p => p.TargetBeneficiaries)
                  .HasColumnName("TargetBeneficiaries")
                  .IsRequired()
                  .HasMaxLength(2000);

                  product.Property(p => p.ProductAdvantages)
                  .HasColumnName("ProductAdvantages")
                  .IsRequired()
                  .HasMaxLength(2000);

                  product.Property(p => p.DevelopmentPhase)
                  .HasColumnName("DevelopmentPhase")
                  .IsRequired()
                  .HasMaxLength(200);

                  product.Property(p => p.DevelopmentProcess)
                  .HasColumnName("DevelopmentProcess")
                  .IsRequired()
                  .HasMaxLength(2000);

                  product.Property(p => p.ProductKeywords)
                  .HasColumnName("ProductKeywords")
                  .IsRequired()
                  .HasMaxLength(500);

                  product.Property(p => p.AdvantageKeywords)
                  .HasColumnName("AdvantageKeywords")
                  .IsRequired()
                  .HasMaxLength(500);
            });

            entity.OwnsOne(i => i.Market, market =>
            {
                  market.Property(m => m.TargetMarket)
                  .HasColumnName("TargetMarket")
                  .IsRequired()
                  .HasMaxLength(2000);

                  market.Property(m => m.TargetCustomerBase)
                  .HasColumnName("TargetCustomerBase")
                  .IsRequired()
                  .HasMaxLength(2000);

                  market.Property(m => m.TargetCustomerType)
                  .HasColumnName("TargetCustomerType")
                  .IsRequired()
                  .HasMaxLength(100);

                  market.Property(m => m.RelevantMarketSize)
                  .HasColumnName("RelevantMarketSize")
                  .HasPrecision(28, 2);

                  market.Property(m => m.PotentialMarketSize)
                  .HasColumnName("PotentialMarketSize")
                  .HasPrecision(28, 2);
            });

            entity.OwnsOne(i => i.CollaborationRequirement, collaboration =>
            {
                  collaboration.Property(c => c.PartnersNeeded)
                  .HasColumnName("PartnersNeeded")
                  .HasMaxLength(500);
            });

            // Innovation <-> IndustrySubsector many-to-many is configured from the
            // IndustrySubsector side below (007-industry-taxonomy FR-002), replacing
            // the former flat InnovationIndustry join table.
        });

        // Configure the 4-level taxonomy hierarchy (007-industry-taxonomy FR-001, FR-002, FR-006, FR-009, FR-010)
        modelBuilder.Entity<Industry>(entity =>
        {
            entity.HasKey(i => i.Id);

            entity.Property(i => i.Id)
                  .IsRequired()
                  .HasMaxLength(50);

            entity.Property(i => i.Name)
                  .IsRequired()
                  .HasMaxLength(200);

            entity.Property(i => i.IsEnabled)
                  .IsRequired()
                  .HasDefaultValue(true);

            // FR-001: top-level sibling names must be unique
            entity.HasIndex(i => i.Name)
                  .IsUnique()
                  .HasDatabaseName("IX_Industry_Name");
        });

        modelBuilder.Entity<IndustrySuperSector>(entity =>
        {
            entity.HasKey(ss => ss.Id);

            entity.Property(ss => ss.Id)
                  .IsRequired()
                  .HasMaxLength(50);

            entity.Property(ss => ss.Name)
                  .IsRequired()
                  .HasMaxLength(200);

            entity.Property(ss => ss.IsEnabled)
                  .IsRequired()
                  .HasDefaultValue(true);

            entity.HasOne(ss => ss.Industry)
                  .WithMany(i => i.SuperSectors)
                  .HasForeignKey(ss => ss.IndustryId)
                  .OnDelete(DeleteBehavior.Restrict);

            // FR-001: sibling Supersector names must be unique within their parent Industry
            entity.HasIndex(ss => new { ss.IndustryId, ss.Name })
                  .IsUnique()
                  .HasDatabaseName("IX_IndustrySuperSector_IndustryId_Name");
        });

        modelBuilder.Entity<IndustrySector>(entity =>
        {
            entity.HasKey(s => s.Id);

            entity.Property(s => s.Id)
                  .IsRequired()
                  .HasMaxLength(50);

            entity.Property(s => s.Name)
                  .IsRequired()
                  .HasMaxLength(200);

            entity.Property(s => s.IsEnabled)
                  .IsRequired()
                  .HasDefaultValue(true);

            entity.HasOne(s => s.SuperSector)
                  .WithMany(ss => ss.Sectors)
                  .HasForeignKey(s => s.SuperSectorId)
                  .OnDelete(DeleteBehavior.Restrict);

            // FR-001: sibling Sector names must be unique within their parent Supersector
            entity.HasIndex(s => new { s.SuperSectorId, s.Name })
                  .IsUnique()
                  .HasDatabaseName("IX_IndustrySector_SuperSectorId_Name");
        });

        modelBuilder.Entity<IndustrySubsector>(entity =>
        {
            entity.HasKey(sub => sub.Id);

            entity.Property(sub => sub.Id)
                  .IsRequired()
                  .HasMaxLength(50);

            entity.Property(sub => sub.Name)
                  .IsRequired()
                  .HasMaxLength(200);

            entity.Property(sub => sub.IsEnabled)
                  .IsRequired()
                  .HasDefaultValue(true);

            entity.HasOne(sub => sub.Sector)
                  .WithMany(s => s.Subsectors)
                  .HasForeignKey(sub => sub.SectorId)
                  .OnDelete(DeleteBehavior.Restrict);

            // FR-001: sibling Subsector names must be unique within their parent Sector
            entity.HasIndex(sub => new { sub.SectorId, sub.Name })
                  .IsUnique()
                  .HasDatabaseName("IX_IndustrySubsector_SectorId_Name");

            // FR-002: Innovation <-> IndustrySubsector (replaces the former InnovationIndustry join table)
            entity.HasMany(sub => sub.TargetingInnovations)
                  .WithMany(i => i.TargetSubsectors)
                  .UsingEntity<Dictionary<string, object>>(
                      "InnovationTargetSubsector",
                      j => j.HasOne<Innovation>()
                            .WithMany()
                            .HasForeignKey("InnovationId")
                            .OnDelete(DeleteBehavior.Cascade),
                      j => j.HasOne<IndustrySubsector>()
                            .WithMany()
                            .HasForeignKey("IndustrySubsectorId")
                            .OnDelete(DeleteBehavior.Restrict));

            // FR-006: Actor <-> IndustrySubsector (partner affiliations)
            entity.HasMany(sub => sub.AffiliatedActors)
                  .WithMany(a => a.AffiliatedSubsectors)
                  .UsingEntity<Dictionary<string, object>>(
                      "ActorIndustrySubsector",
                      j => j.HasOne<Actor>()
                            .WithMany()
                            .HasForeignKey("ActorId")
                            .OnDelete(DeleteBehavior.Cascade),
                      j => j.HasOne<IndustrySubsector>()
                            .WithMany()
                            .HasForeignKey("IndustrySubsectorId")
                            .OnDelete(DeleteBehavior.Restrict));
        });

        // Seed the complete 10/20/41/114 taxonomy graph (FR-010); see IndustryTaxonomySeed.cs (T019)
        var (seedIndustries, seedSuperSectors, seedSectors, seedSubsectors) = IndustryTaxonomySeed.BuildSeedEntities();
        modelBuilder.Entity<Industry>().HasData(seedIndustries);
        modelBuilder.Entity<IndustrySuperSector>().HasData(seedSuperSectors);
        modelBuilder.Entity<IndustrySector>().HasData(seedSectors);
        modelBuilder.Entity<IndustrySubsector>().HasData(seedSubsectors);

        // Configure FormalResponse TPH hierarchy (Spec 005)
        modelBuilder.Entity<FormalResponse>(entity =>
        {
            entity.HasKey(r => r.Id);

            // TPH: single FormalResponses table with a string discriminator.
            // Discriminator configured before subtype registrations (plan.md constraint).
            entity.HasDiscriminator<string>("ResponseType")
                  .HasValue<ManufacturingResponse>(nameof(ManufacturingResponse))
                  .HasValue<SalesMarketingResponse>(nameof(SalesMarketingResponse))
                  .HasValue<ResearchDevelopmentResponse>(nameof(ResearchDevelopmentResponse))
                  .HasValue<InvestorResponse>(nameof(InvestorResponse));

            entity.Property(r => r.Location)
                  .IsRequired()
                  .HasConversion<string>()
                  .HasMaxLength(20);

            entity.Property(r => r.ParticipationType)
                  .IsRequired()
                  .HasMaxLength(100);

            entity.Property(r => r.ParticipationProposal)
                  .IsRequired()
                  .HasMaxLength(5000);

            entity.Property(r => r.Status)
                  .IsRequired()
                  .HasConversion<string>();

            entity.Property(r => r.SubmittedAt)
                  .IsRequired();

            // Configure relationship with Innovation (inverse: Innovation.FormalResponses)
            entity.HasOne(r => r.Innovation)
                  .WithMany(i => i.FormalResponses)
                  .HasForeignKey(r => r.InnovationId)
                  .OnDelete(DeleteBehavior.Cascade);

            // Configure relationship with Actor (responder)
            entity.HasOne(r => r.Actor)
                  .WithMany()
                  .HasForeignKey(r => r.ActorId)
                  .OnDelete(DeleteBehavior.Restrict);

            // R4.1: Unique constraint - one response per actor per innovation
            entity.HasIndex(r => new { r.ActorId, r.InnovationId })
                  .IsUnique()
                  .HasDatabaseName("IX_FormalResponse_ActorId_InnovationId");
        });

            // Yearly projection collections persisted as JSON columns (EF Core 8 OwnsMany().ToJson()).
            // EF Core still creates a key for owned collection entries; the generated JSON payload includes
            // a per-entry key field (for example `Id`) to track collection elements.
        modelBuilder.Entity<ManufacturingResponse>()
            .OwnsMany(r => r.YearlyManufacturingCosts, b => b.ToJson());

        modelBuilder.Entity<SalesMarketingResponse>()
            .OwnsMany(r => r.YearlySales, b => b.ToJson());

        modelBuilder.Entity<ResearchDevelopmentResponse>()
            .OwnsMany(r => r.YearlyDevelopmentCosts, b => b.ToJson());
    }
}
```

**`src/Innoventity.API/Program.cs`** (T038, T041, T051)

```csharp
using System.Reflection;
using System.Text;
using Innoventity.API.Features.Actors;
using Innoventity.API.Features.Authentication;
using Innoventity.API.Features.Bids;
using Innoventity.API.Features.Health;
using Innoventity.API.Features.Industries;
using Innoventity.API.Features.Innovations;
using Innoventity.API.Infrastructure.Authentication;
using Innoventity.API.Infrastructure.ErrorHandling;
using Innoventity.API.Infrastructure.Logging;
using Innoventity.API.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;

var builder = WebApplication.CreateBuilder(args);

// App Service Linux warmup probes require the app to listen on the assigned PORT
// and all interfaces. Keep local/default hosting behavior when ASPNETCORE_URLS is set.
var appServicePort = Environment.GetEnvironmentVariable("PORT");
var configuredUrls = Environment.GetEnvironmentVariable("ASPNETCORE_URLS");
if (!string.IsNullOrWhiteSpace(appServicePort) && string.IsNullOrWhiteSpace(configuredUrls))
{
    builder.WebHost.UseUrls($"http://0.0.0.0:{appServicePort}");
}

// Configure Application Insights
builder.Services.AddApplicationInsightsTelemetry();

// Configure CORS policy (T061 / CHK092)
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowFrontend", policy =>
    {
        if (allowedOrigins.Length > 0)
        {
            policy.WithOrigins(allowedOrigins)
                  .AllowCredentials()
                  .WithMethods("GET", "POST", "PUT", "PATCH", "DELETE", "OPTIONS")
                  .WithHeaders("Content-Type", "Authorization");
        }
        else
        {
            // No origins configured — block all cross-origin requests
            policy.SetIsOriginAllowed(_ => false);
        }
    });
});

// Configure OpenAPI documentation (T060)
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.Models.OpenApiInfo
    {
        Title = "Innoventity Platform API",
        Version = "v1",
        Description = "Open Innovation Platform - Phase 0.6 MVP\n\n" +
                      "**Authentication**: Use POST /auth/login to obtain a JWT bearer token, " +
                      "then click 'Authorize' and enter: Bearer {your-token}"
    });

    // Include XML documentation comments in Swagger UI
    var xmlFile = $"{Assembly.GetExecutingAssembly().GetName().Name}.xml";
    var xmlPath = Path.Combine(AppContext.BaseDirectory, xmlFile);
    if (File.Exists(xmlPath))
    {
        options.IncludeXmlComments(xmlPath);
    }

    // JWT Bearer security definition - enables 'Authorize' button in Swagger UI
    options.AddSecurityDefinition("Bearer", new Microsoft.OpenApi.Models.OpenApiSecurityScheme
    {
        Type = Microsoft.OpenApi.Models.SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Enter your JWT token. Obtain it via POST /auth/login.\n\nExample: eyJhbGciOiJIUzI1NiIs..."
    });

    options.AddSecurityRequirement(new Microsoft.OpenApi.Models.OpenApiSecurityRequirement
    {
        {
            new Microsoft.OpenApi.Models.OpenApiSecurityScheme
            {
                Reference = new Microsoft.OpenApi.Models.OpenApiReference
                {
                    Type = Microsoft.OpenApi.Models.ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

// Configure Entity Framework Core
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        sqlOptions => sqlOptions.MigrationsAssembly("Innoventity.API")));

// Configure JWT Authentication (defensive - allow startup even if misconfigured for health checks)
var jwtSigningKey = builder.Configuration["Jwt:SigningKey"];

if (!string.IsNullOrEmpty(jwtSigningKey))
{
    builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
        .AddJwtBearer(options =>
        {
            options.TokenValidationParameters = new TokenValidationParameters
            {
                ValidateIssuer = true,
                ValidateAudience = true,
                ValidateLifetime = true,
                ValidateIssuerSigningKey = true,
                ValidIssuer = builder.Configuration["Jwt:Issuer"],
                ValidAudience = builder.Configuration["Jwt:Audience"],
                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSigningKey))
            };
        });
}
else
{
    // Register authentication services without JWT bearer for health check validation
    builder.Services.AddAuthentication();
}

builder.Services.AddAuthorization();

// Register services
builder.Services.AddSingleton<JwtTokenService>();
builder.Services.AddSingleton<PasswordHasher>();
builder.Services.AddScoped<ICurrentActorService, CurrentActorService>();

var app = builder.Build();

// Configure error handling
app.ConfigureExceptionHandler();

// Propagate / generate X-Correlation-ID for every request (T062 / FR7.6)
app.UseCorrelationId();

// Configure Swagger and Scalar API documentation (T060) - Development only
if (app.Environment.IsDevelopment())
{
    app.MapSwagger("/openapi/{documentName}.json");
    app.MapScalarApiReference(options =>
    {
        options.WithTitle("Innoventity Platform API")
               .WithTheme(ScalarTheme.Purple);
    });
    // Swagger UI at /swagger/index.html (alternative to Scalar)
    app.UseSwaggerUI(options =>
    {
        options.SwaggerEndpoint("/swagger/v1/swagger.json", "Innoventity API v1");
        options.RoutePrefix = "swagger";
    });
    app.UseSwagger();
}

app.UseCors("AllowFrontend");
app.UseAuthentication();
app.UseAuthorization();

// Map endpoints
app.MapHealthEndpoint();
app.MapRegisterEndpoint();
app.MapActivateEndpoint();
app.MapLoginEndpoint();
app.MapRefreshTokenEndpoint();
app.MapGetInnovation();
app.MapCreateInnovation(); // T005: POST /innovations - Create draft innovation
app.MapUpdateInnovation(); // T006: PUT /innovations/{id} - Update draft innovation
app.MapSubmitInnovation(); // T007: PATCH /innovations/{id}/submit - Publish innovation
app.MapListInnovations(); // T008: GET /innovations - List published innovations
app.MapGetIndustries(); // T009: GET /industries - nested industry taxonomy (public, no auth)
app.MapIndustryAffiliations(); // 007: GET/PUT /actors/me/industry-affiliations - partner affiliations
app.MapGetBids(); // GET /innovations/{innovationId}/bids - List formal responses for innovation (3-tier visibility)
app.MapSubmitManufacturingResponse(); // POST /innovations/{innovationId}/bids/manufacturing
app.MapSubmitSalesMarketingResponse(); // POST /innovations/{innovationId}/bids/sales
app.MapSubmitResearchDevelopmentResponse(); // POST /innovations/{innovationId}/bids/rd
app.MapSubmitInvestorResponse(); // POST /innovations/{innovationId}/bids/investor
app.MapSelectPartners(); // T094: POST /innovations/{innovationId}/select-partners - Complete partner selection
app.MapListMatchingInnovations(); // 007-industry-taxonomy FR-008: GET /innovations/matching
app.MapGet("/", () => "Hello World!");

app.Run();
```

**`src/Innoventity.Client/src/app/core/models/innovation.model.ts`** (T028, T051, T059)

```typescript
export interface OwnerDetail {
  id: string;
  firstName: string;
  lastName: string;
  displayName: string;
  email: string;
  actorType: string;
}

export interface OwnerListItem {
  actorId: string;
  firstName: string;
  lastName: string;
  displayName: string;
}

export interface SubsectorRef {
  subsectorId: string;
  name: string;
}

export interface IdeaSummarySection {
  title: string;
  productType: string;
  researchBackground: string;
  researchCategory: string;
  iprStatus: string;
}

export interface ProductSection {
  productDescription: string;
  technologyDescription: string;
  productAdvantages: string;
  developmentPhase: string;
  developmentProcess: string;
  targetBeneficiaries: string;
  productKeywords: string;
  advantageKeywords: string;
}

export interface MarketSection {
  targetMarket: string;
  targetCustomerBase: string;
  targetCustomerType: string;
  relevantMarketSize: number | null;
  potentialMarketSize: number | null;
}

export interface CollaborationRequirementSection {
  partnersNeeded: string | null;
}

export interface IdeaSummaryListItem {
  title: string;
  productType: string;
  researchCategory: string;
}

export interface InnovationDetail {
  id: string;
  ideaToken: string;
  ownerId: string;
  owner: OwnerDetail | null;
  ideaSummary: IdeaSummarySection;
  product: ProductSection;
  market: MarketSection;
  collaborationRequirement: CollaborationRequirementSection;
  status: string;
  createdAt: string;
  submittedAt: string | null;
  targetSubsectors: SubsectorRef[];
}

export interface CreateInnovationRequest {
  title: string;
  productType: string;
  researchCategory: string;
  researchBackground: string;
  hasIPR: boolean;
  hasRightToUse: boolean;
  productDescription?: string;
  technologyDescription?: string;
  productAdvantages?: string;
  developmentPhase?: string;
  developmentProcess?: string;
  targetBeneficiaries?: string;
  relevantMarketSize?: number;
  potentialMarketSize?: number;
  targetMarket?: string;
  targetCustomerBase?: string;
  targetCustomerType?: string;
  productKeywords?: string;
  advantageKeywords?: string;
  targetSubsectorIds?: string[];
  partnersNeeded?: string[];
}

export interface CreateInnovationResponse {
  innovationId: string;
  ideaToken: string;
  status: string;
  createdAt: string;
  ownerId: string;
}

export interface UpdateInnovationRequest {
  title?: string;
  productType?: string;
  researchCategory?: string;
  researchBackground?: string;
  hasIPR?: boolean;
  productDescription?: string;
  technologyDescription?: string;
  productAdvantages?: string;
  developmentPhase?: string;
  developmentProcess?: string;
  targetMarket?: string;
  targetCustomerBase?: string;
  targetBeneficiaries?: string;
  targetCustomerType?: string;
  relevantMarketSize?: number;
  potentialMarketSize?: number;
  productKeywords?: string;
  advantageKeywords?: string;
  targetSubsectorIds?: string[];
  partnersNeeded?: string[];
}

export interface UpdateInnovationResponse {
  innovationId: string;
  ideaSummary: IdeaSummaryListItem;
  status: string;
  modifiedAt: string;
  ownerId: string;
}

export interface SubmitInnovationResponse {
  innovationId: string;
  status: string;
  submittedAt: string;
}

export interface InnovationListItem {
  innovationId: string;
  ideaSummary: IdeaSummaryListItem;
  status: string;
  submittedAt: string | null;
  owner: OwnerListItem;
  targetSubsectors: string[];
  partnersNeeded: string[];
}

export interface InnovationListResponse {
  items: InnovationListItem[];
  totalCount: number;
  page: number;
  pageSize: number;
}

/** Partner types an innovation can ask for, under the API's ActorType names. */
export const PARTNER_TYPES = [
  { value: 'RD', label: 'R&D' },
  { value: 'Manufacturing', label: 'Manufacturing' },
  { value: 'SalesMarketing', label: 'Sales & Marketing' },
  { value: 'Investor', label: 'Investor' }
];

/** @deprecated Use researchCategory string from API directly */
export enum ResearchCategory {
  Management = 'Management',
  Engineering = 'Engineering',
  NaturalScience = 'NaturalScience'
}

/** Published innovation whose target Subsectors intersect the current partner's affiliations. */
export interface MatchingInnovation {
  innovationId: string;
  title: string;
  productType: string;
  submittedAt: string | null;
  ownerDisplayName: string;
  targetSubsectors: string[];
}
```

**`src/Innoventity.Client/src/app/core/services/innovations.service.ts`** (T028, T035, T051)

```typescript
import { Injectable, signal } from '@angular/core';
import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { firstValueFrom } from 'rxjs';
import {
  InnovationDetail,
  InnovationListResponse,
  MatchingInnovation,
  SubmitInnovationResponse,
  CreateInnovationRequest,
  CreateInnovationResponse,
  UpdateInnovationRequest,
  UpdateInnovationResponse
} from '../models/innovation.model';
import { Result } from '../models/result.model';
import { environment } from '../../../environments/environment';

@Injectable({ providedIn: 'root' })
export class InnovationsService {
  // Private signals for state management
  private currentInnovationSignal = signal<InnovationDetail | null>(null);
  private loadingSignal = signal(false);
  private errorSignal = signal<string | null>(null);

  // Public computed signals
  currentInnovation = this.currentInnovationSignal.asReadonly();
  loading = this.loadingSignal.asReadonly();
  error = this.errorSignal.asReadonly();

  constructor(private http: HttpClient) {}

  async createInnovation(request: CreateInnovationRequest): Promise<Result<CreateInnovationResponse>> {
    try {
      const response = await firstValueFrom(
        this.http.post<CreateInnovationResponse>(`${environment.apiBaseUrl}/innovations`, request)
      );
      return { success: true, data: response };
    } catch (error) {
      let errorMessage = 'Failed to create innovation.';
      if (error instanceof HttpErrorResponse) {
        if (error.status === 400) {
          errorMessage = this.extractValidationMessage(error) ?? 'One or more fields are invalid.';
        } else if (error.status === 401) {
          errorMessage = 'Please log in to create an innovation.';
        } else if (error.status === 403) {
          errorMessage = 'Only Idea Generator actors can create innovations.';
        }
      }
      return { success: false, error: errorMessage };
    }
  }

  async updateInnovation(id: string, request: UpdateInnovationRequest): Promise<Result<UpdateInnovationResponse>> {
    try {
      const response = await firstValueFrom(
        this.http.put<UpdateInnovationResponse>(`${environment.apiBaseUrl}/innovations/${id}`, request)
      );
      return { success: true, data: response };
    } catch (error) {
      let errorMessage = 'Failed to update innovation.';
      if (error instanceof HttpErrorResponse) {
        if (error.status === 400) {
          errorMessage = this.extractValidationMessage(error) ?? 'One or more fields are invalid.';
        } else if (error.status === 401) {
          errorMessage = 'Please log in to update this innovation.';
        } else if (error.status === 403) {
          errorMessage = 'Only the innovation owner can update this innovation.';
        } else if (error.status === 409) {
          errorMessage = 'Only draft innovations can be edited.';
        }
      }
      return { success: false, error: errorMessage };
    }
  }

  /** Publishes a draft. An incomplete draft fails with one validationErrors message per unmet rule. */
  async submitInnovation(id: string): Promise<Result<SubmitInnovationResponse>> {
    try {
      const response = await firstValueFrom(
        this.http.patch<SubmitInnovationResponse>(`${environment.apiBaseUrl}/innovations/${id}/submit`, null)
      );
      return { success: true, data: response };
    } catch (error) {
      let errorMessage = 'Failed to submit innovation.';
      if (error instanceof HttpErrorResponse) {
        if (error.status === 400) {
          const errors = (error.error?.errors ?? {}) as Record<string, string[]>;
          return {
            success: false,
            error: 'This draft is not ready to submit yet.',
            validationErrors: Object.values(errors).flat()
          };
        } else if (error.status === 401) {
          errorMessage = 'Please log in to submit this innovation.';
        } else if (error.status === 403) {
          errorMessage = 'Only the innovation owner can submit this innovation.';
        } else if (error.status === 409) {
          errorMessage = 'This innovation is already published.';
        }
      }
      return { success: false, error: errorMessage };
    }
  }

  /** Published innovations intersecting the current partner actor's affiliations (FR-008). */
  async listMatchingInnovations(): Promise<Result<MatchingInnovation[]>> {
    try {
      const matches = await firstValueFrom(
        this.http.get<MatchingInnovation[]>(`${environment.apiBaseUrl}/innovations/matching`)
      );
      return { success: true, data: matches };
    } catch (error) {
      let errorMessage = 'Failed to load matching innovations.';
      if (error instanceof HttpErrorResponse && error.status === 401) {
        errorMessage = 'Please log in to view matching innovations.';
      }
      return { success: false, error: errorMessage };
    }
  }

  private extractValidationMessage(error: HttpErrorResponse): string | null {
    const errors = error.error?.errors as Record<string, string[]> | undefined;
    if (!errors) return null;
    const firstKey = Object.keys(errors)[0];
    return firstKey ? errors[firstKey][0] : null;
  }

  async listInnovations(params?: {
    taxonomyNodeId?: string;
    researchCategory?: string;
    page?: number;
    pageSize?: number;
  }): Promise<Result<InnovationListResponse>> {
    let httpParams = new HttpParams();
    if (params?.taxonomyNodeId) httpParams = httpParams.set('taxonomyNodeId', params.taxonomyNodeId);
    if (params?.researchCategory) httpParams = httpParams.set('researchCategory', params.researchCategory);
    if (params?.page) httpParams = httpParams.set('page', params.page.toString());
    if (params?.pageSize) httpParams = httpParams.set('pageSize', params.pageSize.toString());

    try {
      const response = await firstValueFrom(
        this.http.get<InnovationListResponse>(`${environment.apiBaseUrl}/innovations`, { params: httpParams })
      );
      return { success: true, data: response };
    } catch (error) {
      let errorMessage = 'Failed to load innovations.';
      if (error instanceof HttpErrorResponse && error.status === 401) {
        errorMessage = 'Please log in to view innovations.';
      }
      return { success: false, error: errorMessage };
    }
  }

  async getInnovationById(id: string): Promise<Result<InnovationDetail>> {
    this.loadingSignal.set(true);
    this.errorSignal.set(null);

    try {
      const innovation = await firstValueFrom(
        this.http.get<InnovationDetail>(`${environment.apiBaseUrl}/innovations/${id}`)
      );

      this.currentInnovationSignal.set(innovation);
      this.loadingSignal.set(false);

      return { success: true, data: innovation };
    } catch (error) {
      this.loadingSignal.set(false);

      let errorMessage = 'Failed to load innovation.';

      if (error instanceof HttpErrorResponse) {
        if (error.status === 404) {
          errorMessage = 'Innovation not found.';
        } else if (error.status === 401) {
          errorMessage = 'Please log in to view this innovation.';
        } else if (error.status === 403) {
          errorMessage = 'You do not have permission to view this innovation.';
        }
      }

      this.errorSignal.set(errorMessage);
      return { success: false, error: errorMessage };
    }
  }

  clearError(): void {
    this.errorSignal.set(null);
  }
}
```

**`tests/Innoventity.API.Tests/Integration/Features/Actors/IndustryAffiliationsTests.cs`** (T037, T056, T057)

```csharp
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
```

**`tests/Innoventity.API.Tests/Integration/Features/Industries/GetIndustriesTests.cs`** (T004, T032, T054)

```csharp
using System.Linq;
using System.Net;
using System.Net.Http.Json;
using Innoventity.API.Domain.Entities;
using Innoventity.API.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Innoventity.API.Tests.Integration.Features.Industries;

/// <summary>
/// Seed-integrity and taxonomy-tree contract tests for GET /industries (007-industry-taxonomy).
/// Spec: FR-001 (hierarchy + sibling uniqueness), FR-010 (10/20/41/114 seed graph).
/// </summary>
public class GetIndustriesTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factoryBase;

    public GetIndustriesTests(WebApplicationFactory<Program> factory)
    {
        _factoryBase = factory;
    }

    private WebApplicationFactory<Program> CreateFactory()
    {
        var dbName = $"TestDb_GetIndustries_{Guid.NewGuid()}";

        return _factoryBase.WithWebHostBuilder(builder =>
        {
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
                    options.UseInMemoryDatabase(dbName);
                });
            });
        });
    }

    /// <summary>
    /// FR-010: the seeded taxonomy contains exactly 10 Industries, 20 Supersectors,
    /// 41 Sectors, and 114 Subsectors, with "Pharmaceuticals" under "Pharmaceuticals &amp; Biotechnology".
    /// </summary>
    [Fact]
    public async Task Seed_Contains_Exact_Taxonomy_Counts()
    {
        var factory = CreateFactory();

        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await context.Database.EnsureCreatedAsync();

        var industryCount = await context.Set<Industry>().CountAsync();
        var superSectorCount = await context.Set<IndustrySuperSector>().CountAsync();
        var sectorCount = await context.Set<IndustrySector>().CountAsync();
        var subsectorCount = await context.Set<IndustrySubsector>().CountAsync();

        Assert.Equal(10, industryCount);
        Assert.Equal(20, superSectorCount);
        Assert.Equal(41, sectorCount);
        Assert.Equal(114, subsectorCount);

        var pharma = await context.Set<IndustrySubsector>()
            .Include(s => s.Sector)
            .FirstAsync(s => s.Name == "Pharmaceuticals");
        Assert.Equal("Pharmaceuticals & Biotechnology", pharma.Sector!.Name);

        await context.Database.EnsureDeletedAsync();
    }

    /// <summary>
    /// FR-001: no two sibling nodes under the same parent share a name, at any level.
    /// </summary>
    [Fact]
    public async Task Seed_Has_No_Duplicate_Sibling_Names_At_Any_Level()
    {
        var factory = CreateFactory();

        using var scope = factory.Services.CreateScope();
        var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await context.Database.EnsureCreatedAsync();

        var industryNames = await context.Set<Industry>().Select(i => i.Name).ToListAsync();
        Assert.Equal(industryNames.Count, industryNames.Distinct().Count());

        var superSectorGroups = await context.Set<IndustrySuperSector>()
            .GroupBy(ss => ss.IndustryId)
            .Select(g => g.Select(ss => ss.Name).ToList())
            .ToListAsync();
        Assert.All(superSectorGroups, names => Assert.Equal(names.Count, names.Distinct().Count()));

        var sectorGroups = await context.Set<IndustrySector>()
            .GroupBy(s => s.SuperSectorId)
            .Select(g => g.Select(s => s.Name).ToList())
            .ToListAsync();
        Assert.All(sectorGroups, names => Assert.Equal(names.Count, names.Distinct().Count()));

        var subsectorGroups = await context.Set<IndustrySubsector>()
            .GroupBy(s => s.SectorId)
            .Select(g => g.Select(s => s.Name).ToList())
            .ToListAsync();
        Assert.All(subsectorGroups, names => Assert.Equal(names.Count, names.Distinct().Count()));

        await context.Database.EnsureDeletedAsync();
    }

    /// <summary>
    /// GET /industries returns the full nested tree (FR-005 descendant filtering depends on this shape).
    /// Spec: contracts/industry-taxonomy.openapi.yaml Industry/IndustrySuperSector/IndustrySector/IndustrySubsector schemas.
    /// </summary>
    [Fact]
    public async Task GetIndustries_Returns_Nested_Tree_With_All_Levels()
    {
        var factory = CreateFactory();
        var client = factory.CreateClient();
        await EnsureSeededAsync(factory);

        var response = await client.GetAsync("/industries");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var tree = await response.Content.ReadFromJsonAsync<List<IndustryTreeResponse>>();
        Assert.NotNull(tree);
        Assert.Equal(10, tree!.Count);

        var oilAndGas = tree.First(i => i.Name == "Oil & Gas");
        Assert.Single(oilAndGas.SuperSectors);
        var oilAndGasSuperSector = oilAndGas.SuperSectors[0];
        Assert.Equal(3, oilAndGasSuperSector.Sectors.Count);
        var producers = oilAndGasSuperSector.Sectors.First(s => s.Name == "Oil & Gas Producers");
        Assert.Equal(2, producers.Subsectors.Count);
        Assert.Contains(producers.Subsectors, s => s.Name == "Exploration & Production");
    }

    /// <summary>
    /// Disabled nodes are left out of the tree, since it is the picker's only data source
    /// (FR-009 Edge Case, FR-011).
    /// </summary>
    [Fact]
    public async Task GetIndustries_Excludes_Disabled_Nodes()
    {
        var factory = CreateFactory();
        var client = factory.CreateClient();
        await EnsureSeededAsync(factory);

        using (var scope = factory.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var pipelines = await context.Set<IndustrySubsector>().SingleAsync(s => s.Name == "Pipelines");
            pipelines.Disable(await context.GetTaxonomyNodeUsageAsync(pipelines.Id));
            await context.SaveChangesAsync();
        }

        var tree = await client.GetFromJsonAsync<List<IndustryTreeResponse>>("/industries");

        var leafNames = tree!.SelectMany(i => i.SuperSectors).SelectMany(ss => ss.Sectors)
            .SelectMany(s => s.Subsectors).Select(s => s.Name).ToList();
        Assert.Equal(113, leafNames.Count);
        Assert.DoesNotContain("Pipelines", leafNames);
    }

    private static async Task EnsureSeededAsync(WebApplicationFactory<Program> factory)
    {
        using var scope = factory.Services.CreateScope();
        await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureCreatedAsync();
    }

    private record IndustryTreeResponse(string Id, string Name, List<SuperSectorTreeResponse> SuperSectors);
    private record SuperSectorTreeResponse(string Id, string Name, List<SectorTreeResponse> Sectors);
    private record SectorTreeResponse(string Id, string Name, List<SubsectorTreeResponse> Subsectors);
    private record SubsectorTreeResponse(string Id, string Name);

    /// <summary>The picker renders the tree as delivered, so every level is sorted by name.</summary>
    [Fact]
    public async Task GetIndustries_Every_Level_Is_Sorted_By_Name()
    {
        var factory = CreateFactory();
        await EnsureSeededAsync(factory);

        var tree = await factory.CreateClient().GetFromJsonAsync<List<IndustryTreeResponse>>("/industries");

        AssertSorted(tree!.Select(i => i.Name));
        foreach (var industry in tree!)
        {
            AssertSorted(industry.SuperSectors.Select(ss => ss.Name));
            foreach (var superSector in industry.SuperSectors)
            {
                AssertSorted(superSector.Sectors.Select(s => s.Name));
                foreach (var sector in superSector.Sectors)
                {
                    AssertSorted(sector.Subsectors.Select(s => s.Name));
                }
            }
        }

        static void AssertSorted(IEnumerable<string> names) => Assert.Equal(names.OrderBy(n => n), names);
    }
}
```

**`tests/Innoventity.API.Tests/Integration/Features/Industries/TaxonomyNodeGuardTests.cs`** (T007, T054, T055)

```csharp
using Innoventity.API.Domain.Entities;
using Innoventity.API.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Innoventity.API.Tests.Integration.Features.Industries;

/// <summary>
/// FR-009: a taxonomy node at any level can be neither disabled nor deleted while an Innovation
/// targets, or an Actor is affiliated with, a Subsector in its branch. The rule belongs to the
/// domain model (TaxonomyNode), not solely to EF's DeleteBehavior.Restrict.
/// Every node here is fetched without includes: a caller that forgets to load the references
/// must still be refused.
/// </summary>
public class TaxonomyNodeGuardTests : IDisposable
{
    private const string LeafId = "IND04-SS01-SC01-SB03";

    private readonly DbContextOptions<AppDbContext> _options = new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase($"TestDb_TaxonomyGuard_{Guid.NewGuid()}")
        .Options;

    private readonly AppDbContext _context;

    public TaxonomyNodeGuardTests()
    {
        _context = new AppDbContext(_options);
        _context.Database.EnsureCreated(); // applies the HasData taxonomy seed
        _context.ChangeTracker.Clear();
    }

    public void Dispose()
    {
        _context.Database.EnsureDeleted();
        _context.Dispose();
    }

    /// <summary>The leaf and each of its ancestors, against both kinds of reference.</summary>
    public static TheoryData<string, bool> EveryLevelAndReferenceKind()
    {
        var data = new TheoryData<string, bool>();
        foreach (var nodeId in new[] { "IND04", "IND04-SS01", "IND04-SS01-SC01", LeafId })
        {
            data.Add(nodeId, true);
            data.Add(nodeId, false);
        }
        return data;
    }

    private async Task ReferenceLeafAsync(bool byInnovation)
    {
        // A separate context, so the context under test never sees the reference being made.
        await using var context = new AppDbContext(_options);
        var leaf = await context.IndustrySubsectors.SingleAsync(s => s.Id == LeafId);
        var actor = new Actor(Guid.NewGuid())
        {
            Email = "guard-test@innoventity.dev",
            FirstName = "Guard",
            LastName = "Tester",
            ActorType = byInnovation ? ActorType.IdeaGenerator : ActorType.Manufacturing,
            PasswordHash = "hash",
            PasswordSalt = "salt"
        };
        context.Actors.Add(actor);

        if (byInnovation)
        {
            context.Innovations.Add(BuildInnovation(actor.Id, leaf));
        }
        else
        {
            actor.AffiliatedSubsectors.Add(leaf);
        }
        await context.SaveChangesAsync();
    }

    private static Innovation BuildInnovation(Guid ownerId, IndustrySubsector target) => new(Guid.NewGuid())
    {
        IdeaToken = Guid.NewGuid(),
        OwnerId = ownerId,
        IdeaSummary = new IdeaSummary
        {
            Title = "Guard Test Innovation",
            ProductType = "Test",
            ResearchBackground = "Background",
            ResearchCategory = ResearchCategory.Engineering,
            IprStatus = "None"
        },
        Product = new Product
        {
            ProductDescription = "d", TechnologyDescription = "d", ProductAdvantages = "d",
            DevelopmentPhase = "d", DevelopmentProcess = "d", TargetBeneficiaries = "d",
            ProductKeywords = "d", AdvantageKeywords = "d"
        },
        Market = new Market { TargetMarket = "m", TargetCustomerBase = "m", TargetCustomerType = "B2B" },
        CollaborationRequirement = new CollaborationRequirement { PartnersNeeded = "RD" },
        Status = InnovationStatus.Draft,
        CreatedAt = DateTimeOffset.UtcNow,
        TargetSubsectors = new List<IndustrySubsector> { target }
    };

    private async Task<TaxonomyNode> FetchWithoutIncludesAsync(string nodeId) =>
        (TaxonomyNode?)await _context.Industries.FindAsync(nodeId)
        ?? (TaxonomyNode?)await _context.IndustrySuperSectors.FindAsync(nodeId)
        ?? (TaxonomyNode?)await _context.IndustrySectors.FindAsync(nodeId)
        ?? await _context.IndustrySubsectors.SingleAsync(s => s.Id == nodeId);

    [Theory]
    [MemberData(nameof(EveryLevelAndReferenceKind))]
    public async Task Disable_NodeInUse_Throws(string nodeId, bool byInnovation)
    {
        await ReferenceLeafAsync(byInnovation);
        var node = await FetchWithoutIncludesAsync(nodeId);
        var usage = await _context.GetTaxonomyNodeUsageAsync(nodeId);

        var exception = Assert.Throws<InvalidOperationException>(() => node.Disable(usage));

        Assert.Contains($"Cannot disable '{node.Name}' ({nodeId}): it is in use", exception.Message);
        Assert.True(node.IsEnabled);
    }

    [Theory]
    [MemberData(nameof(EveryLevelAndReferenceKind))]
    public async Task Delete_NodeInUse_Throws(string nodeId, bool byInnovation)
    {
        await ReferenceLeafAsync(byInnovation);
        var node = await FetchWithoutIncludesAsync(nodeId);
        _context.Remove(node);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => _context.SaveChangesAsync());

        Assert.Contains($"Cannot delete '{node.Name}' ({nodeId}): it is in use", exception.Message);
    }

    [Fact]
    public async Task Delete_NodeInUse_ThroughSynchronousSave_Throws()
    {
        await ReferenceLeafAsync(byInnovation: true);
        _context.Remove(await FetchWithoutIncludesAsync(LeafId));

        var exception = Assert.Throws<InvalidOperationException>(() => _context.SaveChanges());

        Assert.Contains("it is in use", exception.Message);
    }

    /// <summary>With the references tracked, EF has an opinion of its own; the domain message must still win.</summary>
    [Fact]
    public async Task Delete_NodeInUse_WithReferencesLoaded_ThrowsTheSameMessage()
    {
        await ReferenceLeafAsync(byInnovation: true);
        var leaf = await _context.IndustrySubsectors
            .Include(s => s.TargetingInnovations)
            .SingleAsync(s => s.Id == LeafId);
        _context.Remove(leaf);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() => _context.SaveChangesAsync());

        Assert.Contains("it is in use", exception.Message);
    }

    [Theory]
    [InlineData("IND05")]
    [InlineData("IND05-SS01")]
    [InlineData("IND05-SS01-SC01")]
    [InlineData("IND05-SS01-SC01-SB01")]
    public async Task Disable_NodeInAnUnreferencedBranch_Succeeds(string nodeId)
    {
        await ReferenceLeafAsync(byInnovation: true); // a reference in another branch must not block this one
        var node = await FetchWithoutIncludesAsync(nodeId);

        node.Disable(await _context.GetTaxonomyNodeUsageAsync(nodeId));
        await _context.SaveChangesAsync();

        _context.ChangeTracker.Clear();
        Assert.False((await FetchWithoutIncludesAsync(nodeId)).IsEnabled);
    }

    [Fact]
    public async Task Delete_UnreferencedSubsector_Succeeds()
    {
        const string nodeId = "IND05-SS01-SC01-SB01";
        _context.Remove(await FetchWithoutIncludesAsync(nodeId));

        await _context.SaveChangesAsync();

        Assert.False(await _context.IndustrySubsectors.AnyAsync(s => s.Id == nodeId));
    }
}
```

**`tests/Innoventity.API.Tests/Integration/Features/Innovations/CreateInnovationTests.cs`** (T023, T056, T057)

```csharp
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
```

**`tests/Innoventity.API.Tests/Integration/Features/Innovations/ListInnovationsTests.cs`** (T031, T040, T053, T056, T059)

```csharp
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
```

**`tests/Innoventity.API.Tests/Integration/Features/Innovations/UpdateInnovationTests.cs`** (T023, T056, T057, T059)

```csharp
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
```

**`tests/Innoventity.API.Tests/Unit/Domain/Entities/IndustryTests.cs`** (T005, T054, T055)

```csharp
using Innoventity.API.Domain.Entities;

namespace Innoventity.API.Tests.Unit.Domain.Entities;

/// <summary>
/// Unit tests for the 4-level taxonomy hierarchy's required parent relationships (FR-001).
/// </summary>
public class IndustryTests
{
    [Fact]
    public void Industry_Should_Have_Required_Name_And_DefaultEnabled()
    {
        var industry = new Industry("IND01") { Name = "Oil & Gas" };

        Assert.Equal("IND01", industry.Id);
        Assert.Equal("Oil & Gas", industry.Name);
        Assert.True(industry.IsEnabled);
        Assert.NotNull(industry.SuperSectors);
        Assert.Empty(industry.SuperSectors);
    }

    [Fact]
    public void IndustrySuperSector_Should_RequireParentIndustryId()
    {
        var superSector = new IndustrySuperSector("IND01-SS01")
        {
            Name = "Oil & Gas",
            IndustryId = "IND01"
        };

        Assert.Equal("IND01", superSector.IndustryId);
        Assert.True(superSector.IsEnabled);
        Assert.Empty(superSector.Sectors);
    }

    [Fact]
    public void IndustrySector_Should_RequireParentSuperSectorId()
    {
        var sector = new IndustrySector("IND01-SS01-SC01")
        {
            Name = "Oil & Gas Producers",
            SuperSectorId = "IND01-SS01"
        };

        Assert.Equal("IND01-SS01", sector.SuperSectorId);
        Assert.True(sector.IsEnabled);
        Assert.Empty(sector.Subsectors);
    }

    [Fact]
    public void IndustrySubsector_Should_RequireParentSectorId_And_Have_No_Children()
    {
        var subsector = new IndustrySubsector("IND01-SS01-SC01-SB01")
        {
            Name = "Exploration & Production",
            SectorId = "IND01-SS01-SC01"
        };

        Assert.Equal("IND01-SS01-SC01", subsector.SectorId);
        Assert.True(subsector.IsEnabled);
        Assert.NotNull(subsector.TargetingInnovations);
        Assert.NotNull(subsector.AffiliatedActors);
    }

    [Fact]
    public void Disable_And_EnsureDeletable_Should_Refuse_A_Referenced_Node()
    {
        var industry = new Industry("IND01") { Name = "Oil & Gas" };
        var inUse = new TaxonomyNodeUsage("IND01", IsReferenced: true);

        Assert.Throws<InvalidOperationException>(() => industry.Disable(inUse));
        Assert.Throws<InvalidOperationException>(() => industry.EnsureDeletable(inUse));
        Assert.True(industry.IsEnabled);
    }

    [Fact]
    public void Disable_Should_Refuse_Usage_Read_For_A_Different_Node()
    {
        var industry = new Industry("IND01") { Name = "Oil & Gas" };

        var exception = Assert.Throws<ArgumentException>(
            () => industry.Disable(new TaxonomyNodeUsage("IND02", IsReferenced: false)));

        Assert.Contains("Usage of 'IND02' was supplied for node 'IND01'.", exception.Message);
        Assert.True(industry.IsEnabled);
    }

    [Fact]
    public void FourLevelChain_Should_LinkViaExplicitForeignKeys()
    {
        var industry = new Industry("IND01") { Name = "Oil & Gas" };
        var superSector = new IndustrySuperSector("IND01-SS01") { Name = "Oil & Gas", IndustryId = industry.Id };
        var sector = new IndustrySector("IND01-SS01-SC01") { Name = "Oil & Gas Producers", SuperSectorId = superSector.Id };
        var subsector = new IndustrySubsector("IND01-SS01-SC01-SB01") { Name = "Exploration & Production", SectorId = sector.Id };

        industry.SuperSectors.Add(superSector);
        superSector.Sectors.Add(sector);
        sector.Subsectors.Add(subsector);

        Assert.Equal(industry.Id, superSector.IndustryId);
        Assert.Equal(superSector.Id, sector.SuperSectorId);
        Assert.Equal(sector.Id, subsector.SectorId);
        Assert.Single(industry.SuperSectors);
        Assert.Single(superSector.Sectors);
        Assert.Single(sector.Subsectors);
    }
}
```

---

## Checklist

- [x] T001: Verify active feature directory/branch — already complete
- [x] T002: Record canonical seed source — already complete
- [x] T003: Inventory existing flat Industry references — already complete
- [ ] T004: Seed-integrity and sibling-uniqueness red tests
- [ ] T005: Hierarchy-parent unit tests
- [ ] T006: `Innovation.TargetSubsectors` and submission-readiness red tests
- [ ] T007: FR-009 domain-guard red tests
- [ ] T008: `Industry` becomes the hierarchy root
- [ ] T009: `IndustrySuperSector` entity
- [ ] T010: `IndustrySector` entity
- [ ] T011: `IndustrySubsector` entity (leaf)
- [ ] T012: Replace `Innovation.TargetIndustries` with `Innovation.TargetSubsectors`
- [ ] T013: Add `Actor.AffiliatedSubsectors`
- [ ] T014: Configure the taxonomy hierarchy, join tables, and `DeleteBehavior.Restrict`
- [ ] T015: Map every canonical-JSON `industries` entry
- [ ] T016: Map every canonical-JSON `superSectors` entry
- [ ] T017: Map every canonical-JSON `sectors` entry
- [ ] T018: Map every canonical-JSON `subsectors` entry
- [ ] T019: Deterministic seed methods, called from EF model configuration
- [ ] T020: Replace legacy Electronics/Renewable-Energy demo-seed references
- [ ] T021: Generate the EF Core migration
- [ ] T022: Model snapshot update
- [ ] T023: Create/update Subsector-targeting red tests, including disabled-ID rejection
- [ ] T024: Submission zero-Subsector readiness test
- [ ] T025: Replace create/update target IDs and validation, rejecting disabled IDs
- [ ] T026: Submission validation and leaf-readiness checks
- [ ] T027: Return leaf Subsector references instead of flat Industry references
- [ ] T028: Add `createInnovation`/`updateInnovation` methods and target-Subsector types
- [ ] T029: `IndustriesService` and the reusable `industry-subsector-picker` component
- [ ] T030: Innovation create/edit form hosting the picker
- [ ] T031: List-filter red tests for descendant branch, exact leaf, and empty-results
- [ ] T032: Taxonomy-tree contract tests
- [ ] T033: Replace `industryId` filtering with `taxonomyNodeId` descendant resolution
- [ ] T034: Replace the flat `/industries` response with nested taxonomy data
- [ ] T035: Update Angular discovery filter parameters
- [ ] T036: Discovery UI — filter-mode picker, branch/leaf display, empty-results message
- [ ] T037: Affiliation integration red tests
- [ ] T038: Current-actor affiliation GET/PUT vertical slice
- [ ] T039: `ActorAffiliationsService` and the profile `industry-affiliations` component
- [ ] T040: Matching-integration red tests
- [ ] T041: `/innovations/matching` direct intersection filtering
- [ ] T042: Matching-innovations Angular view
- [ ] T043: Verify every seed innovation has at least one valid leaf Subsector (SC-004)
- [ ] T044: Verify no demo actor type or legacy industry scenario hits a dead-end picker (SC-005)
- [ ] T045: Update existing flat Industry fixtures and assertions across remaining tests
- [ ] T046: Run the taxonomy quickstart and document observed counts
- [ ] T047: Backend test suite and release build
- [ ] T048: Frontend test suite and E2E run
- [ ] T049: Review the migration and public DTO changes for the breaking flat-Industry replacement
- [ ] T050: Let R&D actors sign in from the client
- [ ] T051: Make a draft publishable from the client
- [ ] T052: Add in-app navigation to the new pages
- [ ] T053: Make every filtered match reachable
- [ ] T054: Stop `Disable()` succeeding when references were not loaded
- [ ] T055: Guard deletion of a referenced taxonomy node in the domain model
- [ ] T056: Bring the 007 handlers and entities into mutation testing at 80% or more
- [ ] T057: Reject a Subsector whose branch is disabled
- [ ] T058: Add Playwright tests for the taxonomy journeys
- [ ] T059: Align the declared response types and the README with the API
