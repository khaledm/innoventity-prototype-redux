# Research: Industry Taxonomy (4-Level Hierarchy)

## Canonical Seed Source (Structured JSON)

This is the literal, authoritative seed source referenced by every other decision in this document and by tasks T002/T014-T019. It reconciles exactly with FR-010 and the Seed Constraints in [data-model.md](./data-model.md): 10 Industries, 20 Supersectors, 41 Sectors, 114 Subsectors. Unlike the originally supplied SQL script, `"Pharmaceuticals"` is already placed under `"Pharmaceuticals & Biotechnology"` (alongside `"Biotechnology"`) in this JSON — the correction described in the Assumptions section of [spec.md](./spec.md) and the "Resolved design decisions" in [plan.md](./plan.md) is applied directly, not deferred to seeding logic. No `&amp;`-style HTML entities appear; names are used as supplied. Seed objects MUST be built from exactly these records — no node, parent relationship, or name may be invented or substituted.

```json
{
  "industries": [
    {
      "name": "Oil & Gas",
      "superSectors": [
        {
          "name": "Oil & Gas",
          "sectors": [
            {
              "name": "Oil & Gas Producers",
              "subsectors": [
                { "name": "Exploration & Production" },
                { "name": "Integrated Oil & Gas" }
              ]
            },
            {
              "name": "Equipment, Services & Distribution",
              "subsectors": [
                { "name": "Oil Equipment & Services" },
                { "name": "Pipelines" }
              ]
            },
            {
              "name": "Alternative Energy",
              "subsectors": [
                { "name": "Renewable Energy Equipment" },
                { "name": "Alternative Fuels" }
              ]
            }
          ]
        }
      ]
    },
    {
      "name": "Industrials",
      "superSectors": [
        {
          "name": "Construction & Materials",
          "sectors": [
            {
              "name": "Construction & Materials",
              "subsectors": [
                { "name": "Building Materials & Fixtures" },
                { "name": "Heavy Construction" }
              ]
            }
          ]
        },
        {
          "name": "Industrial Goods & Services",
          "sectors": [
            {
              "name": "Aerospace & Defense",
              "subsectors": [
                { "name": "Aerospace" },
                { "name": "Defense" }
              ]
            },
            {
              "name": "General Industrials",
              "subsectors": [
                { "name": "Containers & Packaging" },
                { "name": "Diversified Industrials" }
              ]
            },
            {
              "name": "Electronic & Electrical Equipment",
              "subsectors": [
                { "name": "Electrical Components & Equipment" },
                { "name": "Electronic Equipment" }
              ]
            },
            {
              "name": "Industrial Engineering",
              "subsectors": [
                { "name": "Commercial Vehicles & Trucks" },
                { "name": "Industrial Machinery" }
              ]
            },
            {
              "name": "Industrial Transportation",
              "subsectors": [
                { "name": "Delivery Services" },
                { "name": "Marine Transportation" },
                { "name": "Railroads" },
                { "name": "Transportation Services" },
                { "name": "Trucking" }
              ]
            },
            {
              "name": "Support Services",
              "subsectors": [
                { "name": "Business Support Services" },
                { "name": "Business Training & Employment Agencies" },
                { "name": "Financial Administration" },
                { "name": "Industrial Suppliers" },
                { "name": "Waste & Disposal Services" }
              ]
            }
          ]
        }
      ]
    },
    {
      "name": "Health Care",
      "superSectors": [
        {
          "name": "Health Care",
          "sectors": [
            {
              "name": "Health Care Equipment & Services",
              "subsectors": [
                { "name": "Health Care Providers" },
                { "name": "Medical Equipment" },
                { "name": "Medical Supplies" }
              ]
            },
            {
              "name": "Pharmaceuticals & Biotechnology",
              "subsectors": [
                { "name": "Pharmaceuticals" },
                { "name": "Biotechnology" }
              ]
            }
          ]
        }
      ]
    },
    {
      "name": "Technology",
      "superSectors": [
        {
          "name": "Technology",
          "sectors": [
            {
              "name": "Software & Computer Services",
              "subsectors": [
                { "name": "Computer Services" },
                { "name": "Internet" },
                { "name": "Software" }
              ]
            },
            {
              "name": "Technology Hardware & Equipment",
              "subsectors": [
                { "name": "Computer Hardware" },
                { "name": "Electronic Office Equipment" },
                { "name": "Semiconductors" },
                { "name": "Telecommunications Equipment" }
              ]
            }
          ]
        }
      ]
    },
    {
      "name": "Financials",
      "superSectors": [
        {
          "name": "Banks",
          "sectors": [
            {
              "name": "Banks",
              "subsectors": [
                { "name": "Banks" }
              ]
            }
          ]
        },
        {
          "name": "Insurance",
          "sectors": [
            {
              "name": "Nonlife Insurance",
              "subsectors": [
                { "name": "Full Line Insurance" },
                { "name": "Insurance Brokers" },
                { "name": "Property & Casualty Insurance" },
                { "name": "Reinsurance" }
              ]
            },
            {
              "name": "Life Insurance",
              "subsectors": [
                { "name": "Life Insurance" }
              ]
            }
          ]
        },
        {
          "name": "Real Estate",
          "sectors": [
            {
              "name": "Real Estate Investment & Services",
              "subsectors": [
                { "name": "Real Estate Holding & Development" },
                { "name": "Real Estate Services" }
              ]
            },
            {
              "name": "Real Estate Investment Trusts",
              "subsectors": [
                { "name": "Industrial & Office REITs" },
                { "name": "Retail REITs" },
                { "name": "Residential REITs" },
                { "name": "Diversified REITs" },
                { "name": "Specialty REITs" },
                { "name": "Mortgage REITs" },
                { "name": "Hotel & Lodging REITs" }
              ]
            }
          ]
        },
        {
          "name": "Financial Services",
          "sectors": [
            {
              "name": "Financial Services",
              "subsectors": [
                { "name": "Asset Managers" },
                { "name": "Consumer Finance" },
                { "name": "Specialty Finance" },
                { "name": "Investment Services" },
                { "name": "Mortgage Finance" }
              ]
            }
          ]
        },
        {
          "name": "Equity/Non-Equity Investment Instruments",
          "sectors": [
            {
              "name": "Equity Investment Instruments",
              "subsectors": [
                { "name": "Equity Investment Instruments" }
              ]
            },
            {
              "name": "Nonequity Investment Instruments",
              "subsectors": [
                { "name": "Nonequity Investment Instruments" }
              ]
            }
          ]
        }
      ]
    },
    {
      "name": "Telecommunications",
      "superSectors": [
        {
          "name": "Telecommunications",
          "sectors": [
            {
              "name": "Fixed Line Telecommunications",
              "subsectors": [
                { "name": "Fixed Line Telecommunications" }
              ]
            },
            {
              "name": "Mobile Telecommunications",
              "subsectors": [
                { "name": "Mobile Telecommunications" }
              ]
            }
          ]
        }
      ]
    },
    {
      "name": "Consumer Services",
      "superSectors": [
        {
          "name": "Retail",
          "sectors": [
            {
              "name": "Food & Drug Retailers",
              "subsectors": [
                { "name": "Drug Retailers" },
                { "name": "Food Retailers & Wholesalers" }
              ]
            },
            {
              "name": "General Retailers",
              "subsectors": [
                { "name": "Apparel Retailers" },
                { "name": "Broadline Retailers" },
                { "name": "Home Improvement Retailers" },
                { "name": "Specialized Consumer Services" },
                { "name": "Specialty Retailers" }
              ]
            }
          ]
        },
        {
          "name": "Media",
          "sectors": [
            {
              "name": "Media",
              "subsectors": [
                { "name": "Broadcasting & Entertainment" },
                { "name": "Media Agencies" },
                { "name": "Publishing" }
              ]
            }
          ]
        },
        {
          "name": "Travel & Leisure",
          "sectors": [
            {
              "name": "Travel & Leisure",
              "subsectors": [
                { "name": "Airlines" },
                { "name": "Gambling" },
                { "name": "Hotels" },
                { "name": "Recreational Services" },
                { "name": "Restaurants & Bars" },
                { "name": "Travel & Tourism" }
              ]
            }
          ]
        }
      ]
    },
    {
      "name": "Utilities",
      "superSectors": [
        {
          "name": "Utilities",
          "sectors": [
            {
              "name": "Electricity",
              "subsectors": [
                { "name": "Conventional Electricity" },
                { "name": "Alternative Electricity" }
              ]
            },
            {
              "name": "Gas, Water & Multiutilities",
              "subsectors": [
                { "name": "Gas Distribution" },
                { "name": "Multiutilities" },
                { "name": "Water" }
              ]
            }
          ]
        }
      ]
    },
    {
      "name": "Basic Materials",
      "superSectors": [
        {
          "name": "Chemicals",
          "sectors": [
            {
              "name": "Chemicals",
              "subsectors": [
                { "name": "Commodity Chemicals" },
                { "name": "Specialty Chemicals" }
              ]
            }
          ]
        },
        {
          "name": "Basic Resources",
          "sectors": [
            {
              "name": "Forestry & Paper",
              "subsectors": [
                { "name": "Forestry" },
                { "name": "Paper" }
              ]
            },
            {
              "name": "Industrial Metals & Mining",
              "subsectors": [
                { "name": "Aluminum" },
                { "name": "Nonferrous Metals" },
                { "name": "Iron & Steel" }
              ]
            },
            {
              "name": "Mining",
              "subsectors": [
                { "name": "Coal" },
                { "name": "Diamonds & Gemstones" },
                { "name": "General Mining" },
                { "name": "Gold Mining" },
                { "name": "Platinum & Precious Metals" }
              ]
            }
          ]
        }
      ]
    },
    {
      "name": "Consumer Goods",
      "superSectors": [
        {
          "name": "Automobiles & Parts",
          "sectors": [
            {
              "name": "Automobiles & Parts",
              "subsectors": [
                { "name": "Automobiles" },
                { "name": "Auto Parts" },
                { "name": "Tires" }
              ]
            }
          ]
        },
        {
          "name": "Food & Beverage",
          "sectors": [
            {
              "name": "Beverages",
              "subsectors": [
                { "name": "Brewers" },
                { "name": "Distillers & Vintners" },
                { "name": "Soft Drinks" }
              ]
            },
            {
              "name": "Food Producers",
              "subsectors": [
                { "name": "Farming & Fishing" },
                { "name": "Food Products" }
              ]
            }
          ]
        },
        {
          "name": "Personal & Household Goods",
          "sectors": [
            {
              "name": "Household Goods & Home Construction",
              "subsectors": [
                { "name": "Durable Household Products" },
                { "name": "Nondurable Household Products" },
                { "name": "Furnishings" },
                { "name": "Home Construction" }
              ]
            },
            {
              "name": "Leisure Goods",
              "subsectors": [
                { "name": "Consumer Electronics" },
                { "name": "Recreational Products" },
                { "name": "Toys" }
              ]
            },
            {
              "name": "Personal Goods",
              "subsectors": [
                { "name": "Clothing & Accessories" },
                { "name": "Footwear" },
                { "name": "Personal Products" }
              ]
            },
            {
              "name": "Tobacco",
              "subsectors": [
                { "name": "Tobacco" }
              ]
            }
          ]
        }
      ]
    }
  ]
}
```

