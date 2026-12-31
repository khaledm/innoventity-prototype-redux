using System.Security.Claims;
using Innoventity.API.Domain.Entities;
using Innoventity.API.Features.Industries;
using Innoventity.API.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Innoventity.API.Features.Innovations;

/// <summary>
/// PUT /innovations/{id} - Update innovation draft (Phase 0.6: US2 - Innovation Draft Management)
/// Spec: §US2 Acceptance Scenarios 2-3, §R2.2 (ownership validation)
/// </summary>
public static class UpdateInnovation
{
    /// <summary>
    /// Register the PUT /innovations/{id} endpoint
    /// </summary>
    public static void MapUpdateInnovation(this WebApplication app)
    {
        app.MapPut("/innovations/{id:guid}", async (
            Guid id,
            [FromBody] UpdateInnovationRequest request,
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

            // Query innovation from database
            var innovation = await context.Innovations
                .Include(i => i.TargetSubsectors)
                .FirstOrDefaultAsync(i => i.Id == id);

            // Return 404 if innovation doesn't exist (T006 Requirement)
            if (innovation == null)
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status404NotFound,
                    title: "Not Found",
                    detail: $"Innovation with ID {id} not found.");
            }

            // Ownership validation: Check OwnerId matches authenticated actor (Spec §US2 Scenario 3)
            if (innovation.OwnerId != actorId)
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status403Forbidden,
                    title: "Forbidden",
                    detail: "Only the innovation owner can update this innovation.");
            }

            // Status validation: Only Draft innovations can be edited (T006 Requirement)
            if (innovation.Status != InnovationStatus.Draft)
            {
                return Results.Problem(
                    statusCode: StatusCodes.Status409Conflict,
                    title: "Conflict",
                    detail: "Only draft innovations can be edited. Published innovations cannot be modified.");
            }

            // Partial update logic: Update only provided fields (null = no change, except that null clears a market size)
            if (request.ResearchCategory != null &&
                !Enum.TryParse<ResearchCategory>(request.ResearchCategory, ignoreCase: true, out _))
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["researchCategory"] = new[] { "Must be one of: Management, Engineering, NaturalScience" }
                });
            }

            // Reject unknown or disabled target Subsector IDs (007-industry-taxonomy FR-009)
            var (targetSubsectors, subsectorError) =
                await context.FindSelectableSubsectorsAsync(request.TargetSubsectorIds ?? []);
            if (subsectorError != null)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["targetSubsectorIds"] = new[] { subsectorError }
                });
            }

            innovation.IdeaSummary = new IdeaSummary()
             {
                Title = request.Title ?? innovation.IdeaSummary.Title,
                ProductType = request.ProductType ?? innovation.IdeaSummary.ProductType,
                IprStatus = request.HasIPR.HasValue ? (request.HasIPR.Value ? "Patent Pending" : "None") : innovation.IdeaSummary.IprStatus,
                ResearchCategory = request.ResearchCategory != null ? Enum.Parse<ResearchCategory>(request.ResearchCategory, ignoreCase: true) : innovation.IdeaSummary.ResearchCategory,
                ResearchBackground = request.ResearchBackground ?? innovation.IdeaSummary.ResearchBackground
                
             };

             innovation.Product = new Product()
             {
                ProductDescription = request.ProductDescription ?? innovation.Product.ProductDescription,
                TechnologyDescription = request.TechnologyDescription ?? innovation.Product.TechnologyDescription,
                ProductAdvantages = request.ProductAdvantages ?? innovation.Product.ProductAdvantages,
                DevelopmentPhase = request.DevelopmentPhase ?? innovation.Product.DevelopmentPhase,
                DevelopmentProcess = request.DevelopmentProcess ?? innovation.Product.DevelopmentProcess,
                TargetBeneficiaries = request.TargetBeneficiaries ?? innovation.Product.TargetBeneficiaries,
                ProductKeywords = request.ProductKeywords ?? innovation.Product.ProductKeywords,
                AdvantageKeywords = request.AdvantageKeywords ?? innovation.Product.AdvantageKeywords
             };

             innovation.Market = new Market()
             {
                TargetMarket = request.TargetMarket ?? innovation.Market.TargetMarket,
                TargetCustomerBase = request.TargetCustomerBase ?? innovation.Market.TargetCustomerBase,
                
                TargetCustomerType = request.TargetCustomerType ?? innovation.Market.TargetCustomerType,
                RelevantMarketSize = request.HasRelevantMarketSize ? request.RelevantMarketSize : innovation.Market.RelevantMarketSize,
                PotentialMarketSize = request.HasPotentialMarketSize ? request.PotentialMarketSize : innovation.Market.PotentialMarketSize
             };

             innovation.CollaborationRequirement = new CollaborationRequirement()
             {
                PartnersNeeded = request.PartnersNeeded != null ? (request.PartnersNeeded.Any() ? string.Join(",", request.PartnersNeeded) : null) : innovation.CollaborationRequirement?.PartnersNeeded
             };

            // Replace target Subsectors if provided (null = no change, empty list = clear all)
            if (request.TargetSubsectorIds != null)
            {
                innovation.TargetSubsectors.Clear();

                foreach (var subsector in targetSubsectors)
                {
                    innovation.TargetSubsectors.Add(subsector);
                }
            }

            // Note: Innovation entity in Phase 0.6 doesn't have UpdatedAt property
            // It will be added in future phases if needed
            await context.SaveChangesAsync();

            // Return 200 OK with updated innovation details (Spec §US2 API Contract)
            return Results.Ok(new UpdateInnovationResponse
            {
                InnovationId = innovation.Id,
                IdeaSummary = IdeaSummaryResponse.From(innovation.IdeaSummary),
                Status = innovation.Status.ToString(),
                ModifiedAt = DateTimeOffset.UtcNow, // Use current timestamp for response
                OwnerId = innovation.OwnerId
            });
        })
        .RequireAuthorization() // Requires authentication
        .WithName("UpdateInnovation")
        .WithTags("Innovations")
        .WithOpenApi()
        .Produces<UpdateInnovationResponse>(StatusCodes.Status200OK)
        .ProducesProblem(StatusCodes.Status400BadRequest)
        .ProducesProblem(StatusCodes.Status401Unauthorized)
        .ProducesProblem(StatusCodes.Status403Forbidden)
        .ProducesProblem(StatusCodes.Status404NotFound)
        .ProducesProblem(StatusCodes.Status409Conflict);
    }
}

