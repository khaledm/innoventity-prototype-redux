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
