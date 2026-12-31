# Data Model: Industry Taxonomy

## Industry

| Field | Type | Required | Constraints |
|---|---|---|---|
| `Industry.Id` | string | Yes | Max 50 characters; stable unique identifier; deterministic positional code `IND{n:D2}` (not a GUID) |
| `Industry.Name` | string | Yes | Max 200 characters |
| `Industry.IsEnabled` | bool | Yes | Default true |
| `Industry.SuperSectors` | collection | No | Zero or more child supersectors |

## IndustrySuperSector

| Field | Type | Required | Constraints |
|---|---|---|---|
| `IndustrySuperSector.Id` | string | Yes | Max 50 characters; stable unique identifier; deterministic positional code `{IndustryId}-SS{n:D2}` (not a GUID) |
| `IndustrySuperSector.Name` | string | Yes | Max 200 characters |
| `IndustrySuperSector.IsEnabled` | bool | Yes | Default true |
| `IndustrySuperSector.IndustryId` | string | Yes | Foreign key to `Industry.Id` |
| `IndustrySuperSector.Sectors` | collection | No | Zero or more child sectors |

## IndustrySector

| Field | Type | Required | Constraints |
|---|---|---|---|
| `IndustrySector.Id` | string | Yes | Max 50 characters; stable unique identifier; deterministic positional code `{SuperSectorId}-SC{n:D2}` (not a GUID) |
| `IndustrySector.Name` | string | Yes | Max 200 characters |
| `IndustrySector.IsEnabled` | bool | Yes | Default true |
| `IndustrySector.SuperSectorId` | string | Yes | Foreign key to `IndustrySuperSector.Id` |
| `IndustrySector.Subsectors` | collection | No | Zero or more child subsectors |

## IndustrySubsector

Canonical leaf node targeted by Innovations and declared by Actors.

| Field | Type | Required | Constraints |
|---|---|---|---|
| `IndustrySubsector.Id` | string | Yes | Max 50 characters; stable unique identifier; deterministic positional code `{SectorId}-SB{n:D2}` (not a GUID) |
| `IndustrySubsector.Name` | string | Yes | Max 200 characters |
| `IndustrySubsector.IsEnabled` | bool | Yes | Default true |
| `IndustrySubsector.SectorId` | string | Yes | Foreign key to `IndustrySector.Id` |

## Innovation

Replace `Innovation.TargetIndustries`.

| Field | Type | Required | Constraints |
|---|---|---|---|
| `Innovation.TargetSubsectors` | collection | Draft: optional; submission: at least one | Each item references `IndustrySubsector.Id`; writes MUST reject a Subsector ID with a 400 if the Subsector or any node above it is disabled (`IsEnabled = false`) |

Submission validation must read the association count, not parent nodes or display names.

## Actor

| Field | Type | Required | Constraints |
|---|---|---|---|
| `Actor.AffiliatedSubsectors` | collection | No | Allowed only for `Manufacturing`, `SalesMarketing`, and `RD` actor types; writes MUST reject a Subsector ID with a 400 if the Subsector or any node above it is disabled (`IsEnabled = false`) |

## Relationships

```text
Industry 1 --* IndustrySuperSector --* IndustrySector --* IndustrySubsector
Innovation * --* IndustrySubsector
Actor * --* IndustrySubsector
```

The domain model guards both deletion and disablement of a taxonomy node, for any caller (FR-009). A node is in use when an `Innovation.TargetSubsectors` or `Actor.AffiliatedSubsectors` entry references it, directly for `IndustrySubsector` or through a descendant Subsector for `Industry`/`IndustrySuperSector`/`IndustrySector`. All four levels inherit two guards from `TaxonomyNode`, and each throws while the node is in use:

- `Disable(TaxonomyNodeUsage)` is the only way to turn a node off after it is constructed.
- `EnsureDeletable(TaxonomyNodeUsage)` is called by `AppDbContext` on every save, for each taxonomy node about to be deleted.

Both take a `TaxonomyNodeUsage` read from the database with `AppDbContext.GetTaxonomyNodeUsageAsync`, not from loaded navigations, so references that were never loaded cannot be mistaken for "not in use". These guards are the primary FR-009 enforcement. All child foreign keys also use `DeleteBehavior.Restrict`, which is only a backstop: it blocks row deletion that bypasses the domain model and does not cover disablement.

## Seed Constraints

- 10 distinct Industries.
- 20 distinct Supersectors from the canonical seed JSON (research.md).
- 41 distinct Sectors.
- 114 distinct Subsectors.
- Sibling nodes sharing the same parent must have unique names at every level (enforced via a unique index on `(ParentId, Name)`, or `Name` alone for top-level Industries); identical names are permitted only across different parents or different levels.
- A Subsector belongs to exactly one Sector.
- The Sector belongs to exactly one Supersector.
- The Supersector belongs to exactly one Industry.
- Node names are decoded display names with no HTML entity encoding.
- `"Pharmaceuticals"` belongs under `"Pharmaceuticals & Biotechnology"`.
