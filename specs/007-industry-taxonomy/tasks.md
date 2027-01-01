# Tasks: Industry Taxonomy (4-Level Hierarchy)

**Input**: Design documents from `/specs/007-industry-taxonomy/`

**Prerequisites**: [plan.md](./plan.md), [spec.md](./spec.md), [research.md](./research.md), [data-model.md](./data-model.md), [contracts/industry-taxonomy.openapi.yaml](./contracts/industry-taxonomy.openapi.yaml)

**Tests**: Test-first discipline applies. Tests are included for seed integrity, the FR-009 domain guard, and user-story behavior.

**Organization**: Tasks are grouped by user story to preserve independently testable increments.

**Regenerated** (2026-12-28) to incorporate the Session 2026-12-28 clarifications (FR-011 search-assisted picker, FR-009 domain-entity guard, and server-side rejection of disabled Subsector IDs) and to close the coverage gaps raised by `/speckit-analyze` (C1: missing FR-009 guard test; C2: missing picker/creation-form UI; E1: missing SC-005 verification; F1: missing empty-results assertion).

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Prepare the feature without changing behavior yet

- [X] T001 Verify the active feature directory and branch remain `specs/007-industry-taxonomy` and `007-industry-taxonomy` in [specs/007-industry-taxonomy/plan.md](./plan.md)
- [x] T002 [P] Record the canonical seed source (structured JSON, 10/20/41/114, Pharmaceuticals already corrected) for implementation in [specs/007-industry-taxonomy/research.md](./research.md)
- [X] T003 [P] Inventory existing flat Industry references in [src/Innoventity.API/](../../src/Innoventity.API/) and [src/Innoventity.Client/](../../src/Innoventity.Client/) — confirm the client currently has no innovation create/edit form (only `innovations-list` and read-only `innovation-detail`) and no actor-affiliation service/UI, so Phases 3/5/6 below build these as new surfaces rather than updates

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: Shared taxonomy model, EF mappings, migration, the complete supplied seed data, and the FR-009 domain guard

**CRITICAL**: No user-story implementation starts until this phase is complete.

### Red Tests

- [X] T004 [P] Add seed-integrity tests for 10 Industries, 20 Supersectors, 41 Sectors, 114 Subsectors, and zero duplicate sibling names within any parent at any level in [tests/Innoventity.API.Tests/Integration/Features/Industries/GetIndustriesTests.cs](../../tests/Innoventity.API.Tests/Integration/Features/Industries/GetIndustriesTests.cs)
- [X] T005 [P] Add hierarchy-parent tests covering required Industry, Supersector, Sector, and Subsector relationships in [tests/Innoventity.API.Tests/Unit/Domain/Entities/IndustryTests.cs](../../tests/Innoventity.API.Tests/Unit/Domain/Entities/IndustryTests.cs)
- [X] T006 [P] Add red tests requiring `Innovation.TargetSubsectors` and submission readiness to use leaf nodes in [tests/Innoventity.API.Tests/Unit/Domain/Entities/InnovationTests.cs](../../tests/Innoventity.API.Tests/Unit/Domain/Entities/InnovationTests.cs)
- [X] T007 [P] Add domain-guard red tests for FR-009: attempt to disable/delete an Industry, IndustrySuperSector, IndustrySector, and IndustrySubsector each while referenced (via `Innovation.TargetSubsectors` or `Actor.AffiliatedSubsectors`) and assert the attempt is blocked for every caller; assert an unreferenced node can be disabled successfully in [tests/Innoventity.API.Tests/Integration/Features/Industries/TaxonomyNodeGuardTests.cs](../../tests/Innoventity.API.Tests/Integration/Features/Industries/TaxonomyNodeGuardTests.cs)

### Domain and EF Model

