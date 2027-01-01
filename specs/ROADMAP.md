# Innoventity Platform Development Roadmap

## Vision to Implementation Tracking

**Last Updated**: January 1, 2027
**Constitutional Alignment**: See [constitution.md](../.specify/memory/constitution.md)
**Gap Analysis Reference**: [innovation-bid-domain-gap-analysis.md](../.specify/analysis/innovation-bid-domain-gap-analysis.md)
**Phase 001 Status**: ✅ **MERGED TO MAIN** (Merge commit: 5b200d5, Date: April 12, 2026)

**Scope Semantics**:
- **Merged Baseline**: Phase 001 deliverables shipped on merge commit 5b200d5.
- **Deferred Backlog**: Remaining unchecked items in `specs/001-platform-core/tasks.md` are planned post-merge work.
- **Active Scope**: Starts only when a dedicated feature branch/spec is explicitly opened.

**Status Authority Contract**:
1. Feature `tasks.md` is authoritative for execution state of that feature.
2. This `ROADMAP.md` is authoritative for phase sequencing and cross-feature intent.
3. The earlier status snapshots (`STATUS_REPORT.md`, `NEXT_ACTIONS.md`) have been removed; do not rely on links to them.

---

## Document Purpose

This roadmap ensures **all recommendations from legacy domain analysis are captured** in phase-appropriate specifications and not forgotten. Each item links to:

1. **Specification** (WHAT user needs)
2. **Plan** (HOW to implement technically)
3. **Gap Analysis Section** (WHY it matters from legacy insight)

**Use this document to**:

- ✅ Verify phase scope before starting implementation
- ✅ Ensure gap analysis recommendations aren't lost between phases
- ✅ Track constitutional compliance evolution (98/100 → 100/100)
- ✅ Answer "when do we implement X?" questions

---

## Phase Completion Status

