using System.ComponentModel.DataAnnotations;

namespace Innoventity.API.Domain.Entities;

/// <summary>
/// Third-level taxonomy node; belongs to exactly one Supersector (007-industry-taxonomy FR-001).
/// </summary>
public class IndustrySector : TaxonomyNode
{
    public IndustrySector() : base()
    {
    }

    public IndustrySector(string id) : base(id)
    {
    }

    [Required]
    public required string SuperSectorId { get; set; }

    public IndustrySuperSector? SuperSector { get; set; }

    public ICollection<IndustrySubsector> Subsectors { get; set; } = new List<IndustrySubsector>();
}
