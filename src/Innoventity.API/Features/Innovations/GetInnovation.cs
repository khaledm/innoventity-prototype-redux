using System.Security.Claims;
using Innoventity.API.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Innoventity.API.Domain.Entities;

namespace Innoventity.API.Features.Innovations;

/// <summary>
/// GET /innovations/{id} - View innovation details (Phase 0: read-only, authenticated-only)
/// Spec: §R3.1, §R3.2, §R3.3, §R3.4
/// </summary>
public static class GetInnovation
{
    /// <summary>
    /// Register the GET /innovations/{id} endpoint
    /// </summary>
    public static void MapGetInnovation(this WebApplication app)
    {
        app.MapGet("/innovations/{id}", async (
            [FromRoute] Guid id,
            ClaimsPrincipal user,
            AppDbContext context) =>
        {
            // Extract actor ID from JWT claims
            var actorIdClaim = user.FindFirst("actorId")?.Value;
            if (actorIdClaim == null || !Guid.TryParse(actorIdClaim, out var actorId))
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status401Unauthorized,
                    title: "Unauthorized",
                    detail: "Invalid actor ID in authentication token.");
            }

            // T056: Validation for non-existent innovation ID
            var innovation = await context.Innovations
                .Include(i => i.Owner)
                .Include(i => i.TargetSubsectors)
                .FirstOrDefaultAsync(i => i.Id == id);

            if (innovation == null)
            {
                return Results.NotFound();
            }

            // R3.1: a draft is visible only to its owner. 404 rather than 403, so the reply does
            // not confirm that the draft exists.
            var isOwner = innovation.OwnerId == actorId;
            if (innovation.Status == InnovationStatus.Draft && !isOwner)
            {
                return Results.NotFound();
            }

            // Return innovation with all details
            return Results.Ok(new
            {
                id = innovation.Id,
                ideaToken = innovation.IdeaToken,
                ownerId = innovation.OwnerId,
                owner = innovation.Owner != null ? new
                {
                    id = innovation.Owner.Id,
                    firstName = innovation.Owner.FirstName,
                    lastName = innovation.Owner.LastName,
                    displayName = innovation.Owner.DisplayName,
                    email = isOwner ? innovation.Owner.Email : null, // R8.3: not shared with other actors
                    actorType = innovation.Owner.ActorType.ToString()
                } : null,
                ideaSummary = new
                {
                    title = innovation.IdeaSummary.Title,
                    productType = innovation.IdeaSummary.ProductType,
                    researchBackground = innovation.IdeaSummary.ResearchBackground,
                    researchCategory = innovation.IdeaSummary.ResearchCategory.ToString(),
                    iprStatus = innovation.IdeaSummary.IprStatus
                },
                product = new
                {
                    productDescription = innovation.Product.ProductDescription,
                    technologyDescription = innovation.Product.TechnologyDescription,
                    productAdvantages = innovation.Product.ProductAdvantages,
                    developmentPhase = innovation.Product.DevelopmentPhase,
                    developmentProcess = innovation.Product.DevelopmentProcess,
                    targetBeneficiaries = innovation.Product.TargetBeneficiaries,
                    productKeywords = innovation.Product.ProductKeywords,
                    advantageKeywords = innovation.Product.AdvantageKeywords
                },
                market = new
                {
                    targetMarket = innovation.Market.TargetMarket,
                    targetCustomerBase = innovation.Market.TargetCustomerBase,
                    targetCustomerType = innovation.Market.TargetCustomerType,
                    relevantMarketSize = innovation.Market.RelevantMarketSize,
                    potentialMarketSize = innovation.Market.PotentialMarketSize
                },
                collaborationRequirement = new
                {
                    partnersNeeded = innovation.CollaborationRequirement.PartnersNeeded
                },
                status = innovation.Status.ToString(),
                createdAt = innovation.CreatedAt,
                submittedAt = innovation.SubmittedAt,
                targetSubsectors = innovation.TargetSubsectors.Select(s => new
                {
                    subsectorId = s.Id,
                    name = s.Name
                }).ToList()
            });
        })
        .RequireAuthorization() // T055: Add [Authorize] attribute
        .WithName("GetInnovation")
        .WithTags("Innovations")
        .WithOpenApi();
    }
}
