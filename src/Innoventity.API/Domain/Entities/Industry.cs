namespace Innoventity.API.Domain.Entities;

/// <summary>
/// Top-level industry classification node; root of the 4-level taxonomy hierarchy
/// (Industry -&gt; IndustrySuperSector -&gt; IndustrySector -&gt; IndustrySubsector) (007-industry-taxonomy FR-001).
/// Inherits identity-based equality from EntityBase&lt;string&gt; (R9.1).
/// </summary>
public class Industry : TaxonomyNode
{
    public Industry() : base()
    {
    }

    public Industry(string id) : base(id)
    {
    }

    /// <summary>
    /// Zero or more child Supersectors.
    /// </summary>
    public ICollection<IndustrySuperSector> SuperSectors { get; set; } = new List<IndustrySuperSector>();
}