## Decision: Model four concrete EF entities

**Decision**: Use `Industry`, `IndustrySuperSector`, `IndustrySector`, and `IndustrySubsector` with required parent navigation/FK properties.

**Rationale**: Concrete entities preserve referential integrity, make exact parent chains queryable, and allow node disablement and "in use" checks. It follows existing EF Core conventions and avoids JSON or recursive string encodings.

**Alternatives considered**:
- One self-referencing taxonomy entity: simpler table shape but weaker domain semantics and less explicit validation for the exact four levels.
- JSON hierarchy: easier seed storage but poor referential integrity and join/filter support.

## Decision: Use stable string identifiers

**Decision**: Continue the existing `Industry.Id` convention with string IDs and add string IDs to all hierarchy nodes. The exact value is a deterministic positional code computed once at seed time from each node's place in the hierarchy: `IND{n:D2}` for Industry, then `{ParentId}-SS{n:D2}` for Supersector, `{ParentId}-SC{n:D2}` for Sector, and `{ParentId}-SB{n:D2}` for Subsector (e.g., `IND01-SS01-SC01-SB01`), where `n` is the node's 1-based position among its siblings. Names are never encoded into the ID (long names such as "Equity/Non-Equity Investment Instruments" would otherwise risk exceeding the 50-character `Id` limit in data-model.md).