| Phase | Status | Branch | Spec | Tests | Gap Analysis Coverage |
| ------- | --------  | -------- | ------ | ------- | ---------------------- |
| **Phase 0 Backend (MVP core)** | ✅ **MERGED** | `001-platform-core` → `Main` | [spec.md](001-platform-core/spec.md) | 112/115 ✅ | Registration/auth + view innovation backend slice complete |
| **Phase 0 Full Scope (Backend + Infra + Frontend + CI/CD)** | ✅ **MERGED** | `001-platform-core` → `Main` | [spec.md](001-platform-core/spec.md) | MVP accepted with documented frontend limitations | Full MVP includes Angular client + infra automation + CI/CD validation + browser E2E |
| **Phase 0.5 (Foundation)** | ✅ **MERGED** | `002-domain-enhancements` → `001-platform-core` → `Main` | [spec.md](002-domain-enhancements/spec.md) | 31/31 ✅ | EntityBase, Actor name/address, and contract alignment complete |
| **Phase 0.6 (API Completion)** | ✅ **MERGED** | `003-api-completion` → `001-platform-core` → `Main` | [spec.md](003-api-completion/spec.md) | 17/17 tasks ✅ | Innovation CRUD + bid management + journey testing + traceability complete |
| **Phase 1a (Frontend CI/CD)** | ✅ **MERGED** | `002-frontend-cicd` → `Main` | [spec.md](002-frontend-cicd/spec.md) | 84/84 tasks ✅ (T082–T085 deferred to `004-pattern-d-nightly-e2e`) | Angular 19 CI/CD → Azure Static Web Apps; approval gate; Pester validation; Pattern D nightly E2E scaffold |
| **Phase 1b (Pattern D Nightly E2E)** | ✅ **MERGED** | `004-pattern-d-nightly-e2e` → `Main` | TBD | T082–T085 (secrets + prod account + first run + failure notify) | Operational close of nightly Playwright journey tests against production |
| **Phase 1c (Partner Selection Foundation)** | ✅ **MERGED** | `004-partner-selection` → `Main` | [spec.md](004-partner-selection/spec.md) | 14/14 ✅ | `POST /innovations/{id}/select-partners` complete; 14 integration tests covering all 8 scenarios + full error contract; NFR-003 audit trail (`SelectedByActorId` + `PartnerSelectionCompletedOn`); 39 tasks done (T090–T128, T122 deferred to staging) |
| **Phase 1d (FormalResponse Hierarchy)** | ✅ **MERGED** | `005-formalresponse-hierarchy` → `Main` | [spec.md](005-formalresponse-hierarchy/spec.md) | 49/49 tasks ✅, 195 tests, mutation 74.95% | Polymorphic FormalResponse (TPH) + typed bid endpoints + yearly projections with mandatory rationale fields (§2.1, §2.4) |
| **Phase 1e (ProductIdea Composition)** | ✅ **MERGED** | `006-productidea-composition` → `Main` (PR #13, 2026-10-18) | [spec.md](006-productidea-composition/spec.md) | 42/42 tasks ✅, 278 backend tests, 87 client tests, mutation 77.5% | Innovation composed into IdeaSummary/Product/Market/CollaborationRequirement + completeness validation methods (§1.1, §1.2); Angular client updated to nested shape |
| **Phase 2a (Industry Taxonomy)** | ✅ **MERGED** | `007-industry-taxonomy` → `Main` (PR #16, 2026-12-31; live 2027-01-01) | [spec.md](007-industry-taxonomy/spec.md) | 63/64 tasks (T064 waived), 434 backend tests, 174 client tests, mutation 84.81% | 4-level taxonomy, subsector targeting, discovery at any level, partner affiliations and matching (§1.4.3) |
| **Phase 2 (Engagement)** | 🏃 IN PROGRESS (1 of 4 features done) | TBD | [See below](#phase-2-in-progress---engagement--communication) | TBD | Remaining: messaging, interest tracking, public comments |
| **Phase 3 (Virtual Incubator)** | 💡 VISION | TBD | Not yet specified | TBD | BusinessPlan aggregate, collaboration workspace |

**Legend**: ✅ Complete | 🏃 In Progress | 📋 Planned | 💡 Vision | ⏸️ Deferred

### Phase 0 Full Scope - Completion Notes

- **Infrastructure automation (Phase 2b)**: ✅ T068, T069, T070 COMPLETE (validated 2026-04-04)
- **Quickstart validation**: ✅ T059 COMPLETE (2026-04-06)
- **CI/CD operational validation (Phase 6b / CHK031)**: ✅ T076, T077, T078 COMPLETE for MVP tracking; `drift.yml` scheduled cron validation remains a post-merge operational follow-up, not a Phase 0 blocker
- **Frontend shell + browser E2E (Phase 7)**: ✅ T071-T075 COMPLETE for MVP scope with documented limitations (26/28 unit tests passing, 1/3 Playwright tests passing due to test-context timing issue)
- **Accepted MVP limitation**: Angular client CI/CD to Azure Static Web Apps is deferred to Phase 1; manual `swa deploy` remains acceptable for demo/pilot scope

Source of truth: `specs/001-platform-core/tasks.md` and `specs/001-platform-core/plan.md` ("Phase 0 Scope: backend + minimal frontend"; "MVP Goal: Register -> Activate -> Login -> View Innovation via Angular client").

Phase 001 is complete as a merged baseline; remaining unchecked items in `specs/001-platform-core/tasks.md` are deferred post-merge backlog and are not active scope unless explicitly activated in a new feature phase.

---

## Phase 0.6 (Completed) - API Completion & Subcutaneous Testing

**Branch**: `003-api-completion`
**Duration**: 3 weeks (Feb 3-24, 2026)
**Status**: ✅ COMPLETE (T001-T017 done)

### Scope Summary

Focus on **bid submission and viewing** (NOT partner selection, NOT financial projections). Intentionally simplified for MVP validation.

### Implemented (Gap Analysis Aware)

| Feature | Implementation | Gap Analysis Notes |
| --------- | --------------- | ------------------- |
| **POST /innovations/{id}/bids** | Generic Bid entity | ✅ Phase 1 will refactor to FormalResponse hierarchy ([§2.1](../.specify/analysis/innovation-bid-domain-gap-analysis.md#21-legacy-formalresponse---polymorphic-hierarchy)) |
| **Bid eligibility rules (R4.1)** | 7 validation rules | ✅ Covers actor type, ownership, duplicate prevention |
| **Bid content rules (R4.2)** | Manual validation (200+ char proposal) | ⚠️ Phase 1 will add structured financial projections ([§2.4](../.specify/analysis/innovation-bid-domain-gap-analysis.md#24-critical-gap---financial-projection-structure-loss)) |
| **Innovation entity** | Flat 63-property entity | ⚠️ Phase 1 will refactor to composition ([§1.1](../.specify/analysis/innovation-bid-domain-gap-analysis.md#11-legacy-productidea---rich-aggregate-structure)) |

### Explicitly Deferred to Phase 1

- ❌ Partner selection workflow (selection validation, irreversibility)
- ❌ Financial projection structures (ManufacturingInfo, SalesInfo, DevInfo)
- ❌ NPV calculation service
- ❌ Innovation composition (IdeaSummary, Product, Market)
- ❌ Rich domain behavior methods (IsReadyForSubmission, HasMinimumBids, etc.)

### Related Specifications

- **Current Phase Spec**: [003-api-completion/spec.md](003-api-completion/spec.md)
- **Current Phase Plan**: [003-api-completion/plan.md](003-api-completion/plan.md)
- **Current Phase Tasks**: [003-api-completion/tasks.md](003-api-completion/tasks.md)

---

## Phase 1a (Complete) - Frontend CI/CD Automation

**Branch**: `002-frontend-cicd` → `Main`
**Status**: ✅ **MERGED** (2026-05-30)
**Constitutional Goal**: 99/100 — operational excellence achieved

- Angular 19 → Azure Static Web Apps via GitHub Actions (`deploy-frontend.yml`)
- Approval gate (GitHub Environment: `production`), Pester validation, PR preview environments
- Pattern D nightly E2E scaffold merged (T078–T081); operational close in `004-pattern-d-nightly-e2e`
- Design: direct production deploy (no staging/swap); Playwright E2E excluded from CI (nightly only)
- **Spec**: [spec.md](002-frontend-cicd/spec.md) | **Tasks**: [tasks.md](002-frontend-cicd/tasks.md)

---

## Phase 1b (Complete) - Pattern D Nightly E2E Operational Close

**Branch**: `004-pattern-d-nightly-e2e`
**Status**: ✅ **MERGED**
**Scope**: T082–T085 only — provision secrets + prod test account + first run + failure notify

---

## Phase 1 (Domain Richness) - Domain Richness & Rich Behavior

**Status**: ✅ **COMPLETE** — FormalResponse Hierarchy ✅ complete (`005`), Partner Selection ✅ complete (`004`), ProductIdea Composition ✅ complete (`006-productidea-composition`, merged 2026-10-18)
**Constitutional Goal**: 99/100 score (domain model maturity) — achieved with 006's merge

#### 1. ProductIdea Composition Pattern

**Effort**: 2-3 days | **Priority**: HIGH | **Spec**: [006-productidea-composition/spec.md](006-productidea-composition/spec.md) — authoritative; supersedes [§R3.5](002-domain-enhancements/spec.md#r35-productidea-composition-pattern)

**Gap Analysis Reference**: [§1.1 Legacy ProductIdea Aggregate](../.specify/analysis/innovation-bid-domain-gap-analysis.md#11-legacy-productidea---rich-aggregate-structure)

**Problem Solved**: Current flat Innovation entity (~28 properties as of feature 005) violates separation of concerns. Users think in distinct stages: (1) Idea summary, (2) Product details, (3) Market analysis, (4) Collaboration needs.

**What Changes**:

```
FROM: Innovation (flat entity, ~28 properties)

TO:   Innovation (aggregate root)
        ├── IdeaSummary (owned entity)
        ├── ProductDetails (owned entity)
        ├── MarketDetails (owned entity)
        └── CollaborationRequirement (owned entity)
```

**Breaking Changes**: YES

- Database: Columns renamed (Innovation_Summary_Title, Innovation_Product_Description, etc.)
- API: Request/response DTOs restructured
- Tests: All Innovation seed data updated (~40 test fixtures)

**Domain Methods Added**:

- `IsIdeaSummaryComplete()` - validates title, research type, background
- `IsProductDetailsComplete()` - validates description, tech details
- `IsMarketDetailsSectionComplete()` - validates market size, target industries
- `IsReadyForSubmission()` - composes all section completeness checks (wired into the existing submit path)
- `Submit()` - richer state machine **deferred beyond 006** (clarification 2026-07-26)

**User Stories Enabled**:

- US Submit-1: Multi-step innovation submission workflow *(enabled by composition; implemented in a later feature)*
- US Submit-2: Save incomplete drafts (progressive disclosure) *(enabled by composition; implemented in a later feature)*
- US Submit-3: Validation gates prevent incomplete submissions *(delivered by 006)*

**Current Status**: ✅ **COMPLETE** (branch `006-productidea-composition`, merged to `Main` via PR #13, 2026-10-18)

- Clarified scope (recorded in 006 spec): composition + validation methods only; all ~28 current fields kept via explicit field-mapping table; existing rows preserved via in-place EF Core mapping (verified no-op migration); backend + Angular client updated to the nested shape
- Deferred by clarification (still out of scope): multi-step form UI, draft-save endpoints, `Submit()` state machine, legacy-only fields (`HasRightToUse`, `BriefSketch`, `CollaborationType`, `DesiredTimeline`)
- All 42 tasks complete: backend (US1-US3), Angular client (US4), and polish (mutation testing 77.5%, quickstart validation, doc updates)

---

#### 2. FormalResponse Polymorphic Hierarchy

**Effort**: 3-4 days | **Priority**: CRITICAL | **Spec**: [§R3.6](002-domain-enhancements/spec.md#r36-formalresponse-strategy-pattern)

**Gap Analysis Reference**: [§2.1 Legacy FormalResponse Hierarchy](../.specify/analysis/innovation-bid-domain-gap-analysis.md#21-legacy-formalresponse---polymorphic-hierarchy)

**Problem Solved**: Current generic Bid entity with free-text proposal prevents:

- ❌ Objective bid comparison (cannot calculate NPV without structured data)
- ❌ Financial modeling (business plan requires projection tables)
- ❌ Type-safe querying (cannot distinguish Manufacturing vs Sales bids at compile time)

**What Changes**:

``` text
FROM: Bid (single generic entity)
        - Location: string
        - ParticipationType: string
        - ParticipationProposal: string (free text)

TO:   FormalResponse (abstract base)
        ├── ManufacturingResponse
        │     └── YearlyManufacturingCosts: Dictionary<int, ManufacturingInfo>
        │           - ProductionVolume + Rationale
        │           - UnitCost + Rationale
        │           - DistributionExpense + Rationale
        │
        ├── SalesMarketingResponse
        │     └── YearlySales: Dictionary<int, SalesInfo>
        │           - UnitsSold + Rationale
        │           - UnitPrice + Rationale
        │           - SalesExpense + Rationale
        │
        ├── ResearchDevelopmentResponse
        │     ├── ProductDevelopmentDuration: int (years)
        │     └── YearlyDevelopmentCosts: Dictionary<int, DevInfo>
        │           - InfrastructureCost + Rationale
        │           - PeopleCost + Rationale
        │
        └── InvestorResponse
              └── Response: string (simple feedback)
```

**Breaking Changes**: YES

- Database: Table renamed (Bids → FormalResponses), add Discriminator column, add JSON columns for yearly projections
- API: Separate endpoints for each bid type (`POST /innovations/{id}/bids/manufacturing`, `POST .../bids/sales`, etc.)
- Tests: Update bid submission tests for type-specific data structures

**Rationale Fields Requirement**:
Every financial projection field MUST have companion rationale field (min 20 characters). Creates audit trail for investors and business plan justification.

**Example Financial Projection**:

```json
ManufacturingResponse for Innovation X:
{
  "yearlyProjections": {
    "1": {
      "productionVolume": 10000,
      "productionVolumeRationale": "Based on quotations from suppliers A, B, C. Initial capacity 15K units, 70% utilization for ramp-up phase.",
      "unitCost": 5.50,
      "unitCostRationale": "Materials $3.50 (aluminum extrusion), labor $1.50 (3 hrs @ $50/hr), overhead $0.50 (15% allocation).",
      "distributionExpense": 1.20,
      "distributionExpenseRationale": "Global logistics average: Europe $0.80/unit, Asia $1.40/unit, Americas $1.30/unit. Weighted by target markets."
    },
    "2": { /* Year 2 projections... */ },
    // Years 3-5...
  }
}
```

**Domain Services Enabled**:

- `IProjectValuationService.Calculate()` - NPV calculation across 3 response types
- Type-safe partner queries: `GetSelectedPartner<ManufacturingResponse>()`

**User Stories Enabled**:

- US SelectPartner-1: Compare bids side-by-side with financial projections
- US BusinessPlan-1: Auto-generate financial model from accepted bids
- US Valuation-1: Calculate NPV for scenario comparison

**Current Status**: ✅ **COMPLETE** (branch `005-formalresponse-hierarchy`, merged to `Main` via PR #12, 2026-07-18)

- All 49 tasks done; 195 tests passing; mutation score 74.95% (clears constitution >70% floor)
- Spec, plan, tasks, and manual test runbook in `specs/005-formalresponse-hierarchy/`

---

#### 3. Partner Selection Workflow

**Effort**: 2 days | **Priority**: HIGH | **Spec**: ⚠️ SPEC-ONLY (needs plan + tasks activation)

**Gap Analysis Reference**: [§2.6 Partnership Selection Workflow](../.specify/analysis/innovation-bid-domain-gap-analysis.md#26-partnership-selection-workflow-comparison)

**Problem Solved**: Phase 0.6 ends at "view bids". No workflow for:

- Idea owner selecting partners (one Manufacturing + one Sales + one R&D)
- Validation that minimum bids received before selection
- Irreversibility enforcement (cannot change after BusinessPlan created)
- State transition to "InCollaboration" status

**What Changes**:

```
NEW Domain Methods on Innovation:
- HasMinimumBidsForSelection() → checks ≥1 bid per required type
- HasPartnerSelectionCompleted() → checks 3 accepted bids (one per type)
- SelectPartners(mfgId, salesId, rdId) → validates + transitions state

NEW Endpoints:
- POST /innovations/{id}/select-partners
    Body: { manufacturingBidId, salesBidId, rdBidId }
    Validates:
      1. Caller is innovation owner
      2. Innovation status = Published (not Draft, not already InCollaboration)
      3. Minimum bids met (HasMinimumBidsForSelection)
      4. Selection not already completed
      5. Each bid exists and not already accepted
      6. No duplicate partner types (cannot select 2 Manufacturing bids)

    On success:
      - Set Accepted=true, AcceptedOn=DateTime.UtcNow for 3 selected bids
      - Update Innovation.Status = InCollaboration
      - Set Innovation.PartnerSelectionCompletedOn = DateTime.UtcNow
      - Trigger domain event: PartnersSelectedEvent
      - Send email notifications to selected partners

- GET /innovations/{id}/selected-partners
    Returns: Array of 3 accepted bids with actor details
```

**Validation Rules** (from legacy SelectCollaborationPartnerCommandHandler):

```csharp
Rule 1: MustNotHaveCollabSelectionProcessCompleted
  → Enforces: HasPartnerSelectionCompleted() == false
  → Reason: Partner selection is IRREVERSIBLE (constitution principle)

Rule 2: MustSelectBidsFromAllCollabTypes
  → Enforces: Exactly one bid selected from Manufacturing, Sales, R&D
  → Reason: All three roles required for commercialization

Rule 3: SelectedBidsMustBeValid
  → Enforces: Each selected bid exists, not already accepted, belongs to innovation
  → Reason: Prevent invalid state (orphaned acceptances)
```

**Breaking Changes**: Minimal

- Database: Add `Innovation.PartnerSelectionCompletedOn: DateTime?` column
- No impact on existing Phase 0.6 endpoints

**User Stories Enabled**:

- US SelectPartner-2: Select collaboration team through structured process
- US SelectPartner-3: System enforces one partner per type rule
- US SelectPartner-4: Cannot change selection after commitment (irreversibility)

**Current Status**: ✅ **IMPLEMENTED** (branch `004-partner-selection`, PR pending merge)

- Spec, plan, and tasks fully codified in `specs/004-partner-selection/`
- `POST /innovations/{id}/select-partners` endpoint complete with all 12 validation steps and atomic mutation
- 14 integration tests — all 8 spec scenarios + full error contract (401/403/404/409/422)
- NFR-003 audit trail complete: `SelectedByActorId` (selector), `PartnerSelectionCompletedOn` (timestamp), immutable Accepted bid states (selected bid IDs)
- Stryker mutation testing configured for `SelectPartners.cs` with constitution-compliant thresholds

---

### Specifications Status

| Requirement | Spec Document | Plan Document | Gap Analysis Link | Status |
|-------------|--------------|---------------|-------------------|--------|
| **R3.5: ProductIdea Composition** | ✅ [006/spec.md](006-productidea-composition/spec.md) (supersedes 002 §R3.5) | ✅ [006/plan.md](006-productidea-composition/plan.md) | [§1.1](../.specify/analysis/innovation-bid-domain-gap-analysis.md#11-legacy-productidea---rich-aggregate-structure) | ✅ COMPLETE (merged 2026-10-18, PR #13) |
| **R3.6: FormalResponse Hierarchy** | ✅ [005/spec.md](005-formalresponse-hierarchy/spec.md) (supersedes 002 §R3.6) | ✅ [005/plan.md](005-formalresponse-hierarchy/plan.md) | [§2.1](../.specify/analysis/innovation-bid-domain-gap-analysis.md#21-legacy-formalresponse---polymorphic-hierarchy) | ✅ COMPLETE (merged 2026-07-18) |
| **Partner Selection Workflow** | ✅ [004/spec.md](004-partner-selection/spec.md) | ✅ [004/plan.md](004-partner-selection/plan.md) | [§2.6](../.specify/analysis/innovation-bid-domain-gap-analysis.md#26-partnership-selection-workflow-comparison) | ✅ COMPLETE (merged via PR #10) |
| **Rich Domain Behavior Methods** | ✅ [006/spec.md](006-productidea-composition/spec.md) | ✅ [006/plan.md](006-productidea-composition/plan.md) | [§1.2](../.specify/analysis/innovation-bid-domain-gap-analysis.md#12-legacy-productidea---rich-domain-behavior) | ✅ COMPLETE (merged 2026-10-18, PR #13) |

---

## Phase 2 (In Progress) - Engagement & Communication

**Status**: 🏃 IN PROGRESS — Industry Hierarchy ✅ complete (`007`); messaging, interest tracking and comments have no specifications yet
**Constitutional Goal**: 100/100 score (full legacy feature parity)

### Features to Specify

#### 1. Industry Hierarchy (4-Level Taxonomy)

**Effort**: 3-4 days | **Priority**: MEDIUM | **Spec**: [007-industry-taxonomy/spec.md](007-industry-taxonomy/spec.md) — authoritative; supersedes the sketch below

**Gap Analysis Reference**: [§1.4.3 Missing Concept: Industry Hierarchy](../.specify/analysis/innovation-bid-domain-gap-analysis.md#missing-concept-3-industry-hierarchy-subsector-targeting)

**Problem Solved**: The earlier flat `Industry` list prevented:

- Fine-grained discovery (innovation targets "Medical Imaging" but Industry="Healthcare" too broad)
- Multiple industry targeting (innovation relevant to 3 subsectors)
- Industry-affiliated actor profiles (Manufacturing company specializes in "Automotive Electronics" subsector)

**Original sketch**:

```
Industry (Top Level - e.g., "Healthcare")
  └── Supersector (e.g., "Medical Devices")
      └── Sector (e.g., "Diagnostic Equipment")
          └── Subsector (Leaf - e.g., "Imaging Systems")

Changes:
- Innovation.Market.TargetIndustries: IList<Subsector> (allows multiple)
- Actor (Manufacturing/Sales/R&D types): AffiliatedIndustries: IList<Subsector>
- Discovery filtering: Search by subsector (precise matching)
- Recommendation engine: Match innovation subsectors with actor affiliations
```

**Migration Complexity**: MEDIUM

- 4 new tables (Industry, Supersector, Sector, Subsector)
- Seed data required (industry taxonomy from standard classification system)
- Migrate existing IndustryId (map flat strings to appropriate Subsector)

**User Stories Delivered**:

- US Discovery-1: Filter innovations by any level, from Industry down to one Subsector
- US Profile-1: Manufacturing, Sales & Marketing and R&D actors declare Subsector affiliations
- US Match-1: Partners see published innovations that target their affiliated Subsectors (a plain filter; scored recommendations stay out of scope until v2.0)

**Current Status**: ✅ **COMPLETE** (branch `007-industry-taxonomy`, merged to `Main` via PR #16 on 2026-12-31, live since 2027-01-01)

- Seeded from the supplied classification: 10 Industries, 20 Supersectors, 41 Sectors and 114 Subsectors
- Delivered with it: the client's first innovation form, affiliations and matching pages, main navigation, and R&D sign-in
- Breaking API changes are listed in [plan.md](007-industry-taxonomy/plan.md#breaking-change-review-t049). No existing innovation-to-industry links were migrated
- Mutation testing: 84.81% for the full run of the released code (994 of 1,172 mutants caught, [2027-01-01 run](https://github.com/khaledm/innoventity-prototype-redux/actions/runs/53170766635)). The endpoints and taxonomy classes that 007 added or rewrote score 88.9-100% each
- Acceptance: the manual tests were marked done by the project owner. SC-001 (finding a Subsector in under 30 seconds) is not measured: the project owner waived its timed test on 2027-01-01 (T064)

---

#### 2. IdeaCommunication (Private Actor Messaging)

**Effort**: 3 days | **Priority**: MEDIUM | **Spec**: ⚠️ NOT YET DOCUMENTED

**Gap Analysis Reference**: [§3.1 IdeaCommunication - Actor Messaging System](../.specify/analysis/innovation-bid-domain-gap-analysis.md#31-ideacommunication---actor-messaging-system)

**Problem Solved**: Before formal bid submission, actors may want to:

- Ask idea owner clarifying questions (private inquiry)
- Idea owner can invite specific actors to view innovation
- Soft engagement before formal commitment

**What To Implement**:

```
IdeaCommunication entity:
- IdeaSent: Innovation reference
- CommunicatedTo: Actor reference (recipient)
- Message: string (initial message)
- Viewed: bool (read receipt)
- CommunicatedOn: DateTime
- Feedback: Feedback value object (optional reply)
    - Suggestion: string
    - InformationRequest: string
    - ReceivedOn: DateTime

Endpoints:
- POST /innovations/{id}/invite-actor → Idea owner sends invitation to specific actor
- GET /my-communications → Actor views received messages
- PUT /communications/{id}/respond → Actor replies with feedback
- GET /innovations/{id}/communications → Idea owner views communication thread
```

**Distinct From**:

- **Bids**: Private inquiry vs. formal proposal
- **Comments** (Phase 3): Private 1-to-1 vs. public discussion

**User Stories to Write**:

- US Engage-1: Idea owner invites Manufacturing actor to view innovation
- US Engage-2: Manufacturing actor asks questions before bidding
- US Engage-3: Idea owner responds to inquiry → Actor submits bid

**⚠️ ACTION REQUIRED**:

- Create `specs/008-private-messaging/spec.md` *(renumbered)*
- Design notification system (email + in-app)
- Consider anti-spam measures (rate limiting, actor verification)

---

#### 3. RegisteredInterest (Bookmarking & Engagement Tracking)

**Effort**: 2 days | **Priority**: MEDIUM | **Spec**: ⚠️ NOT YET DOCUMENTED

**Gap Analysis Reference**: [§3.2 RegisteredInterest - Engagement Tracking](../.specify/analysis/innovation-bid-domain-gap-analysis.md#32-registeredinterest---engagement-tracking)

**Problem Solved**: Actor workflow for innovation discovery:

1. Browse innovations → Find 5 interesting → **How to track them?**
2. Not ready to bid yet → **How to get updates?**
3. Not relevant → **How to stop seeing it?**

**What To Implement**:

```
RegisteredInterest entity:
- InterestedMember: Actor reference
- Idea: Innovation reference
- InterestLevel: enum
    - Interested (bookmark, receive updates)
    - NotInterested (dismissed, stop suggestions)
    - Involved (submitted bid or selected partner - auto-set)

Endpoints:
- POST /innovations/{id}/register-interest → Actor bookmarks innovation
- DELETE /innovations/{id}/register-interest → Actor dismisses
- GET /my-interests → List bookmarked innovations (with status updates)

Email Notifications:
- Weekly digest: "3 innovations you're watching received new bids"
- Status change: "Innovation X partner selection completed"

Analytics for Idea Owner:
- "15 actors watching, 2 bids submitted" (engagement funnel)
```

**User Stories to Write**:

- US Bookmark-1: Manufacturing actor saves 5 innovations for later review
- US Bookmark-2: Actor receives weekly digest of watched innovations
- US Dismiss-1: Actor marks innovation "Not Interested" → Never suggested again
- US Analytics-1: Idea owner sees engagement metrics (watchers vs. bidders)

**⚠️ ACTION REQUIRED**:

- Create `specs/009-interest-tracking/spec.md` *(renumbered)*
- Design email notification system (digest frequency, opt-out)
- Plan analytics dashboard for idea owners

---

#### 4. Comment System (Public Discussion)

**Effort**: 2 days | **Priority**: LOW | **Spec**: ⚠️ NOT YET DOCUMENTED

**Gap Analysis Reference**: [§3.3 Comment System - Public Discussion](../.specify/analysis/innovation-bid-domain-gap-analysis.md#33-comment-system---public-discussion)

**Problem Solved**: Public Q&A and community engagement on innovations.

**What To Implement**:

```
Comment entity:
- PostedBy: Actor reference
- ForIdea: Innovation reference
- Content: string
- PostedOn: DateTime
- Replies: IList<Comment> (nested comments)

Endpoints:
- POST /innovations/{id}/comments → Add public comment
- GET /innovations/{id}/comments → List all comments (threaded)
- DELETE /comments/{id} → Comment author or idea owner can delete
```

**Distinct From**:

- **IdeaCommunication**: PUBLIC (everyone sees) vs. PRIVATE (1-to-1)

**User Stories to Write**:

- US Comment-1: Actor posts public question on innovation
- US Comment-2: Idea owner replies to question (visible to all)
- US Comment-3: Threaded discussion for complex topics

**⚠️ ACTION REQUIRED**:

- Create `specs/010-public-comments/spec.md` *(renumbered)*
- Design moderation system (spam prevention, inappropriate content)
- Consider abuse prevention (rate limiting, comment approval for new users)

---

### Phase 2 Specifications Summary

| Feature | Spec Needed | Plan Needed | Gap Analysis Link | Priority | Effort |
| --------- | ------------- | ------------- | ------------------- | ---------- | -------- |
| **Industry Hierarchy** | ✅ Done ([007](007-industry-taxonomy/spec.md)) | ✅ Done ([007](007-industry-taxonomy/plan.md)) | [§1.4.3](../.specify/analysis/innovation-bid-domain-gap-analysis.md#missing-concept-3-industry-hierarchy-subsector-targeting) | MEDIUM | 3-4 days |
| **IdeaCommunication** | ⚠️ YES | ⚠️ YES | [§3.1](../.specify/analysis/innovation-bid-domain-gap-analysis.md#31-ideacommunication---actor-messaging-system) | MEDIUM | 3 days |
| **RegisteredInterest** | ⚠️ YES | ⚠️ YES | [§3.2](../.specify/analysis/innovation-bid-domain-gap-analysis.md#32-registeredinterest---engagement-tracking) | MEDIUM | 2 days |
| **Comment System** | ⚠️ YES | ⚠️ YES | [§3.3](../.specify/analysis/innovation-bid-domain-gap-analysis.md#33-comment-system---public-discussion) | LOW | 2 days |

**Remaining Effort Estimate**: 7 days (the three features without specifications)

---

## Phase 2.5 (Future) - Security Hardening & Production Readiness

**Estimated Duration**: 1-2 weeks (May-Jun 2026)
**Status**: 💡 VISION (specifications NOT yet written)
**Constitutional Goal**: Align with Azure security best practices (zero-trust, passwordless auth)

### Features to Specify

#### 1. Entra ID Authentication for SQL Database

**Effort**: 2-3 days | **Priority**: HIGH (Security) | **Spec**: ⚠️ NOT YET DOCUMENTED

**Gap Analysis Reference**: Current reliance on SQL authentication (`sql_admin_password`) is acceptable for Phase 0 MVP but violates Azure security best practices for production systems.

**Problem Solved**: SQL authentication requires:

- ❌ Password rotation and secure storage (KeyVault dependency)
- ❌ Credential leakage risk (secrets in CI/CD, local dev)
- ❌ No granular access control (admin password = full access)
- ❌ Limited audit trail (who accessed what, when?)

**What To Implement**:

```hcl
# infrastructure/modules/sql-database/main.tf
resource "azurerm_mssql_server" "main" {
  # ... existing config ...

  azuread_administrator {
    login_username              = var.sql_admin_entra_user_principal_name
    object_id                   = var.sql_admin_entra_object_id
    tenant_id                   = var.tenant_id
    azuread_authentication_only = true  # 🔐 DISABLE SQL AUTH
  }
}

# App Service Managed Identity for database access
resource "azurerm_user_assigned_identity" "app_service" {
  name                = "${var.prefix}-api-identity"
  resource_group_name = var.resource_group_name
  location            = var.location
}

# Grant db_datareader + db_datawriter to App Service identity
# (via post-deployment SQL script or Terraform SQL provider)
```

**Migration Path**:

1. **Phase 1**: Add `azuread_administrator` block (keep SQL auth enabled: `azuread_authentication_only = false`)
2. **Phase 2**: Create App Service Managed Identity, grant SQL roles
3. **Phase 3**: Update connection string to use Managed Identity (remove password)
4. **Phase 4**: Set `azuread_authentication_only = true` (disable SQL auth completely)
5. **Phase 5**: Remove `sql_admin_password` from all secrets/tfvars

**Benefits**:

- ✅ **Passwordless**: No credentials to rotate, leak, or store
- ✅ **Least Privilege**: App Service identity has only `db_datareader` + `db_datawriter` (not `db_owner`)
- ✅ **Audit Trail**: Entra ID logs every access attempt with identity context
- ✅ **Zero-Trust Alignment**: Identity-based access, not secret-based

**Breaking Changes**: YES (connection string format changes)

```csharp
// BEFORE (SQL Auth)
"Server=tcp:innoventity-dev-sql.database.windows.net;Database=Innoventity;User ID=sqladmin;Password={password};"

// AFTER (Managed Identity)
"Server=tcp:innoventity-dev-sql.database.windows.net;Database=Innoventity;Authentication=Active Directory Default;"
```

**User Stories to Write**:

- US Security-1: App Service authenticates to SQL using Managed Identity (no password)
- US Security-2: Database administrator uses personal Entra ID account (no shared password)
- US Security-3: Audit logs show which identity accessed database and when
- US Security-4: Revoke developer access by removing Entra ID role (instant, no password change)

**References**:

- [Azure SQL Database authentication best practices](https://learn.microsoft.com/azure/azure-sql/database/authentication-aad-configure)
- [Use Managed Identity to connect to SQL Database](https://learn.microsoft.com/azure/app-service/tutorial-connect-msi-sql-database)

**⚠️ ACTION REQUIRED**:

- Create `specs/011-entra-id-auth/spec.md` *(renumbered)*
- Bring the existing Entra administrator into Terraform: it was set by hand in Azure on 2026-12-27, and `modules/sql-database` currently ignores that setting so that applies do not remove it (PR #17)
- Document phased migration approach (avoid breaking existing deployments)
- Test Managed Identity connection string in local development (Azure CLI auth)
- Update CI/CD workflows (drift.yml, infra.yml) to remove `SQL_ADMIN_PASSWORD` secret

---

#### 2. Key Vault Integration for Secrets Management

**Effort**: 1-2 days | **Priority**: MEDIUM | **Spec**: ⚠️ NOT YET DOCUMENTED

**Problem Solved**: Current secrets management uses:

- GitHub Secrets for CI/CD (`JWT_SECRET_KEY`, `SQL_ADMIN_PASSWORD`)
- App Service Application Settings for runtime config

**Better approach**: Azure Key Vault with App Service Managed Identity

```hcl
resource "azurerm_key_vault" "main" {
  name                = "${var.prefix}-kv"
  location            = var.location
  resource_group_name = var.resource_group_name
  tenant_id           = var.tenant_id
  sku_name            = "standard"

  # App Service identity can read secrets
  access_policy {
    tenant_id = var.tenant_id
    object_id = azurerm_user_assigned_identity.app_service.principal_id
    secret_permissions = ["Get", "List"]
  }
}

# Store JWT signing key in Key Vault
resource "azurerm_key_vault_secret" "jwt_key" {
  name         = "JwtSecretKey"
  value        = var.jwt_secret_key  # Initial provisioning only
  key_vault_id = azurerm_key_vault.main.id
}

# App Service references Key Vault secret (not inline value)
resource "azurerm_linux_web_app" "main" {
  app_settings = {
    "JWT_SECRET_KEY" = "@Microsoft.KeyVault(SecretUri=${azurerm_key_vault_secret.jwt_key.id})"
  }
}
```

**Benefits**:

- ✅ Centralized secret rotation (change in Key Vault, auto-sync to App Service)
- ✅ Secret versioning and audit trail
- ✅ Secrets never appear in Terraform state (only references)

**⚠️ ACTION REQUIRED**:

- Create `specs/012-key-vault-integration/spec.md` *(renumbered)*
- Plan migration for existing secrets (`JWT_SECRET_KEY`, future API keys)

---

#### 3. Framework Major-Version Migrations (.NET 8→10, Angular 19→22)

**Effort**: TBD (set by `/speckit-plan`) | **Priority**: HIGH, active feature | **Spec**: ✅ [013/spec.md](013-framework-upgrades/spec.md) ([trial findings](013-framework-upgrades/trial-findings.md))

**Discovered**: Dependency audit during `/speckit-analyze` on `006-productidea-composition`, 2026-10-18.

**Problem**: Both stacks are two major versions behind current:

- **.NET 8 → 10**: `Microsoft.EntityFrameworkCore*`, `Microsoft.AspNetCore.Authentication.JwtBearer`, `Microsoft.AspNetCore.OpenApi` all pinned at `8.0.0` (latest: `10.0.13`); `Swashbuckle.AspNetCore` 6.5.0 → 10.3.0; `Scalar.AspNetCore` 1.2.42 → 2.18.0
- **Angular 19 → 22**: all `@angular/*` packages at `19.2.x`. The target is 22 because support for 21 ends in June 2027; `typescript` 5.7.3 → 7.0.2; `@angular/cdk`/`@angular/material` similarly behind
- Several **High-severity transitive CVEs** only fully close with the major bump — notably `@angular/core`/`@angular/compiler` ≤19.2.25 (XSS/sanitization-bypass, 5 advisories) and the JwtBearer 8.0.0 dependency chain (`Microsoft.Data.SqlClient`, `System.Text.Json`, `Microsoft.Extensions.Caching.Memory`, `System.Formats.Asn1`)

**Why not a quick patch**: Both are breaking, multi-major jumps requiring full regression validation (constitution zero-warning/zero-regression gates) — not safe to bundle into an unrelated feature's merge.

**⚠️ ACTION REQUIRED**:

- Run `/speckit-plan` on `013-framework-upgrades`
- Sequencing is decided: 013 comes before `008`, because support for Angular 19 ended in May 2026 and for .NET 8 in November 2026
- Low-risk interim CVE patches (direct package pins, non-major) tracked separately — see immediate action items below

---

#### 4. Health Check Endpoint Redesign (API + Web App)

**Effort**: ~1 day | **Priority**: MEDIUM | **Spec**: ⚠️ NOT YET DOCUMENTED

**Discovered**: `/speckit-analyze` review of the current `/health` endpoint, 2026-10-18.

**Problem**: The current `/health` endpoint (`src/Innoventity.API/Features/Health/HealthCheck.cs`) is a single hand-rolled check combining DB connectivity + JWT config validation into one liveness/readiness-conflated response. Gaps against Azure/Microsoft best practice:

- No liveness/readiness separation — Azure's platform health-check probe (which drives auto-heal and multi-instance load-balancer routing) should hit a fast, dependency-free liveness check, not one that also queries SQL. A transient DB blip today would cause a healthy process to be restarted.
- Not using the standard `Microsoft.Extensions.Diagnostics.HealthChecks` framework (hand-written `Dictionary<string,string>` + manual try/catch instead of `AddHealthChecks()`/`AddDbContextCheck<T>()`).
- `infrastructure/modules/app-service/main.tf`'s `site_config` does not set `health_check_path` — Azure App Service has no platform-level awareness of the app's health at all today; only the post-deploy Pester poll (`infrastructure/tests/pester/HealthCheck.Tests.ps1`) checks it, and only once, right after deploy.
- The endpoint's JSON response can indicate *which* specific check failed (e.g. `"jwt_config": "Unhealthy"`) to any unauthenticated caller — minor config-fingerprinting exposure on a probe endpoint that's necessarily public.
- The Angular Static Web App (frontend) has no health/availability signal at all — nothing detects a bad SPA deploy (e.g. a 404/500 on the root) without a human checking.

**Target design**:

- Split into `/health/live` (process up, no dependencies, tagged `live`) and `/health/ready` (DB + JWT config, tagged `ready`), both via `Microsoft.Extensions.Diagnostics.HealthChecks` + `AspNetCore.HealthChecks.SqlServer`.
- Terraform: set `site_config.health_check_path = "/health/live"` on the App Service so Azure's own platform probe drives auto-heal/instance rotation from the lightweight check.
- Pester: split `HealthCheck.Tests.ps1` into two `Describe` blocks — `/health/live` for the fast post-deploy smoke check, `/health/ready` as the deeper gate before slot-swap traffic cutover.
- Response writer for `/health/ready` returns check *names* only (no exception detail) to unauthenticated callers; full detail logged server-side only.
- Add an Application Insights availability (ping) test against both `/health/live` and the SWA root URL, ~5 minute cadence, to catch deploy regressions between CI runs — this is the standard pattern for a statically-hosted SPA with no server process to probe directly.

**Breaking Changes**: Minimal — `/health` (current combined endpoint) would be replaced by `/health/live` + `/health/ready`; any external monitoring pointed at the old path needs updating alongside the Terraform/Pester changes in the same PR.

**⚠️ ACTION REQUIRED**:

- Create `specs/014-health-check-redesign/spec.md` *(renumbered)* once prioritized
- Decide whether this ships standalone or bundled with the next infra-touching feature (it's small enough to not need its own dedicated phase slot)

---

#### 5. Stop Returning Activation Tokens

**Effort**: TBD | **Priority**: HIGH (Security; required before real users sign up) | **Spec**: ⚠️ NOT YET DOCUMENTED

**Discovered**: While recreating the nightly test account, 2027-01-01.

**Problem**: `POST /auth/register` returns the activation token in its response, including on the live API. Anyone can activate an account for an email address they do not own. The code has a TODO to send the token by email instead, but no email service exists yet.

**⚠️ ACTION REQUIRED**:

- Create a specification once prioritized; it depends on choosing an email service
- Plan another way to activate the E2E nightly test account, which relies on the returned token

---

### Phase 2.5 Specifications Summary

| Feature | Spec Needed | Plan Needed | Priority | Effort | Security Impact |
|---------|-------------|-------------|----------|--------|-----------------|
| **Entra ID Auth for SQL** | ⚠️ YES | ⚠️ YES | HIGH | 2-3 days | 🔐 CRITICAL (eliminates password risk) |
| **Key Vault Integration** | ⚠️ YES | ⚠️ YES | MEDIUM | 1-2 days | 🔒 HIGH (secret rotation, audit) |
| **Framework Upgrades (.NET 10 / Angular 22)** | ✅ Done ([013](013-framework-upgrades/spec.md)) | ⚠️ YES | HIGH (active) | TBD | 🔴 HIGH (closes several High-severity CVEs only fixable via major bump) |
| **Health Check Redesign (API + Web App)** | ⚠️ YES | ⚠️ YES | MEDIUM | ~1 day | 🟡 MEDIUM (liveness/readiness separation prevents false-positive auto-heal restarts) |
| **Stop Returning Activation Tokens** | ⚠️ YES | ⚠️ YES | HIGH | TBD | 🔴 HIGH (accounts can be activated without owning the email address) |

**Total Effort Estimate**: 3-5 days (Entra ID + Key Vault) + ~1 day (health checks) + TBD (framework upgrades and activation emails, pending their own plans)

**Constitutional Alignment**: Principle 2 ("Security baked in, not bolted on") — this phase ensures production-grade security posture before scaling beyond pilot users.

---

## Phase 3 (Vision) - Virtual Incubator & Business Planning

**Estimated Duration**: 4-6 weeks (Jun-Jul 2026)
**Status**: 💡 CONCEPT (Phase 2 must complete first)
**Constitutional Goal**: Full platform vision delivery

### Features to Specify (Later)

#### 1. BusinessPlan Aggregate

**Gap Analysis Reference**: [§2.2 Legacy Business Valuation Integration](../.specify/analysis/innovation-bid-domain-gap-analysis.md#22-legacy-business-valuation-integration)

**Key Sub-Features**:

- ManagementTeam (factory methods prevent orphaned entities)
- Financial Projections (auto-generated from accepted bids)
- Competitive Analysis
- Ownership Structure
- NPV Calculation Service

**Spec Status**: Partially documented in [002-domain-enhancements/spec.md §US7](002-domain-enhancements/spec.md#user-story-7---businessplan-aggregate-protection-priority-p3---phase-2)

---

#### 2. Collaboration Workspace

**Features**:

- Document management (upload, share, version control)
- Task assignment and tracking
- Milestone definition and progress
- Team communications

**Spec Status**: ⚠️ NOT YET DOCUMENTED

---

## Gap Analysis Traceability Matrix

All Phase 1-2 items mapped back to gap analysis sections:

| Gap Analysis Section | Feature Name | Spec Location | Phase | Status |
|---------------------|--------------|---------------|-------|--------|
| [§1.1 ProductIdea Aggregate](../.specify/analysis/innovation-bid-domain-gap-analysis.md#11-legacy-productidea---rich-aggregate-structure) | ProductIdea Composition | [006/spec.md](006-productidea-composition/spec.md) | Phase 1e | ✅ COMPLETE (merged 2026-10-18) |
| [§1.2 Rich Domain Behavior](../.specify/analysis/innovation-bid-domain-gap-analysis.md#12-legacy-productidea---rich-domain-behavior) | Domain Validation Methods | [006/spec.md](006-productidea-composition/spec.md) | Phase 1e | ✅ COMPLETE (merged 2026-10-18) |
| [§1.4.1 CollaborationRequirement](../.specify/analysis/innovation-bid-domain-gap-analysis.md#missing-concept-1-collaborationrequirement) | Declare Partner Needs | [006/spec.md](006-productidea-composition/spec.md) | Phase 1e | ✅ COMPLETE (006 — section created; legacy extra fields deferred) |
| [§1.4.2 Submission Workflow](../.specify/analysis/innovation-bid-domain-gap-analysis.md#missing-concept-2-submission-workflow-state-machine) | IsReadyForSubmission() | [006/spec.md](006-productidea-composition/spec.md) | Phase 1e | 🏃 PARTIAL (006 delivers IsReadyForSubmission, merged; Submit() state machine deferred to a later feature) |
| [§1.4.3 Industry Hierarchy](../.specify/analysis/innovation-bid-domain-gap-analysis.md#missing-concept-3-industry-hierarchy-subsector-targeting) | 4-Level Taxonomy | [007/spec.md](007-industry-taxonomy/spec.md) | Phase 2a | ✅ COMPLETE (merged 2026-12-31) |
| [§1.4.4 Partner Selection State](../.specify/analysis/innovation-bid-domain-gap-analysis.md#missing-concept-4-partner-selection-state-machine) | Selection Workflow | [004/spec.md](004-partner-selection/spec.md) | Phase 1c | ✅ COMPLETE |
| [§2.1 FormalResponse Hierarchy](../.specify/analysis/innovation-bid-domain-gap-analysis.md#21-legacy-formalresponse---polymorphic-hierarchy) | Polymorphic Bids | [005/spec.md](005-formalresponse-hierarchy/spec.md) | Phase 1d | ✅ COMPLETE (merged 2026-07-18) |
| [§2.2 Business Valuation](../.specify/analysis/innovation-bid-domain-gap-analysis.md#22-legacy-business-valuation-integration) | IProjectValuationService | [002/spec.md §US8](002-domain-enhancements/spec.md#user-story-8---project-valuation-domain-service-priority-p3---phase-2) | Phase 3 | ✅ SPEC READY |
| [§2.4 Financial Projections](../.specify/analysis/innovation-bid-domain-gap-analysis.md#24-critical-gap---financial-projection-structure-loss) | Yearly Projection Dictionaries | [005/spec.md](005-formalresponse-hierarchy/spec.md) | Phase 1d | ✅ COMPLETE (merged 2026-07-18) |
| [§2.6 Selection Workflow](../.specify/analysis/innovation-bid-domain-gap-analysis.md#26-partnership-selection-workflow-comparison) | SelectPartners Command | [004/spec.md](004-partner-selection/spec.md) | Phase 1c | ✅ COMPLETE |
| [§3.1 IdeaCommunication](../.specify/analysis/innovation-bid-domain-gap-analysis.md#31-ideacommunication---actor-messaging-system) | Private Messaging | ⚠️ NEEDS SPEC | Phase 2 | ❌ NOT SPEC'D |
| [§3.2 RegisteredInterest](../.specify/analysis/innovation-bid-domain-gap-analysis.md#32-registeredinterest---engagement-tracking) | Bookmarking System | ⚠️ NEEDS SPEC | Phase 2 | ❌ NOT SPEC'D |
| [§3.3 Comment System](../.specify/analysis/innovation-bid-domain-gap-analysis.md#33-comment-system---public-discussion) | Public Discussion | ⚠️ NEEDS SPEC | Phase 2 | ❌ NOT SPEC'D |

**Completion Status**: 10/13 items have specifications (77%) — 9 implemented and merged (004, 005, 006, 007), 1 spec-ready for Phase 3, 3 not yet spec'd

---

## Immediate Action Items (Current)

### Phase 1e — 006-productidea-composition (✅ COMPLETE, merged 2026-10-18)

Merged to `Main` via PR #13. All 42 tasks done; 278 backend + 87 client tests passing; mutation score 77.5%. The `006-productidea-composition` branch has been deleted (fully merged, squash-merge commit `d2609d8`).

### Phase 2a — 007-industry-taxonomy (✅ COMPLETE, merged 2026-12-31)

Merged to `Main` via PR #16 and live since 2027-01-01. 63 of 64 tasks are done and T064 (the SC-001 timed test) was waived; 434 backend and 174 client tests passing.

Follow-up:

- Scheduled for the next phase, after 013 (see [Phase 2 preparation](#phase-2-preparation-after-013)): raise the older bid files that score below 80%: `SubmitSalesMarketingResponse` (67.4%), `SubmitResearchDevelopmentResponse` (70.4%), `SubmitInvestorResponse` (73.2%) and `GetBids` (74.1%). In the three `Submit` files, no test checks that one partner's bid does not block another's

Pipeline repairs made alongside it (PRs #16-#18):

- The E2E nightly passes again (3 of 3 on 2027-01-01). Its traces are off, because they contained the test account's password
- The staging slot has its database connection, and Deploy checks the health of the slot it deployed to before the swap
- Nightly Quality Gates and Drift Detection are enabled again; Drift Detection found no drift on 2027-01-01
- Nightly mutation testing is split across four parallel jobs, and the 71% threshold applies to their combined score
- Frontend pipelines run on Node 22, and Stryker.NET is pinned to 5.1.0 (5.2.0 and 5.3.0 drop every mutant in `ListInnovations.cs`)

### Phase 2.5 item 3 — 013-framework-upgrades (🏃 ACTIVE)

The spec is written and the upgrades have been tried in throwaway copies. Next: `/speckit-plan`.

### Phase 2 preparation (after 013)

Start with the bid tests, before `008`:

- Cover the duplicate-bid rule in `SubmitInvestorResponse`, `SubmitResearchDevelopmentResponse` and `SubmitSalesMarketingResponse`: one partner's bid must not block another's, and a second bid from the same partner must be rejected
- Cover their length limits and missing-year messages
- Target: each of the three files and `GetBids` scores at least 80% in the mutation run

Create missing specs/plans for:

- `specs/008-private-messaging/`
- `specs/009-interest-tracking/`
- `specs/010-public-comments/`

### Dependency audit follow-up (2026-10-18)

A `/speckit-analyze` dependency audit on `006-productidea-composition` found both stacks two major versions behind (.NET 8 vs. latest 10; Angular 19 vs. latest 21), with several High-severity transitive CVEs only fully resolved by the major bump. Tracked as Phase 2.5 item 3 above ([013](013-framework-upgrades/spec.md), now targeting Angular 22). Low-risk, non-breaking CVE patches (direct package version pins, no major bump) are being applied ad hoc outside a dedicated feature branch — see git history around 2026-10-18 for specifics.

---

## Review Cadence

**Pre-Phase Planning Review** (before each phase):

1. Review this ROADMAP.md for phase scope
2. Verify all gap analysis recommendations captured
3. Ensure specifications exist for all features
4. Update traceability matrix

**Post-Phase Retrospective**:

1. Mark completed items ✅
2. Update constitutional compliance score
3. Adjust future phase estimates based on learnings
4. Identify new gaps discovered during implementation

---

## Success Criteria

**Phase 0.6 Success**:

- ✅ 67/67 tests passing
- ✅ Bid CRUD operations functional
- ✅ Roadmap captures all deferred work

**Phase 1 Success**:

- ✅ ProductIdea composition refactored (006 merged 2026-10-18: 42/42 tasks, mutation 77.5%)
- ✅ FormalResponse hierarchy implemented (005 merged 2026-07-18: 49/49 tasks, 195 tests, mutation 74.95%)
- ✅ Constitutional score: 99/100 (achieved with 006's merge)

**Phase 1c Success**:

- ✅ `POST /innovations/{id}/select-partners` implemented with full validation pipeline and atomic mutation
- ✅ 14 integration tests covering all 8 spec scenarios + full error contract (401/403/404/409/422)
- ✅ NFR-003 audit trail complete: `SelectedByActorId` + `PartnerSelectionCompletedOn` + immutable Accepted bid states
- ✅ Stryker mutation testing configured with constitution-compliant thresholds (break: 60, low: 70, high: 80)

**Phase 2 Success**:

- ✅ Industry hierarchy supports fine-grained discovery (007 merged 2026-12-31)
- 📋 Private messaging enables pre-bid engagement
- 📋 Interest tracking provides analytics
- 📋 Constitutional score: 100/100

**Phase 3 Success**:

- ✅ Virtual incubator operational
- ✅ BusinessPlan aggregate enforces invariants
- ✅ NPV calculation service functional
- ✅ Full legacy feature parity achieved

---

## References

- **Constitution**: [.specify/memory/constitution.md](../.specify/memory/constitution.md)
- **Gap Analysis**: [.specify/analysis/innovation-bid-domain-gap-analysis.md](../.specify/analysis/innovation-bid-domain-gap-analysis.md)
- **Legacy DDD Analysis**: [.specify/analysis/ddd-architectural-analysis.md](../.specify/analysis/ddd-architectural-analysis.md)
- **Legacy Domain Analysis**: [.specify/analysis/legacy-domain-analysis.md](../.specify/analysis/legacy-domain-analysis.md)

---

**Last Updated**: January 1, 2027
**Next Review**: When `013-framework-upgrades` is complete, before the bid tests and `008-private-messaging`
