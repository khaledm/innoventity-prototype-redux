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