/// <summary>
/// Request DTO for updating innovation draft (Spec §US2 API Contract)
/// </summary>
/// <remarks>
/// All fields are optional - partial update pattern. Null values indicate "no change".
/// Only Draft status innovations can be updated (T006 requirement).
/// </remarks>
public record UpdateInnovationRequest
{
    /// <summary>
    /// Innovation title (optional - null = no change)
    /// </summary>
    public string? Title { get; init; }

    /// <summary>
    /// Product type description (optional - null = no change)
    /// </summary>
    public string? ProductType { get; init; }

    /// <summary>
    /// Research category: Management, Engineering, or NaturalScience (optional - null = no change)
    /// </summary>
    public string? ResearchCategory { get; init; }

    /// <summary>
    /// Research background description (optional - null = no change)
    /// </summary>
    public string? ResearchBackground { get; init; }

    /// <summary>
    /// IPR declaration - has intellectual property rights (optional - null = no change)
    /// </summary>
    public bool? HasIPR { get; init; }

    /// <summary>
    /// Product description (optional - null = no change)
    /// </summary>
    public string? ProductDescription { get; init; }

    /// <summary>
    /// Technology description (optional - null = no change)
    /// </summary>
    public string? TechnologyDescription { get; init; }

    /// <summary>
    /// Product advantages (optional - null = no change)
    /// </summary>
    public string? ProductAdvantages { get; init; }

    /// <summary>
    /// Development phase (optional - null = no change)
    /// </summary>
    public string? DevelopmentPhase { get; init; }

    /// <summary>
    /// Development process (optional - null = no change)
    /// </summary>
    public string? DevelopmentProcess { get; init; }

    /// <summary>
    /// Target market description (optional - null = no change)
    /// </summary>
    public string? TargetMarket { get; init; }

    /// <summary>
    /// Target customer base (optional - null = no change)
    /// </summary>
    public string? TargetCustomerBase { get; init; }

    /// <summary>
    /// Target beneficiaries (optional - null = no change)
    /// </summary>
    public string? TargetBeneficiaries { get; init; }

    /// <summary>
    /// Target customer type: B2B, B2C, B2G (optional - null = no change)
    /// </summary>
    public string? TargetCustomerType { get; init; }

    /// <summary>
    /// Relevant market size in USD (optional - omitted = no change, null = clear)
    /// </summary>
    public decimal? RelevantMarketSize
    {
        get => _relevantMarketSize;
        init
        {
            _relevantMarketSize = value;
            HasRelevantMarketSize = true;
        }
    }
    private readonly decimal? _relevantMarketSize;

    /// <summary>True if the body named the field, even as null: the setter only runs for fields that are present</summary>
    internal bool HasRelevantMarketSize { get; private init; }

    /// <summary>
    /// Potential market size in USD (optional - omitted = no change, null = clear)
    /// </summary>
    public decimal? PotentialMarketSize
    {
        get => _potentialMarketSize;
        init
        {
            _potentialMarketSize = value;
            HasPotentialMarketSize = true;
        }
    }
    private readonly decimal? _potentialMarketSize;

    /// <summary>True if the body named the field, even as null: the setter only runs for fields that are present</summary>
    internal bool HasPotentialMarketSize { get; private init; }

    /// <summary>
    /// Product keywords for discoverability (optional - null = no change)
    /// </summary>
    public string? ProductKeywords { get; init; }

    /// <summary>
    /// Advantage keywords (optional - null = no change)
    /// </summary>
    public string? AdvantageKeywords { get; init; }

    /// <summary>
    /// Target leaf Subsector IDs (optional - null = no change, empty list = clear all) (007-industry-taxonomy FR-002).
    /// </summary>
    public List<string>? TargetSubsectorIds { get; init; }

    /// <summary>
    /// Partners needed: RD, Manufacturing, SalesMarketing, Investor (optional - null = no change)
    /// </summary>
    public List<string>? PartnersNeeded { get; init; }
}

/// <summary>
/// Response DTO for updated innovation (Spec §US2 API Contract)
/// </summary>
public record UpdateInnovationResponse
{
    /// <summary>
    /// Innovation ID
    /// </summary>
    public required Guid InnovationId { get; init; }

    /// <summary>
    /// Updated title, product type and research category
    /// </summary>
    public required IdeaSummaryResponse IdeaSummary { get; init; }

    /// <summary>
    /// Innovation status (should be Draft after update)
    /// </summary>
    public required string Status { get; init; }

    /// <summary>
    /// Modification timestamp (T006 requirement)
    /// </summary>
    public required DateTimeOffset ModifiedAt { get; init; }

    /// <summary>
    /// Owner actor ID
    /// </summary>
    public required Guid OwnerId { get; init; }
}
