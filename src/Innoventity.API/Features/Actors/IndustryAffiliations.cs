using Innoventity.API.Domain.Entities;
using Innoventity.API.Features.Industries;
using Innoventity.API.Infrastructure.Authentication;
using Innoventity.API.Infrastructure.Persistence;

namespace Innoventity.API.Features.Actors;

/// <summary>
/// GET/PUT /actors/me/industry-affiliations - the current partner actor's Subsector
/// affiliations (007-industry-taxonomy FR-006). Other actor types get 403 (FR-007).
/// </summary>
public static class IndustryAffiliations
{
    public static void MapIndustryAffiliations(this WebApplication app)
    {
        app.MapGet("/actors/me/industry-affiliations", GetAsync)
            .RequireAuthorization()
            .AddEndpointFilter<ActorResolutionFilter>()
            .WithName("GetIndustryAffiliations")
            .WithTags("Actors")
            .WithOpenApi()
            .Produces<List<AffiliationResponse>>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);

        app.MapPut("/actors/me/industry-affiliations", PutAsync)
            .RequireAuthorization()
            .AddEndpointFilter<ActorResolutionFilter>()
            .WithName("UpdateIndustryAffiliations")
            .WithTags("Actors")
            .WithOpenApi()
            .Produces<List<AffiliationResponse>>(StatusCodes.Status200OK)
            .ProducesValidationProblem()
            .ProducesProblem(StatusCodes.Status401Unauthorized)
            .ProducesProblem(StatusCodes.Status403Forbidden);
    }

    private static async Task<IResult> GetAsync(HttpContext httpContext, AppDbContext context)
    {
        var actor = httpContext.GetCurrentActor();
        if (!actor.IsEligibleForIndustryAffiliation())
        {
            return Forbidden();
        }

        await context.Entry(actor).Collection(a => a.AffiliatedSubsectors).LoadAsync();
        return Results.Ok(ToResponse(actor));
    }

    /// <summary>Replaces the full affiliation set; an empty list removes every affiliation.</summary>
    private static async Task<IResult> PutAsync(
        AffiliationUpdateRequest request, HttpContext httpContext, AppDbContext context)
    {
        var actor = httpContext.GetCurrentActor();
        if (!actor.IsEligibleForIndustryAffiliation())
        {
            return Forbidden();
        }

        if (request.SubsectorIds == null)
        {
            return Invalid("subsectorIds is required; send an empty list to remove every affiliation.");
        }

        var (subsectors, error) = await context.FindSelectableSubsectorsAsync(request.SubsectorIds);
        if (error != null)
        {
            return Invalid(error);
        }

        await context.Entry(actor).Collection(a => a.AffiliatedSubsectors).LoadAsync();
        actor.AffiliatedSubsectors.Clear();
        foreach (var subsector in subsectors)
        {
            actor.AffiliatedSubsectors.Add(subsector);
        }
        await context.SaveChangesAsync();

        return Results.Ok(ToResponse(actor));
    }

    private static List<AffiliationResponse> ToResponse(Actor actor) =>
        actor.AffiliatedSubsectors
            .OrderBy(s => s.Name)
            .Select(s => new AffiliationResponse(s.Id, s.Name))
            .ToList();

    private static IResult Invalid(string message) =>
        Results.ValidationProblem(new Dictionary<string, string[]> { ["subsectorIds"] = [message] });

    private static IResult Forbidden() =>
        Results.Problem(
            statusCode: StatusCodes.Status403Forbidden,
            title: "Forbidden",
            detail: "Only Manufacturing, Sales & Marketing, and R&D actors may declare industry affiliations.");
}

/// <summary>Request body for PUT /actors/me/industry-affiliations</summary>
public record AffiliationUpdateRequest
{
    /// <summary>Leaf Subsector IDs that replace the current affiliations (required, may be empty)</summary>
    public List<string>? SubsectorIds { get; init; }
}

/// <param name="SubsectorId">Subsector identifier</param>
/// <param name="Name">Subsector name</param>
public record AffiliationResponse(string SubsectorId, string Name);
