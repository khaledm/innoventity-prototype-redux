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
