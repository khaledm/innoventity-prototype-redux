using System.ComponentModel.DataAnnotations;

namespace Innoventity.API.Domain.Entities;

/// <summary>
/// Leaf-level taxonomy node targeted by Innovations and declared by Actors
/// (007-industry-taxonomy FR-001, FR-002, FR-006). Belongs to exactly one Sector.
/// </summary>
public class IndustrySubsector : TaxonomyNode
{
    public IndustrySubsector() : base()
    {
    }

    public IndustrySubsector(string id) : base(id)
    {
    }

    [Required]
    public required string SectorId { get; set; }

    public IndustrySector? Sector { get; set; }

    /// <summary>
    /// Inverse navigation: Innovations whose target Subsectors include this node.
    /// Populated only when explicitly included.
    /// </summary>
    public ICollection<Innovation> TargetingInnovations { get; set; } = new List<Innovation>();

    /// <summary>
    /// Inverse navigation: Actors whose affiliations include this node.
    /// Populated only when explicitly included.
    /// </summary>
    public ICollection<Actor> AffiliatedActors { get; set; } = new List<Actor>();
}
