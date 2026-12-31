using Innoventity.API.Domain.Entities;

namespace Innoventity.API.Features.Innovations;

/// <summary>
/// The nested <c>ideaSummary</c> object shared by the update and list responses.
/// </summary>
/// <param name="Title">Innovation title</param>
/// <param name="ProductType">Product type</param>
/// <param name="ResearchCategory">Management, Engineering or NaturalScience</param>
public record IdeaSummaryResponse(string Title, string ProductType, string ResearchCategory)
{
    public static IdeaSummaryResponse From(IdeaSummary summary) =>
        new(summary.Title, summary.ProductType, summary.ResearchCategory.ToString());
}
