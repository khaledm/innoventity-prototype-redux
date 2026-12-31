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
            // The offset is a long because a very large page would overflow an int. Past the last
            // match there is nothing to read, and below it the offset always fits an int again.
            var offset = (long)(page - 1) * pageSize;
            List<Innovation> innovations = offset >= totalCount
                ? []
                : await query
                    .OrderByDescending(i => i.SubmittedAt) // Most recent first
                    .ThenBy(i => i.Id) // Unique tie-breaker: no innovation is repeated or skipped between pages (SC-002)
                    .Skip((int)offset)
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
