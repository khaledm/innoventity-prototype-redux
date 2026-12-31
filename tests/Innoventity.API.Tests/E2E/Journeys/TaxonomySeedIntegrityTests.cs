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
