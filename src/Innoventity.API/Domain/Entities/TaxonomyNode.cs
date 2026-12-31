using System.ComponentModel.DataAnnotations;
using Innoventity.API.Domain.Common;

namespace Innoventity.API.Domain.Entities;

/// <summary>
/// What the four taxonomy levels share: a name, an enabled flag, and the FR-009 rule that a
/// node in use can be neither disabled nor deleted. Not an EF entity itself; each level keeps
/// its own table.
/// </summary>
public abstract class TaxonomyNode : EntityBase<string>
{
    protected TaxonomyNode() : base()
    {
    }

    protected TaxonomyNode(string id) : base(id)
    {
    }

    [Required]
    [MaxLength(200)]
    public required string Name { get; set; }

    /// <summary>
    /// Enabled by default. Init-only: after construction, <see cref="Disable"/> is the only
    /// way to turn a node off, so the FR-009 guard cannot be bypassed.
    /// </summary>
    public bool IsEnabled { get => _isEnabled; init => _isEnabled = value; }
    private bool _isEnabled = true;

    /// <summary>
    /// Disables this node unless it is in use (FR-009). The caller has to supply the usage,
    /// read with <c>AppDbContext.GetTaxonomyNodeUsageAsync</c>, so navigations that were never
    /// loaded cannot be mistaken for "unreferenced".
    /// </summary>
    public void Disable(TaxonomyNodeUsage usage)
    {
        EnsureNotInUse("disable", usage);
        _isEnabled = false;
    }

    /// <summary>
    /// Throws if this node is in use (FR-009). AppDbContext calls this for every taxonomy node
    /// it is about to delete, whoever asked for the deletion.
    /// </summary>
    public void EnsureDeletable(TaxonomyNodeUsage usage) => EnsureNotInUse("delete", usage);

    private void EnsureNotInUse(string action, TaxonomyNodeUsage usage)
    {
        if (usage.NodeId != Id)
        {
            throw new ArgumentException($"Usage of '{usage.NodeId}' was supplied for node '{Id}'.", nameof(usage));
        }

        if (usage.IsReferenced)
        {
            throw new InvalidOperationException(
                $"Cannot {action} '{Name}' ({Id}): it is in use by at least one Innovation's target Subsectors or Actor's affiliations.");
        }
    }
}

/// <summary>Whether anything references a taxonomy node, directly or through a descendant Subsector.</summary>
/// <param name="NodeId">The node, at any level, that was checked</param>
/// <param name="IsReferenced">True if an Innovation targets, or an Actor is affiliated with, any Subsector in its branch</param>
public sealed record TaxonomyNodeUsage(string NodeId, bool IsReferenced);