- [X] T008 [P] Replace the flat taxonomy entity usage while preserving `Industry.Id`, `Industry.Name`, `Industry.IsEnabled`, and `Industry.SuperSectors` from [specs/007-industry-taxonomy/data-model.md](./data-model.md), and add a `Disable()` guard that blocks disablement while any descendant Subsector is referenced by an Innovation or Actor (FR-009) in [src/Innoventity.API/Domain/Entities/Industry.cs](../../src/Innoventity.API/Domain/Entities/Industry.cs)
- [X] T009 [P] Implement `IndustrySuperSector.Id`, `IndustrySuperSector.Name`, `IndustrySuperSector.IsEnabled`, `IndustrySuperSector.IndustryId`, and `IndustrySuperSector.Sectors` from [specs/007-industry-taxonomy/data-model.md](./data-model.md), with the same FR-009 `Disable()` guard over descendant Subsector references, in [src/Innoventity.API/Domain/Entities/IndustrySuperSector.cs](../../src/Innoventity.API/Domain/Entities/IndustrySuperSector.cs)
- [X] T010 [P] Implement `IndustrySector.Id`, `IndustrySector.Name`, `IndustrySector.IsEnabled`, `IndustrySector.SuperSectorId`, and `IndustrySector.Subsectors` from [specs/007-industry-taxonomy/data-model.md](./data-model.md), with the same FR-009 `Disable()` guard, in [src/Innoventity.API/Domain/Entities/IndustrySector.cs](../../src/Innoventity.API/Domain/Entities/IndustrySector.cs)
- [X] T011 [P] Implement `IndustrySubsector.Id`, `IndustrySubsector.Name`, `IndustrySubsector.IsEnabled`, and `IndustrySubsector.SectorId` from [specs/007-industry-taxonomy/data-model.md](./data-model.md), with a `Disable()` guard blocking disablement while directly referenced by `Innovation.TargetSubsectors` or `Actor.AffiliatedSubsectors` (FR-009), in [src/Innoventity.API/Domain/Entities/IndustrySubsector.cs](../../src/Innoventity.API/Domain/Entities/IndustrySubsector.cs)
- [X] T012 Replace `Innovation.TargetIndustries` with `Innovation.TargetSubsectors` per [specs/007-industry-taxonomy/data-model.md](./data-model.md) in [src/Innoventity.API/Domain/Entities/Innovation.cs](../../src/Innoventity.API/Domain/Entities/Innovation.cs)
- [X] T013 Add `Actor.AffiliatedSubsectors` only for eligible partner types (`Manufacturing`, `SalesMarketing`, `RD`) per [specs/007-industry-taxonomy/data-model.md](./data-model.md) in [src/Innoventity.API/Domain/Entities/Actor.cs](../../src/Innoventity.API/Domain/Entities/Actor.cs)
- [X] T014 Configure required foreign keys, unique indexes (including a unique constraint on sibling name within parent at every level per [specs/007-industry-taxonomy/data-model.md](./data-model.md) Seed Constraints), `DeleteBehavior.Restrict`, and the Innovation/Actor many-to-many join mappings in [src/Innoventity.API/Infrastructure/Persistence/AppDbContext.cs](../../src/Innoventity.API/Infrastructure/Persistence/AppDbContext.cs)

### Complete EF Seed Mapping

