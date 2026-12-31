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
