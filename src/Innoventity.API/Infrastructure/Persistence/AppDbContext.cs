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