- [X] T015 Map every canonical-JSON `industries` entry from [specs/007-industry-taxonomy/research.md](./research.md) into EF `Industry` seed objects, 10 unique top-level nodes, in [src/Innoventity.API/Infrastructure/Persistence/AppDbContext.cs](../../src/Innoventity.API/Infrastructure/Persistence/AppDbContext.cs)
- [X] T016 Map every canonical-JSON `superSectors` entry to its exact parent Industry using EF seed objects for all 20 Supersectors in [src/Innoventity.API/Infrastructure/Persistence/AppDbContext.cs](../../src/Innoventity.API/Infrastructure/Persistence/AppDbContext.cs)
- [X] T017 Map every canonical-JSON `sectors` entry to its exact parent Supersector using EF seed objects for all 41 Sectors in [src/Innoventity.API/Infrastructure/Persistence/AppDbContext.cs](../../src/Innoventity.API/Infrastructure/Persistence/AppDbContext.cs)
- [X] T018 Map every canonical-JSON `subsectors` entry to its exact parent Sector using EF seed objects for all 114 Subsectors (the source JSON already places `"Pharmaceuticals"` under `"Pharmaceuticals & Biotechnology"`) in [src/Innoventity.API/Infrastructure/Persistence/AppDbContext.cs](../../src/Innoventity.API/Infrastructure/Persistence/AppDbContext.cs)
- [X] T019 Add deterministic seed methods or static taxonomy definitions and call them from EF model configuration in [src/Innoventity.API/Infrastructure/Persistence/AppDbContext.cs](../../src/Innoventity.API/Infrastructure/Persistence/AppDbContext.cs), [src/Innoventity.API/Infrastructure/Persistence/SeedData.cs](../../src/Innoventity.API/Infrastructure/Persistence/SeedData.cs)
- [X] T020 Replace legacy Electronics/Renewable-Energy test seed nodes with taxonomy-compatible Subsector references in [src/Innoventity.API/Infrastructure/Persistence/SeedData.cs](../../src/Innoventity.API/Infrastructure/Persistence/SeedData.cs)
- [X] T021 Generate an EF migration for the hierarchy, join tables, Actor affiliations, and seed data in [src/Innoventity.API/Infrastructure/Persistence/Migrations/](../../src/Innoventity.API/Infrastructure/Persistence/Migrations/)
- [X] T022 Update the model snapshot and migration verification test inputs to reflect the hierarchy schema in [src/Innoventity.API/Infrastructure/Persistence/Migrations/AppDbContextModelSnapshot.cs](../../src/Innoventity.API/Infrastructure/Persistence/Migrations/AppDbContextModelSnapshot.cs) (depends on T021's generated migration)

**Checkpoint**: Foundation ready; all taxonomy entities (with the FR-009 guard), the 10/20/41/114 seed graph, and the guard's red test are present and testable.

---

## Phase 3: User Story 1 - Idea Owner Targets Subsectors (Priority: P1) 🎯 MVP

**Goal**: Let idea owners select and submit against one or more valid leaf Subsectors through a guided, search-assisted picker (FR-011), via a new minimal create/edit form (no such form exists in the client today).

**Independent Test**: Create/update a draft via the new form, select leaf nodes across branches using both drill-down and search, submit with and without leaf selections, attempt a disabled Subsector ID, and verify only valid/enabled target Subsector IDs are stored.

### Red Tests

- [X] T023 [P] [US1] Add contract/integration tests for create and update accepting Subsector IDs, including a case asserting that Subsectors selected from two different top-level Industries are both retained (spec.md Acceptance Scenario 2), and a case asserting a disabled Subsector ID is rejected with 400 (FR-009 Edge Case; matches the `400: Unknown or disabled Subsector ID` response in [contracts/industry-taxonomy.openapi.yaml](./contracts/industry-taxonomy.openapi.yaml)) in [tests/Innoventity.API.Tests/Integration/Features/Innovations/CreateInnovationTests.cs](../../tests/Innoventity.API.Tests/Integration/Features/Innovations/CreateInnovationTests.cs) and [tests/Innoventity.API.Tests/Integration/Features/Innovations/UpdateInnovationTests.cs](../../tests/Innoventity.API.Tests/Integration/Features/Innovations/UpdateInnovationTests.cs)
- [X] T024 [P] [US1] Add submission tests proving zero target Subsectors blocks publication (spec.md Acceptance Scenario 3) in [tests/Innoventity.API.Tests/Integration/Features/Innovations/SubmitInnovationTests.cs](../../tests/Innoventity.API.Tests/Integration/Features/Innovations/SubmitInnovationTests.cs)

### Implementation

- [X] T025 [US1] Replace create/update target IDs and validation with `Innovation.TargetSubsectors`, rejecting a disabled Subsector ID with a 400 per `InnovationTargetUpdate` in [contracts/industry-taxonomy.openapi.yaml](./contracts/industry-taxonomy.openapi.yaml), in [src/Innoventity.API/Features/Innovations/CreateInnovation.cs](../../src/Innoventity.API/Features/Innovations/CreateInnovation.cs) and [src/Innoventity.API/Features/Innovations/UpdateInnovation.cs](../../src/Innoventity.API/Features/Innovations/UpdateInnovation.cs)
- [X] T026 [US1] Update submission validation and leaf-readiness checks against `Innovation.TargetSubsectors` in [src/Innoventity.API/Features/Innovations/SubmitInnovation.cs](../../src/Innoventity.API/Features/Innovations/SubmitInnovation.cs)
- [X] T027 [US1] Return leaf Subsector references instead of flat Industry references in [src/Innoventity.API/Features/Innovations/GetInnovation.cs](../../src/Innoventity.API/Features/Innovations/GetInnovation.cs)
- [X] T028 [US1] Add `createInnovation`/`updateInnovation` methods and target-Subsector types to the Angular service/model layer (currently only `listInnovations`/`getInnovationById` exist) in [src/Innoventity.Client/src/app/core/models/innovation.model.ts](../../src/Innoventity.Client/src/app/core/models/innovation.model.ts) and [src/Innoventity.Client/src/app/core/services/innovations.service.ts](../../src/Innoventity.Client/src/app/core/services/innovations.service.ts)
- [X] T029 [US1] Add a new `IndustriesService` wrapping `GET /industries` (per [contracts/industry-taxonomy.openapi.yaml](./contracts/industry-taxonomy.openapi.yaml)) and a reusable `industry-subsector-picker` component offering hierarchical drill-down plus live client-side name search across the fetched 114-leaf tree (FR-011) in [src/Innoventity.Client/src/app/core/services/industries.service.ts](../../src/Innoventity.Client/src/app/core/services/industries.service.ts) and [src/Innoventity.Client/src/app/features/innovations/industry-subsector-picker/industry-subsector-picker.component.ts](../../src/Innoventity.Client/src/app/features/innovations/industry-subsector-picker/industry-subsector-picker.component.ts)
- [X] T030 [US1] Add a minimal innovation create/edit form component hosting the picker for target-Subsector selection, wired to `createInnovation`/`updateInnovation`, in [src/Innoventity.Client/src/app/features/innovations/innovation-form/innovation-form.component.ts](../../src/Innoventity.Client/src/app/features/innovations/innovation-form/innovation-form.component.ts) (depends on T028, T029)

**Checkpoint**: US1 supports guided leaf selection (drill-down + search), cross-Industry targeting, disabled-node rejection, and submission readiness — end-to-end through an actual form.

---

## Phase 4: User Story 2 - Actor Filters by Taxonomy Node (Priority: P1)

**Goal**: Filter published innovation discovery by any Industry, Supersector, Sector, or Subsector.

**Independent Test**: Query each hierarchy level and verify exact descendant Subsector branch coverage, exact leaf matching, and the empty-results state.

### Red Tests

- [X] T031 [P] [US2] Add list-filter tests for descendant branch coverage, exact leaf matching, and the empty-results state when a filter selection has no matching innovations (spec.md US2 Acceptance Scenario 3) in [tests/Innoventity.API.Tests/Integration/Features/Innovations/ListInnovationsTests.cs](../../tests/Innoventity.API.Tests/Integration/Features/Innovations/ListInnovationsTests.cs)
- [X] T032 [P] [US2] Add taxonomy-tree contract tests against the `Industry`/`IndustrySuperSector`/`IndustrySector`/`IndustrySubsector` schemas in [contracts/industry-taxonomy.openapi.yaml](./contracts/industry-taxonomy.openapi.yaml) in [tests/Innoventity.API.Tests/Integration/Features/Industries/GetIndustriesTests.cs](../../tests/Innoventity.API.Tests/Integration/Features/Industries/GetIndustriesTests.cs)

### Implementation

- [X] T033 [US2] Replace `industryId` filtering with `taxonomyNodeId` descendant resolution and exact leaf matching, returning an empty list (not an error) for a branch with no matches, in [src/Innoventity.API/Features/Innovations/ListInnovations.cs](../../src/Innoventity.API/Features/Innovations/ListInnovations.cs)
- [X] T034 [US2] Replace the flat `/industries` response with nested Industry/Supersector/Sector/Subsector data per [contracts/industry-taxonomy.openapi.yaml](./contracts/industry-taxonomy.openapi.yaml) in [src/Innoventity.API/Features/Industries/GetIndustries.cs](../../src/Innoventity.API/Features/Industries/GetIndustries.cs)
- [X] T035 [US2] Update Angular discovery filter parameters and taxonomy models (`industryId` → `taxonomyNodeId`) in [src/Innoventity.Client/src/app/core/services/innovations.service.ts](../../src/Innoventity.Client/src/app/core/services/innovations.service.ts) and [src/Innoventity.Client/src/app/core/models/innovation.model.ts](../../src/Innoventity.Client/src/app/core/models/innovation.model.ts)
- [X] T036 [US2] Update the discovery UI to reuse the `industry-subsector-picker` component (T029) for filter selection and to display branch/leaf taxonomy selections, including an empty-results message for no matches, in [src/Innoventity.Client/src/app/features/innovations/innovations-list/innovations-list.component.html](../../src/Innoventity.Client/src/app/features/innovations/innovations-list/innovations-list.component.html) and [innovations-list.component.ts](../../src/Innoventity.Client/src/app/features/innovations/innovations-list/innovations-list.component.ts) (depends on T029)

**Checkpoint**: US2 returns only exact branch matches, surfaces the empty-results state explicitly, and has no stale flat-Industry filtering.

---

## Phase 5: User Story 3 - Partner Declares Subsector Affiliations (Priority: P2)

**Goal**: Manufacturing, SalesMarketing, and RD actors can add, view, and remove leaf affiliations.

**Independent Test**: Eligible actors update affiliations (including a disabled-Subsector-ID rejection) and ineligible actors receive no capability.

- [X] T037 [P] [US3] Add integration tests for eligible affiliation updates, a disabled-Subsector-ID rejection (400, per [contracts/industry-taxonomy.openapi.yaml](./contracts/industry-taxonomy.openapi.yaml)), and ineligible actor rejection (403) in [tests/Innoventity.API.Tests/Integration/Features/Actors/IndustryAffiliationsTests.cs](../../tests/Innoventity.API.Tests/Integration/Features/Actors/IndustryAffiliationsTests.cs)
- [X] T038 [US3] Implement the current-actor affiliation GET/PUT vertical slice against `Actor.AffiliatedSubsectors` per `AffiliationUpdate` in [contracts/industry-taxonomy.openapi.yaml](./contracts/industry-taxonomy.openapi.yaml) in [src/Innoventity.API/Features/Actors/IndustryAffiliations.cs](../../src/Innoventity.API/Features/Actors/IndustryAffiliations.cs)
- [X] T039 [US3] Add a new `ActorAffiliationsService` and a profile `industry-affiliations` component (no actor-profile feature exists in the client today) reusing the `industry-subsector-picker` component (T029) for multi-select, in [src/Innoventity.Client/src/app/core/services/actor-affiliations.service.ts](../../src/Innoventity.Client/src/app/core/services/actor-affiliations.service.ts) and [src/Innoventity.Client/src/app/features/profile/industry-affiliations/industry-affiliations.component.ts](../../src/Innoventity.Client/src/app/features/profile/industry-affiliations/industry-affiliations.component.ts) (depends on T029)

**Checkpoint**: US3 lets eligible actors manage leaf affiliations and hides the feature from IdeaGenerators and Investors.

---

## Phase 6: User Story 4 - Partner Sees Matching Innovations (Priority: P3)

**Goal**: Eligible partners retrieve published innovations whose target leaf set intersects their affiliations.

**Independent Test**: Change affiliations, then verify matching innovations are immediate (SC-003) and contain only set intersections.

- [X] T040 [P] [US4] Add matching-integration tests for intersections, no affiliations (empty state), ineligible actor types (403), and that a freshly-updated affiliation is reflected in the very next matching request with no stale results (SC-003) in [tests/Innoventity.API.Tests/Integration/Features/Innovations/ListInnovationsTests.cs](../../tests/Innoventity.API.Tests/Integration/Features/Innovations/ListInnovationsTests.cs)
- [X] T041 [US4] Implement `/innovations/matching` direct intersection filtering per [contracts/industry-taxonomy.openapi.yaml](./contracts/industry-taxonomy.openapi.yaml) in [src/Innoventity.API/Features/Innovations/ListMatchingInnovations.cs](../../src/Innoventity.API/Features/Innovations/ListMatchingInnovations.cs)
- [X] T042 [US4] Add a matching-innovations Angular view and service call, with an empty state explaining affiliations must be declared first (spec.md US4 Acceptance Scenario 2), in [src/Innoventity.Client/src/app/features/innovations/matching-innovations/matching-innovations.component.ts](../../src/Innoventity.Client/src/app/features/innovations/matching-innovations/matching-innovations.component.ts) (depends on T039 for the affiliations service)

**Checkpoint**: US4 returns simple affiliation intersections without ranking or recommendation logic.

---

## Phase 7: Polish & Cross-Cutting Concerns

**Purpose**: Verify the complete seed graph and preserve existing behavior outside the breaking taxonomy contract

- [X] T043 [P] Verify every existing demo/seed innovation has at least one valid leaf Subsector (SC-004) in [tests/Innoventity.API.Tests/E2E/Journeys/](../../tests/Innoventity.API.Tests/E2E/Journeys/)
- [X] T044 [P] Verify every demo actor type (`Manufacturing`, `SalesMarketing`, `RD`) and every legacy flat-industry scenario in seed/demo data maps to at least one selectable Subsector — no "no options available" dead ends in the affiliation or targeting picker (SC-005) in [tests/Innoventity.API.Tests/E2E/Journeys/](../../tests/Innoventity.API.Tests/E2E/Journeys/)
- [X] T045 [P] Update existing flat Industry fixtures and assertions across all affected API and Angular tests in [tests/Innoventity.API.Tests/](../../tests/Innoventity.API.Tests/) and [src/Innoventity.Client/src/app/](../../src/Innoventity.Client/src/app/)
- [X] T046 [P] Run taxonomy quickstart validation and document observed counts in [specs/007-industry-taxonomy/quickstart.md](./quickstart.md)
- [X] T047 Run `dotnet test` and `dotnet build -c Release --no-restore` from repository root
- [X] T048 Run `npm test` and relevant Playwright E2E tests from [src/Innoventity.Client/](../../src/Innoventity.Client/)
- [x] T049 Review the migration and public DTO changes for the breaking flat-Industry replacement in [specs/007-industry-taxonomy/plan.md](./plan.md)

---

## Dependencies & Execution Order

### Phase Dependencies

- Setup (Phase 1) has no dependencies.
- Foundational (Phase 2) depends on Setup and blocks all user stories.
- User Stories 1-4 depend on Foundational and may proceed in priority order or parallel, except where noted below.
- Polish depends on all selected user stories.

### User Story Dependencies

- US1: depends on US2's nested `GET /industries` response (T034) for its picker (T029), so complete T034 before T029; otherwise independent after Foundation. Supplies the leaf-target model, the shared picker component, and the client's first create/edit form.
- US2: depends on the taxonomy tree and seed graph, and reuses US1's picker component (T029) for its filter UI, but not on actor affiliations.
- US3: depends on the taxonomy leaf model, Actor persistence, and US1's picker component (T029).
- US4: depends on US2 for discovery semantics and US3 for affiliations (T039).

### Within Each User Story

- Tests must be written and observed failing before implementation.
- Domain/EF mappings precede vertical slices.
- Services precede endpoints.
- Core implementation precedes UI integration.
- The shared `industry-subsector-picker` component (T029) is built once in US1 and reused by US2 (T036) and US3 (T039).

### Parallel Opportunities

- T004-T007 can run independently as red tests.
- T008-T011 can run in parallel across different entity files.
- T023-T024 can run in parallel for US1 tests.
- T031-T032 can run in parallel for US2 tests.
- T037 and T040 are independent story-specific test tasks.
- Different user stories may proceed in parallel after Phase 2, except T029 which depends on T034, and T036/T039/T042 which depend on T029 (and T042 on T039).

---

## Parallel Example: User Story 1

```text
T023: Create/update Subsector contract tests, including disabled-ID rejection
T024: Submission zero-Subsector readiness test
T028: Angular create/update service methods and target-Subsector models
```

## Implementation Strategy

### MVP First (User Story 1 Only)

1. Complete Setup and Foundational.
2. Complete US1.
3. Stop and validate target Subsector selection, the search-assisted picker, and publication readiness independently.

### Incremental Delivery

1. Foundation seed graph, schema, and FR-009 guard.
2. US1 MVP (including the new picker and creation form).
3. US2 discovery.
4. US3 affiliations.
5. US4 matching.

## Notes

- [P] tasks affect different files or independent work surfaces.
- [Story] labels are required only in user-story phases.
- EF seed tasks T015-T020 must preserve all 10/20/41/114 nodes and all parent relationships from the canonical JSON in research.md.
- Commit after each task or logical task group using the repository Conventional Commits format.

## Phase 8: Convergence

- [X] T050 Let R&D actors sign in from the client: send the API's `RD` value instead of `RDOrganization` in src/Innoventity.Client/src/app/core/models/user.model.ts and login.component.ts, then drop the raw-string workaround in actor-affiliations.service.ts; cover R&D login with a test (sign-in change: needs human review per AGENTS.md) per FR-006, FR-008 (contradicts)
- [X] T051 Make a draft publishable from the client: add a `partnersNeeded` selection to src/Innoventity.Client/src/app/features/innovations/innovation-form/, a `submitInnovation` service method calling `PATCH /innovations/{id}/submit`, and a Submit action for the owner's draft that shows the API's validation errors, including "At least one target industry is required" per US1/AC1, US1/AC3 (partial)
- [X] T052 Add in-app navigation to `/innovations/new` (IdeaGenerator), `/innovations/:id/edit` (owner's draft, from the detail page), and `/profile/industry-affiliations` and `/innovations-matching` (Manufacturing, SalesMarketing, RD), hidden from ineligible actor types per US1, US3, US4, FR-007, Constitution 1 (missing)
- [X] T053 Make every filtered match reachable: add paging to src/Innoventity.Client/src/app/features/innovations/innovations-list/ that keeps the active filter, add a unique tie-breaker to the sort in src/Innoventity.API/Features/Innovations/ListInnovations.cs, and reject `page` or `pageSize` below 1 as the OpenAPI contract states per SC-002, plan: performance goals (partial)
- [X] T054 Stop `Disable()` succeeding when references were not loaded: make the guard on Industry, IndustrySuperSector, IndustrySector and IndustrySubsector refuse, or check the database, instead of treating unloaded navigations as unreferenced; add a red test that disables a referenced node fetched without includes per FR-009 (partial)
- [X] T055 Guard deletion of a referenced taxonomy node in the domain model at all four levels, with a message saying the node is in use, rather than relying only on `DeleteBehavior.Restrict`; test each level for Innovation and Actor references in tests/Innoventity.API.Tests/Integration/Features/Industries/TaxonomyNodeGuardTests.cs per FR-009, T007 (partial)
- [X] T056 Add the new and modified 007 handlers (CreateInnovation, UpdateInnovation, SubmitInnovation, GetInnovation, ListInnovations, ListMatchingInnovations, IndustryAffiliations, GetIndustries, SubsectorLookup) and the taxonomy entities to src/Innoventity.API/stryker-config.json, and add tests until their mutation score is at least 80% per Constitution §5, AGENTS.md (partial)
- [X] T057 Reject a target or affiliation Subsector whose Sector, Supersector or Industry is disabled, in src/Innoventity.API/Features/Industries/SubsectorLookup.cs, with tests for create, update and affiliations per FR-009, Edge Case 1 (partial)
- [X] T058 Add Playwright tests in src/Innoventity.Client/e2e/ for picking a Subsector by drill-down and by search in the innovation form, filtering discovery, declaring affiliations and viewing matches per plan: testing, Constitution §5 (missing)
- [X] T059 Align the declared update and list response types with the nested `ideaSummary` the API returns (UpdateInnovationResponse and InnovationListItem in the API, UpdateInnovationResponse in innovation.model.ts), and update README.md for the nested `/industries` tree and the new affiliation and matching endpoints per T028, AGENTS.md (partial)

## Phase 9: Convergence

- [X] T060 Add a test that removing an industry affiliation leaves the actor's existing bids and partner selections unchanged, in tests/Innoventity.API.Tests/Integration/Features/Actors/IndustryAffiliationsTests.cs per US3/AC2, Constitution 2 (partial)
- [X] T061 Stop a very large `page` from overflowing the row offset and returning 500 on SQL Server (seen with `page=2147483647&pageSize=20`) in src/Innoventity.API/Features/Innovations/ListInnovations.cs; return an empty page or a 400, with a test that fails before the fix per T053, contracts/industry-taxonomy.openapi.yaml (partial)
- [X] T062 Correct the FR-009 paragraph under Relationships in specs/007-industry-taxonomy/data-model.md: the domain model guards deletion as well as disablement, both use database-read usage (`TaxonomyNodeUsage`), and `DeleteBehavior.Restrict` is only the backstop per FR-009, Constitution 4 (contradicts)

## Phase 10: Convergence

- [X] T063 Make emptying Relevant or Potential Market Size take effect when a draft is edited: src/Innoventity.Client/src/app/features/innovations/innovation-form/innovation-form.component.ts omits the emptied value and src/Innoventity.API/Features/Innovations/UpdateInnovation.cs reads an omitted value as "no change", so the save succeeds but keeps the old number; keep omitted values meaning "no change" for other callers, and add a test that fails before the fix per T030, Constitution 2 (partial)

## Phase 11: Acceptance

- [X] T064 **Waived by Mahmud Khaled on 2027-01-01; not run.** Run the SC-001 timed test in section 5 of specs/007-industry-taxonomy/test-plan.md with five people and record the results in section 8 per SC-001 (missing)