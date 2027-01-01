# Feature Specification: Industry Taxonomy (4-Level Hierarchy)

**Feature Branch**: `007-industry-taxonomy`

**Created**: 2026-12-27

**Status**: Implemented — merged to `Main` via PR #16 (2026-12-31), live since 2027-01-01

**Input**: User description: "4-level industry hierarchy (Industry → Supersector → Sector → Subsector) enabling fine-grained innovation discovery and actor-affiliation matching. Replace flat Innovation.Market.TargetIndustries string with IList<Subsector> references, add Actor.AffiliatedIndustries, support discovery filtering by subsector, and seed a standard industry classification taxonomy."

## Clarifications

### Session 2026-12-27

- Q: Does this feature include any way for an actor to disable or delete a taxonomy node at all, or is FR-009's "in use" protection meant purely as a safety net for an admin capability that's out of scope for this feature? → A: Out of scope — no disable/delete capability exists in this feature; FR-009 is a defensive invariant enforced at the domain/persistence layer only, verified by a direct unit/integration test (no endpoint).
- Q: Should SC-001 stay a human-task-completion metric (time for a person to find and pick the right Subsector), or should it be redefined as a system load-time budget (how fast the picker's data/UI becomes usable)? → A: Keep SC-001 as a human-task-completion metric; it is distinct from, and not satisfied by, picker load-time performance.
- Q: Should two sibling nodes under the same parent (e.g., two Subsectors both named "Pharmaceuticals" under the same Sector) ever be allowed to coexist as distinct records, or must sibling names be unique within their parent? → A: Sibling names must be unique within their parent at every level (Industry, Supersector, Sector, Subsector); enforced via a unique constraint on name within parent and verified by the seed-integrity test.

### Session 2026-12-28

- Q: Should the guided Subsector picker include a live name-search/autocomplete across all 114 leaf Subsectors, or should it rely on pure hierarchical drill-down (expand Industry → Supersector → Sector → Subsector) with no search assist? → A: The picker combines both — hierarchical drill-down AND a live name-search/autocomplete over all leaf Subsectors; either path must resolve to a leaf selection.
- Q: Should the taxonomy domain entities expose a guard method (e.g., `Disable()`/delete-guard) that checks for active references and blocks the change regardless of caller, or should the protection rely only on the database's foreign-key `Restrict` behavior? → A: Domain-entity guard method (e.g., `Disable()`) that checks for active Innovation/Actor references and blocks both delete and disable attempts, callable by tests and any future admin code — not solely EF Core's `DeleteBehavior.Restrict`, which only catches actual row deletion.
- Q: When an idea owner or affiliating actor submits a disabled Subsector ID, should the API reject it with a validation error, or is excluding disabled nodes from the picker's displayed options the only required safeguard? → A: API-level rejection — Create/UpdateInnovation and the affiliation endpoint MUST reject a disabled Subsector ID with a validation error (400), regardless of what the picker UI shows; the picker also excludes disabled nodes from its displayed options as a UX convenience, not as the sole safeguard.
- Q: Should taxonomy node IDs be deterministic positional codes (e.g., `IND01-SS01-SC01-SB01`), or GUIDs? → A: Deterministic positional codes — each node's `Id` is a stable, human-readable code derived from its position in the hierarchy (`IND{n}` for Industry, appending `-SS{n}`/`-SC{n}`/`-SB{n}` per descending level), computed once at seed time; not a GUID.
- Q: Should fixing R&D sign-in be part of this feature, or be delivered as a separate fix that this feature depends on? → A: Part of this feature — every partner type, including R&D, MUST be able to sign in from the client, with human review of the sign-in change before merge.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Idea owner targets a precise subsector (Priority: P1)

An idea owner submitting or editing an innovation selects exactly which part of the market their innovation belongs to — not just "Health Care" broadly, but "Medical Equipment" specifically — by drilling down through Industry → Supersector → Sector → Subsector and picking one or more leaf-level Subsectors.

**Why this priority**: This is the foundation every other story depends on. Without precise targeting, there is nothing for actors to filter or match against. It also preserves the existing submission-readiness rule (an innovation needs at least one target industry before it can be submitted).

**Independent Test**: Can be fully tested by creating/editing an innovation, selecting one or more Subsectors through the hierarchy picker, and confirming the innovation's stored target industries are the selected leaf nodes (not the broader parent levels).

**Acceptance Scenarios**:

1. **Given** a draft innovation with no target industries, **When** the idea owner selects "Medical Equipment" (a Subsector under Health Care → Health Care → Health Care Equipment & Services), **Then** the innovation's target industries include "Medical Equipment" and the innovation can proceed toward submission.
2. **Given** a draft innovation, **When** the idea owner selects Subsectors from two different top-level Industries (e.g., one under Health Care, one under Technology), **Then** both selections are retained — targeting is not restricted to a single top-level branch.
3. **Given** a draft innovation with zero target industries selected, **When** the idea owner attempts to submit, **Then** submission is blocked with the existing "at least one target industry is required" validation.

---

### User Story 2 - Actor discovers innovations by precise market segment (Priority: P1)

An actor (Manufacturing, Sales & Marketing, R&D, or Investor) browsing the innovation discovery list filters by any level of the hierarchy — a broad top-level Industry, or a precise leaf Subsector — and sees only innovations relevant to that branch.

**Why this priority**: This is the direct payoff of the hierarchy — today's flat Industry filter is too coarse for meaningful discovery, which is the problem this feature exists to solve.

**Independent Test**: Can be fully tested by filtering the discovery list first by a top-level Industry (expect innovations targeting any descendant Subsector under it) and then by one specific leaf Subsector (expect only innovations targeting that exact Subsector), and confirming the result sets differ appropriately.

**Acceptance Scenarios**:

1. **Given** innovations targeting Subsectors under several different Sectors, **When** an actor filters discovery by a top-level Industry, **Then** every innovation targeting any Subsector beneath that Industry (at any depth) appears in the results.
2. **Given** the same data, **When** an actor filters by one specific leaf Subsector, **Then** only innovations that target that exact Subsector appear.
3. **Given** a filter selection with no matching innovations, **When** the actor applies it, **Then** the discovery list shows an empty-results state rather than an error.

---

### User Story 3 - Partner actor declares their industry specialization (Priority: P2)

A Manufacturing, Sales & Marketing, or R&D actor declares one or more Subsectors on their profile that describe what they specialize in (e.g., a manufacturer affiliated with "Auto Parts" and "Industrial Machinery"), and can update this list at any time.

**Why this priority**: Declaring affiliation is what makes matching (User Story 4) possible, but it delivers value on its own as a profile/discoverability signal even before matching exists.

**Independent Test**: Can be fully tested by having an actor add, view, and remove Subsector affiliations on their profile and confirming the stored affiliations reflect each change immediately.

**Acceptance Scenarios**:

1. **Given** a Manufacturing actor with no declared affiliations, **When** they add "Auto Parts" as an affiliation, **Then** their profile reflects that affiliation.
2. **Given** an actor with existing affiliations, **When** they remove one, **Then** it no longer appears in their profile, and past bids or selections they already made are unaffected.
3. **Given** an Idea Generator (owner) actor type, **When** they attempt to declare an industry affiliation, **Then** the system does not offer this capability (affiliation applies only to partner-type actors, not idea owners).
4. **Given** an active R&D account, **When** the actor signs in from the client's login page as an R&D Organization, **Then** sign-in succeeds and they can open both their industry affiliations and their matching innovations.

---

### User Story 4 - Partner actor sees innovations matching their specialization (Priority: P3)

A partner actor (Manufacturing, Sales & Marketing, or R&D) with declared Subsector affiliations can view a filtered list of open, published innovations whose target industries overlap with their own affiliations, without manually re-entering the same filter each time.

**Why this priority**: This is a convenience built directly on Stories 2 and 3 — useful, but the platform is fully functional for discovery and affiliation without it, so it can slip without blocking the rest of the feature.

**Independent Test**: Can be fully tested by declaring an affiliation on an actor profile, then confirming a "matching innovations" view returns exactly the set of open innovations whose target industries intersect that actor's affiliations.

**Acceptance Scenarios**:

1. **Given** an actor affiliated with "Medical Equipment", **When** they open their matching-innovations view, **Then** it shows every open innovation targeting "Medical Equipment" and excludes innovations that target unrelated Subsectors only.
2. **Given** an actor with no declared affiliations, **When** they open the matching-innovations view, **Then** it shows an empty state explaining that affiliations must be declared first.

---

### Edge Cases

- What happens when an idea owner tries to select a taxonomy node that has been retired/disabled after the innovation was already submitted? Existing associations remain valid for display; new submissions cannot select disabled nodes. A Subsector also counts as disabled when its Sector, Supersector, or Industry is disabled. This is enforced at both layers: the picker excludes disabled nodes from its displayed options, and Create/UpdateInnovation and the affiliation endpoint independently reject a disabled Subsector ID with a validation error (400) if one is submitted anyway.
- How does discovery filtering behave when a Subsector's parent chain is requested (e.g., filter by Sector) but some descendant Subsectors have no innovations at all? Those branches simply contribute zero results — no error.
- What happens when someone tries to delete/disable a taxonomy node that is still referenced by at least one Innovation's target industries or one Actor's affiliations? The deletion/disable action is blocked, with a message indicating the node is in use. No actor-facing capability to delete/disable nodes exists in this feature; this invariant is enforced and tested at the domain/persistence layer only, as a safeguard for future administrative tooling.
- How does the system handle an Idea Generator-type actor attempting to set industry affiliations (a partner-only capability)? The capability is not exposed for that actor type.
- What happens when two different taxonomy nodes at different levels happen to share the same display name (e.g., "Software" as both a Sector under one Industry and a Subsector under another)? Each node is a distinct entity; identical names at different positions in the hierarchy do not collide or merge. The same applies to same-level nodes under different parents (e.g., two Sectors both named "Software" under different Industries) — only sibling nodes that share both the same level and the same parent must have unique names.
- What happens when seed data (or, hypothetically, any future data entry) would create two sibling nodes with the identical name under the same parent? This is rejected/blocked as a data integrity violation — sibling names must be unique within their parent at every level.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: System MUST represent industry classification as a 4-level hierarchy — Industry (top) → Supersector → Sector → Subsector (leaf) — where every node below the top level has exactly one parent, and sibling nodes sharing the same parent MUST have unique names (name collisions are permitted only across different parents or different levels).
- **FR-002**: System MUST allow an Innovation to be associated with one or more leaf-level Subsectors as its target industries, replacing the current single-level flat Industry association.
- **FR-003**: System MUST allow an Innovation's target Subsectors to span more than one top-level Industry (targeting is not restricted to a single branch).
- **FR-004**: System MUST preserve the existing rule that an Innovation needs at least one target industry (now: at least one target Subsector) before it can be marked ready for submission.
- **FR-005**: System MUST allow discovery/browsing of innovations to be filtered by a taxonomy node at any level (Industry, Supersector, Sector, or Subsector); filtering by a non-leaf node MUST include innovations targeting any Subsector beneath that node at any depth.
- **FR-006**: System MUST allow actors whose type is Manufacturing, Sales & Marketing, or R&D to declare zero or more Subsector affiliations on their profile, and to add or remove affiliations at any time after registration.
- **FR-007**: System MUST NOT offer the industry-affiliation capability to actor types other than Manufacturing, Sales & Marketing, and R&D (e.g., not to Idea Generator or Investor actors).
- **FR-008**: System MUST allow a partner actor (Manufacturing, Sales & Marketing, or R&D) with at least one declared affiliation to retrieve the list of open, published innovations whose target Subsectors intersect that actor's affiliations. An innovation is open from the time it is published until its partners are selected.
- **FR-009**: System MUST prevent a taxonomy node at any level from being deleted or disabled while it is still referenced by at least one Innovation's target industries or one Actor's affiliations. This feature does not include any actor-facing capability to delete or disable taxonomy nodes; the protection MUST be enforced within the taxonomy domain model itself — guarding both deletion and disablement for any caller — rather than relying solely on the database's foreign-key restrict behavior, which only catches actual row deletion and not a disablement state change. Verified by a direct unit/integration test rather than through an exposed endpoint or UI.
- **FR-010**: System MUST seed the industry taxonomy with a specific, fully-defined classification covering 10 top-level Industries, 20 Supersectors, 41 Sectors, and 114 Subsectors (e.g., Industry "Oil & Gas" → Supersector "Oil & Gas" → Sector "Oil & Gas Producers" → Subsectors "Exploration & Production", "Integrated Oil & Gas"; Industry "Health Care" → Supersector "Health Care" → Sector "Pharmaceuticals & Biotechnology" → Subsectors "Biotechnology", "Pharmaceuticals"; and so on through Industrials, Technology, Financials, Telecommunications, Consumer Services, Utilities, Basic Materials, and Consumer Goods). This is the full, named seed data set for the feature — not a placeholder — and every node and parent-child relationship is exactly as specified, not to be invented or substituted.
- **FR-011**: System MUST provide a guided Subsector-selection picker that offers both hierarchical drill-down (Industry → Supersector → Sector → Subsector) and a live name-search/autocomplete across all leaf Subsectors; the search MUST match a Subsector by its own name or by the name of any of its parents, and list matches on the Subsector's own name first; either interaction path MUST resolve to a leaf-level Subsector selection.
- **FR-012**: System MUST allow every partner actor type (Manufacturing, Sales & Marketing, and R&D) to sign in from the client, so that each can reach the capabilities in FR-006 and FR-008. This MUST NOT change what any actor type is permitted to do, and the sign-in change requires human review before merge. That review was given on 2026-12-28 for the change as written under T050 in [blueprint.md](./blueprint.md); any other sign-in change needs a new review.

### Key Entities *(include if feature involves data)*

- **Industry**: Top-level classification node (e.g., "Industrials"). Has a name and zero or more child Supersectors. Replaces today's flat `Industry` entity, which becomes the root of this hierarchy.
- **Supersector**: Second-level node (e.g., "Industrial Goods & Services"). Belongs to exactly one Industry; has zero or more child Sectors.
- **Sector**: Third-level node (e.g., "Industrial Engineering"). Belongs to exactly one Supersector; has zero or more child Subsectors.
- **Subsector**: Leaf-level node (e.g., "Industrial Machinery"). Belongs to exactly one Sector. This is the level that Innovations target and Actors affiliate with.
- **Innovation** (existing entity, extended): Its target-industries association now points to one or more Subsectors instead of one or more flat Industry rows.
- **Actor** (existing entity, extended): Manufacturing, Sales & Marketing, and R&D actors gain an optional collection of affiliated Subsectors describing their specialization.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: An idea owner can locate and select the correct leaf-level Subsector for their innovation in under 30 seconds using a guided picker that combines hierarchical drill-down with live name search, without needing to know the full hierarchy path in advance. This is a human-task-completion metric (elapsed time for a person to find and pick the right node) and is distinct from, and not satisfied merely by, the picker's data/UI load time. It is met when, in a timed test, five people who have never used the application each match six everyday-language invention descriptions to a Subsector (30 attempts), at least 27 attempts end with the correct Subsector in under 30 seconds, and no description is failed by more than one person.
- **SC-002**: Filtering the discovery list by any hierarchy level returns exactly the innovations targeting that node or any of its descendants — zero innovations outside that branch, zero missing innovations within it.
- **SC-003**: A partner actor can declare an industry affiliation and, on the very next view, see their personalized matching-innovations list reflect that change — no stale results.
- **SC-004**: 100% of innovations created under the new taxonomy have at least one valid, non-null target Subsector (no orphaned or broken references), verified across all seeded demo scenarios.
- **SC-005**: Every actor type and industry scenario already present in seed/demo data has at least one relevant Subsector available to select — no "no options available" dead ends in the picker for existing demo flows.

## Assumptions

- Industry affiliation for partner actors is optional at all times — it is not required during registration and can be left empty indefinitely without blocking any other actor capability (consistent with Constitution Principle 1, User Experience First: registration stays simple).
- No operational data migration is required. Per the project constitution (Constraint 2: No Data Migration — the legacy system is dormant with no operational data), the 10 existing flat seed `Industry` rows are simply replaced by new seed data expressed in the 4-level hierarchy, not migrated row-by-row.
- The matching capability in User Story 4 is a direct filter on declared affiliations (returns innovations whose target Subsectors intersect the actor's affiliated Subsectors) — it is explicitly **not** a scored or ranked recommendation engine. The constitution's v1.0 scope already excludes an "advanced recommendation engine" (deferred to v2.0), and Constitution Principle 3 (Simplicity Over Cleverness) favors the plain-filter interpretation here.
- This is a breaking change to the existing `Innovation.TargetIndustries` association and the existing flat `Industry` entity (used today by innovation creation, update, listing/filtering, and seed data). Updating those call sites and any Angular client UI that displays or selects industries is implementation work for the planning phase, not specified here.
- The seed taxonomy follows the user-supplied classification exactly (10 Industries / 20 Supersectors / 41 Sectors / 114 Subsectors — the structure matches the well-known Industry Classification Benchmark scheme), superseding the earlier placeholder assumption of a smaller curated subset. It can be extended with additional nodes later without a breaking change, since adding leaf Subsectors under existing parents does not alter the shape of the hierarchy.
- The supplied seed data places one Subsector ("Pharmaceuticals") under the "Health Care Equipment & Services" Sector where every other Subsector in that branch is a biotech/medical-equipment concept; every other Industry's Pharmaceuticals-style node sits under a "Pharmaceuticals & Biotechnology" Sector alongside "Biotechnology". This is treated as a data-entry inconsistency in the source script, not a deliberate rule: the implementation plan will seed "Pharmaceuticals" under the "Pharmaceuticals & Biotechnology" Sector (next to "Biotechnology"), matching the pattern used everywhere else in the supplied taxonomy.
- The discovery filter and matching view in this spec describe required capabilities, not a specific UI layout (e.g., breadcrumb vs. tree picker) — that choice belongs to the implementation plan.
