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
