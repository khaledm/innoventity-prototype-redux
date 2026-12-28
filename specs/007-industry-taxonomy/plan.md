# Implementation Plan: Industry Taxonomy (4-Level Hierarchy)

**Branch**: `007-industry-taxonomy` | **Date**: 2026-12-27 | **Spec**: [spec.md](./spec.md)

## Summary

Replace the flat Industry association with a four-level `Industry -> IndustrySuperSector -> IndustrySector -> IndustrySubsector` hierarchy. Seed the concrete supplied taxonomy, use leaf Subsectors for Innovation targets and partner affiliations, support filtering by any hierarchy level, and expose direct intersection matching for eligible partner actors.

## Technical Context

**Language/Version**: C# 12 / .NET 8; TypeScript / Angular 19

**Primary Dependencies**: ASP.NET Core Minimal APIs, EF Core 8, SQL Server, Angular 19, RxJS, xUnit, Playwright

**Storage**: SQL Server in deployed environments; EF InMemory for focused integration/unit tests

**Testing**: xUnit integration and unit tests, Angular Jest/Playwright tests, dotnet release build

**Target Platform**: Browser SPA and ASP.NET Core web API

**Project Type**: Full-stack web application

**Performance Goals**: Per SC-001, a person can locate and select the correct leaf Subsector in under 30 seconds using the guided picker (human task-completion time, not picker load time); discovery filtering returns exact branch matches without paging ambiguity

**Constraints**: Vertical Slice Architecture, no operational data migration, public breaking API/model changes require explicit approval, seed taxonomy must be deterministic

**Scale/Scope**: 10 Industries, 20 Supersectors in the canonical seed JSON (research.md), 41 Sectors, 114 Subsectors; existing Innovation and Actor flows plus three new Angular surfaces (create/edit innovation form, reusable Subsector picker, actor industry-affiliation profile view) — the client currently has no create/edit innovation form or actor-affiliation UI at all

## Constitution Check

| Gate | Status | Evidence |
|---|---|---|
| Specification drives implementation | Pass | [spec.md](./spec.md) defines hierarchy, affiliations, filtering, matching, and seed scope |
| Test-first discipline | Pass (planned) | Red-green tests cover seed integrity, hierarchy ancestry, target-subsector validation, actor restrictions, and descendant filtering |
| User experience first | Pass | Optional partner affiliations; guided four-level picker |
| No speculative v2.0 features | Pass | Plain intersection matching only; no scoring/recommendation engine |
| No data migration | Pass | No legacy operational records are migrated; existing flat seed rows are replaced |
| Breaking-change control | Attention required | Innovation target association and taxonomy API contracts change; implementation requires approval before public contract changes. Also now includes building the client's first innovation create/edit form and actor-affiliation UI, since neither existed before this feature. |
| Vertical slices | Pass | Taxonomy reference, actor affiliation, and matching capabilities remain feature slices |
| Conventional commits | Pass | Required for implementation commits |

**Resolved design decisions**

- The taxonomy entities are separate classes: `Industry`, `IndustrySuperSector`, `IndustrySector`, and `IndustrySubsector`.
- EF Core stores the hierarchy with one required parent foreign key per child and a many-to-many relationship from `Innovation` to `IndustrySubsector`.
- Actor affiliations use a separate many-to-many relationship limited in application behavior to `Manufacturing`, `SalesMarketing`, and `RD`.
- Filtering by `taxonomyNodeId` resolves the selected Industry, Supersector, Sector, or Subsector to descendant leaf Subsector IDs and filters Innovation targets by those IDs.
- Existing public names `TargetIndustries` and `industryId` are replaced during implementation rather than retaining duplicate concepts.
- Seed data is explicit and deterministic. Stable string IDs are preferred for existing API conventions and demo fixtures.
- Taxonomy names decode legacy HTML entities, such as `&amp;` to `&`.
- The supplied SQL's `Pharmaceuticals` placement is corrected to the `Pharmaceuticals & Biotechnology` Sector.
- Source-count reconciliation: the canonical seed JSON (research.md) contains 10 Industries, 20 Supersector declarations, 41 Sectors, and 114 Subsectors. FR-010 and the Assumptions section now use these exact counts.
- The guided Subsector picker (FR-011) offers both hierarchical drill-down and a live client-side name search across the fetched 114-leaf tree; no new backend search endpoint is added.
- FR-009's "in use" protection is enforced by a `Disable()` guard method on each taxonomy entity (checked for every caller, including tests and any future admin tooling), not solely by EF Core's `DeleteBehavior.Restrict`, which only catches actual row deletion and not a disablement state change.
- A disabled Subsector ID submitted to Create/UpdateInnovation or the actor-affiliation endpoint is rejected server-side with a 400, regardless of what the picker UI displays; the picker's exclusion of disabled nodes is a UX convenience, not the sole safeguard.
- The Angular client has no innovation create/edit form or actor-affiliation UI today (only a read-only innovation detail view and a discovery list exist). This feature adds a minimal innovation-form component, a reusable industry-subsector-picker component (shared across the creation form, discovery filter, and affiliation UI), and a new actor-profile affiliation view — all in scope here rather than deferred to a separate feature.
- Implementation style: favor concise functional composition where it keeps code clear — immutable data, pure functions, explicit I/O boundaries, C# records/pattern matching/LINQ, TypeScript readonly types/discriminated unions. Not forced over ordinary code: EF Core's mutable tracked navigation collections (e.g., `innovation.TargetSubsectors.Add(...)`) and Minimal API handler bodies stay as idiomatic imperative/EF code at the I/O boundary.

## Project Structure

### Documentation

```text
specs/007-industry-taxonomy/
|-- plan.md
|-- research.md
|-- data-model.md
|-- quickstart.md
|-- contracts/
|   `-- industry-taxonomy.openapi.yaml
`-- tasks.md
```

### Source Code

```text
src/
|-- Innoventity.API/
|   |-- Domain/Entities/
|   |-- Features/
|   `-- Infrastructure/Persistence/
`-- Innoventity.Client/src/app/
    |-- core/models/
    |-- core/services/
    `-- features/innovations/

tests/
|-- Innoventity.API.Tests/
|   |-- Unit/
|   `-- Integration/
`-- Innoventity.Client/
    |-- Jest specs
    `-- E2E specs
```

**Structure Decision**: Extend the existing full-stack vertical-slice structure. Add taxonomy entities and persistence mappings under the API domain/infrastructure areas, vertical-slice endpoints for taxonomy and actor affiliations, and feature-owned Angular models/components/services under the existing client structure. No new application project or repository abstraction is needed.

## Complexity Tracking

| Violation | Why Needed | Simpler Alternative Rejected Because |
|---|---|---|
| Public breaking target-industry shape | The spec requires leaf Subsector associations; the flat Industry collection cannot represent that shape | Retaining aliases would preserve ambiguous terminology and two independent models |
| Database schema/migration work | Four hierarchy levels, parent keys, and join tables require model and migration changes | Storing taxonomy as JSON would weaken referential integrity and complicate descendant filtering |