**Rationale**: Existing API request DTOs and join tables already use string IDs. Stable explicit IDs make seed data deterministic and keep demo/E2E references readable. A positional scheme avoids hand-assigning ~185 unique codes while guaranteeing every ID stays well under the 50-character limit regardless of name length.

**Alternatives considered**:
- GUID IDs: technically robust but makes seeded references and E2E fixtures opaque.
- Integer IDs: supported by EF but inconsistent with the existing Industry ID model.
- Name-slug IDs (e.g., `health-care-pharmaceuticals-biotechnology-pharmaceuticals`): human-readable but can exceed the 50-character limit for deeply-nested long names and must be re-derived if a name changes.

## Decision: Resolve any taxonomy-node filter to descendant subsectors

**Decision**: When `taxonomyNodeId` identifies an Industry, Supersector, Sector, or Subsector, translate it into the set of descendant Subsector IDs and match Innovation targets by intersection.

**Rationale**: This gives exact branch filtering and keeps matching semantics consistent across the hierarchy.

**Alternatives considered**:
- Store a denormalized ancestor ID list on each Innovation: faster reads but duplicate/harder to maintain state.
- Filter only by the requested leaf: would fail required Industry/Supersector/Sector behavior.

## Decision: Use one concrete seed source

**Decision**: Seed 10 Industries, 20 Supersectors, 41 Sectors, and 114 Subsectors from the canonical JSON classification above, which already carries the corrected `Pharmaceuticals` parent placement and decoded names.

