using Innoventity.API.Domain.Entities;
using Innoventity.API.Infrastructure.Authentication;
using Innoventity.API.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Innoventity.API.Features.Innovations;

/// <summary>
/// GET /innovations/matching - published innovations whose target Subsectors intersect the
/// current partner actor's affiliations (007-industry-taxonomy FR-008). A plain
/// set-intersection filter, explicitly not a scored or ranked recommendation engine.
/// </summary>
public static class ListMatchingInnovations
{
    public static void MapListMatchingInnovations(this WebApplication app)
    {
        app.MapGet("/innovations/matching", HandleAsync)
            .RequireAuthorization()
            .AddEndpointFilter<ActorResolutionFilter>()
            .WithName("ListMatchingInnovations")
            .WithTags("Innovations")
            .WithOpenApi()
            .Produces<List<MatchingInnovationResponse>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
    }

    private static async Task<IResult> HandleAsync(HttpContext httpContext, AppDbContext context)
    {
        var actor = httpContext.GetCurrentActor();
        if (!actor.IsEligibleForIndustryAffiliation())
        {
            return Results.Problem(
                statusCode: StatusCodes.Status403Forbidden,
                title: "Forbidden",
                detail: "Only Manufacturing, Sales & Marketing, and R&D actors can view matching innovations.");
        }

        var matches = await context.Innovations
            .Include(i => i.Owner)
            .Include(i => i.TargetSubsectors)
            .Where(i => i.Status == InnovationStatus.Published)
            .Where(i => i.TargetSubsectors.Any(s => s.AffiliatedActors.Any(a => a.Id == actor.Id)))
            .OrderByDescending(i => i.SubmittedAt)
            .ToListAsync();

        return Results.Ok(matches.Select(i => new MatchingInnovationResponse(
            i.Id,
            i.IdeaSummary.Title,
            i.IdeaSummary.ProductType,
            i.SubmittedAt,
            i.Owner?.DisplayName ?? string.Empty,
            i.TargetSubsectors.Select(s => s.Name).ToList())));
    }
}

/// <param name="InnovationId">Innovation identifier</param>
/// <param name="Title">Innovation title</param>
/// <param name="ProductType">Product type</param>
/// <param name="SubmittedAt">Publication timestamp</param>
/// <param name="OwnerDisplayName">Display name of the innovation owner</param>
/// <param name="TargetSubsectors">Names of every Subsector the innovation targets</param>
public record MatchingInnovationResponse(
    Guid InnovationId,
    string Title,
    string ProductType,
    DateTimeOffset? SubmittedAt,
    string OwnerDisplayName,
    List<string> TargetSubsectors);
