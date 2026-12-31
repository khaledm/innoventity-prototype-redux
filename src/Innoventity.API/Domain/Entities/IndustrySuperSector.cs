using System.ComponentModel.DataAnnotations;

namespace Innoventity.API.Domain.Entities;

/// <summary>
/// Second-level taxonomy node; belongs to exactly one Industry (007-industry-taxonomy FR-001).
/// </summary>
public class IndustrySuperSector : TaxonomyNode
{
    public IndustrySuperSector() : base()
    {
    }

    public IndustrySuperSector(string id) : base(id)
    {
    }

    [Required]
    public required string IndustryId { get; set; }

    public Industry? Industry { get; set; }

    public ICollection<IndustrySector> Sectors { get; set; } = new List<IndustrySector>();
}
