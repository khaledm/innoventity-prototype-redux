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
| `Innovation.TargetSubsectors` | collection | Draft: optional; submission: at least one | Each item references `IndustrySubsector.Id`; writes MUST reject a disabled (`IsEnabled = false`) Subsector ID with a 400 |

Submission validation must read the association count, not parent nodes or display names.

## Actor

| Field | Type | Required | Constraints |
|---|---|---|---|
| `Actor.AffiliatedSubsectors` | collection | No | Allowed only for `Manufacturing`, `SalesMarketing`, and `RD` actor types; writes MUST reject a disabled (`IsEnabled = false`) Subsector ID with a 400 |

## Relationships

```text
Industry 1 --* IndustrySuperSector --* IndustrySector --* IndustrySubsector
Innovation * --* IndustrySubsector
Actor * --* IndustrySubsector
```

All child foreign keys use `DeleteBehavior.Restrict`, which blocks actual row deletion while a node is referenced. This does not cover disablement: each taxonomy entity additionally exposes a `Disable()` guard that checks for active `Innovation.TargetSubsectors`/`Actor.AffiliatedSubsectors` references (directly for `IndustrySubsector`, or transitively through descendant Subsectors for `Industry`/`IndustrySuperSector`/`IndustrySector`) and blocks the disablement for any caller, not only through `DeleteBehavior.Restrict`. This guard is the primary FR-009 enforcement mechanism; the FK restrict behavior is a deletion-only backstop.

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
