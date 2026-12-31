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