**Rationale**: The JSON is the concrete, user-confirmed seed source. Its structure matches the well-known Industry Classification Benchmark scheme.

**Alternatives considered**:
- Seed a curated subset: rejected because it violates FR-010.
- Preserve `"&amp;"` as stored text: rejected because it is a legacy HTML encoding artifact.

## Decision: Use direct intersection matching

**Decision**: Partner matching returns published innovations whose target subsector set intersects the actor's affiliated subsector set.

**Rationale**: It is the explicit spec interpretation and requires no ranking or recommendation infrastructure.

**Alternatives considered**:
- Ranked similarity: explicitly outside v1.0 scope.
- Parent-level overlap: not sufficient because affiliations and targets are leaf-level.

## Decision: Taxonomy disablement with referential protection

**Decision**: Add `IsEnabled` to taxonomy nodes. Disabled nodes remain readable by existing references but cannot be newly selected: the picker excludes them from its displayed options, and Create/UpdateInnovation and the affiliation endpoint independently reject a disabled Subsector ID with a 400 if one is submitted anyway. EF delete operations remain blocked by a domain-entity guard (not solely `DeleteBehavior.Restrict`) while a node is referenced by Innovations or Actors.

**Rationale**: Preserves existing associations and satisfies FR-009, enforcing the invariant regardless of caller rather than relying only on EF's delete-time FK check (which does not cover an `IsEnabled` toggle).

**Alternatives considered**:
- Hard deletion with cascade: violates existing-reference protection.
- Deletion without UI: could leave orphaned associations or unclear behavior.
- UI-only disabled-node filtering with no API-level re-check: rejected because it contradicts the OpenAPI contract's documented 400 responses and leaves server-side writes unguarded against stale or bypassed clients.
