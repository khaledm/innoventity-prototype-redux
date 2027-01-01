# Feature Specification: Supported Platform Upgrade

**Feature Branch**: `013-framework-upgrades`

**Created**: 2027-01-01

**Status**: Draft

**Input**: User description: "see the upgrade plan suggested. take into consideration that local NVM has already got node v24.x. Also take into consideration the packages and tools that need upgrading. Notice that new dotnetup tool is present locally however it may not be properly set up."

## Context

The website and the API both run on platform versions that their vendors no longer support: support for the website's framework ended in May 2026, and support for the API's ended in November 2026. Newly found security problems in them will not be fixed. Some known vulnerabilities in the packages we ship can only be closed by moving to a newer major version.

This feature moves the platform to supported versions. It adds no product features. If it goes well, people using Innoventity notice nothing.

The evidence behind this specification, including trial upgrades of both stacks, is in [trial-findings.md](trial-findings.md).

## Clarifications

### Session 2027-01-01

- Q: Should this upgrade include writing the missing tests for the four bid files that score below 80% in mutation testing? → A: No. They are exempt from SC-009's 80% threshold by name, and their tests are written as part of feature `008`.
- Q: After one upgrade step goes live, how long must it run without problems before the next step can be released? → A: There is no set wait. The next step can be released as soon as the previous one passes its production checks.
- Q: If a shipped package has a known high or critical vulnerability on release day and no fixed version exists, can that step still be released? → A: Yes, if the vulnerability also affects the version already live or cannot be exploited in how the package is used. The maintainer approves it in writing, with a review date within 30 days.
- Q: How should we check that the upgraded API isn't slower than today's? → A: No test before release. Response times are watched in production for 14 days, and the API is rolled back if they rise.
- Q: Which browsers must the upgraded website be checked in before it goes live? → A: Current Chrome, Firefox and Safari on desktop, plus Safari on iPhone and Chrome on Android. What the test tool can emulate is automated, and the rest is reviewed by hand.
- Q: What should SC-010 measure, given that real traffic is mostly automatic keep-alive requests? → A: A fixed set of timed read requests, sent to production in the same way before and after the API upgrade.
- Q: How should production releases start? → A: Only when the maintainer explicitly approves them. The automatic release after a 24-hour wait is removed.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - The API runs on a supported platform (Priority: P1)

Idea generators and partners keep registering, signing in, submitting innovations and finding matches exactly as they do today, while the service behind those actions moves to a version that receives security fixes.

**Why this priority**: The API holds accounts, credentials and all innovation data, so an unpatched vulnerability there does the most harm.

**Independent Test**: Release only the API upgrade while the website stays as it is, then run every existing API check and the live end-to-end journeys.

**Acceptance Scenarios**:

1. **Given** the upgraded API and the current website, **When** a user registers, activates their account, signs in, submits an innovation and opens it, **Then** every step gives the same result as before the upgrade.
2. **Given** an existing account and existing innovations, **When** the upgraded API goes live, **Then** the user can sign in with their existing password and sees all of their data unchanged.
3. **Given** a client that relies on today's API, **When** it calls any existing endpoint, **Then** the response has the same structure, status code and access rules as before.
4. **Given** the upgraded API, **When** its shipped packages are checked against public vulnerability databases, **Then** no high or critical vulnerability is reported, other than exceptions approved under FR-002.

---

### User Story 2 - The website runs on a supported platform (Priority: P1)

Visitors use the same pages, forms and navigation, now built on a supported version that no longer carries the known vulnerabilities of the old one.

**Why this priority**: The website's framework has been out of support the longest, and its known vulnerabilities include ways to inject content into pages. It can be released separately from the API.

**Independent Test**: Publish the upgraded website to a preview address that uses the existing API, run every client check, and compare each page with the current site.

**Acceptance Scenarios**:

1. **Given** the upgraded website on a preview address, **When** a reviewer compares each page with the live site at phone and desktop widths, in every browser listed in FR-008, **Then** layout, text and behaviour match, or each difference has been reviewed and accepted.
2. **Given** the upgraded website, **When** each partner type signs in and uses the industry picker, discovery filters and affiliations page, **Then** each works as it does today.
3. **Given** the upgraded website, **When** its shipped packages are checked against public vulnerability databases, **Then** no high or critical vulnerability is reported, other than exceptions approved under FR-002.

---

### User Story 3 - Each upgrade can be released and undone safely (Priority: P1)

The maintainer releases the upgrade in small steps, checks each one before users see it, and can return to the previous version quickly if something is wrong.

**Why this priority**: The upgrade changes what the live service runs on. The previous release showed that a wrongly configured staging environment can come close to breaking production.

**Independent Test**: Release one step to staging, confirm the checks block a deliberately broken version, then release and roll back a working one.

**Acceptance Scenarios**:

1. **Given** a step has been released to staging, **When** its health or journey checks fail, **Then** it does not reach production.
2. **Given** a step is live and a fault is found, **When** the maintainer decides to roll back, **Then** the previous version serves users again within 30 minutes and no data is lost.
3. **Given** the website and the API go live at different times, **When** one is upgraded and the other is not, **Then** users can still complete every journey.
4. **Given** a proposed hosting change, **When** it is previewed, **Then** it deletes or recreates no live resource, and any other change is reviewed before it is applied.

---

### User Story 4 - Every developer environment uses the same tools (Priority: P2)

A developer opens the project on any computer, in any terminal or editor, and gets the tool versions that the automated pipelines use, without guessing.

**Why this priority**: The maintainer's computer currently picks a different toolchain depending on how the terminal was opened, and nothing in the project says which is right. That makes failures hard to reproduce, but it does not affect users directly.

**Independent Test**: Follow the written setup on a computer with several tool versions installed, then build and test from a customised terminal, a plain terminal and an editor.

**Acceptance Scenarios**:

1. **Given** a computer with several versions of a tool installed, **When** the developer builds the project from any terminal or editor, **Then** the version the project asks for is used.
2. **Given** the required version is missing, **When** the developer tries to build, **Then** the message names the version that is needed.
3. **Given** the written setup instructions, **When** a developer follows them from a fresh checkout, **Then** both the API and the website build and pass their tests.
4. **Given** other projects on the same computer, **When** this project's setup is followed, **Then** those projects can still use the versions they need.

---

### User Story 5 - Every package and tool is accounted for (Priority: P3)

The maintainer can see, in one list, every package and tool the project uses, which version it moved to, and why anything was left behind.

**Why this priority**: It prevents partial upgrades and repeated investigation, but it delivers its value after the supported platform is in place.

**Independent Test**: Compare the list with what the project actually uses and confirm that nothing is missing.

**Acceptance Scenarios**:

1. **Given** the finished upgrade, **When** the list is compared with the project's packages, command-line tools, pipeline tools and hosting tools, **Then** each one appears with its old version, its new version and the decision taken.
2. **Given** an item was not upgraded or was removed, **When** the maintainer reads its entry, **Then** the reason is stated, along with what would change the decision.
3. **Given** a quality tool is upgraded, **When** it runs, **Then** it still checks every part of the code it checked before.

---

### Edge Cases

- **New version arrives before its platform**: a build that needs the new platform is released to an environment that still has the old one. The release must stop before production.
- **Staging and production trade places**: releasing swaps the two environments. Platform settings must be right in both before and after the swap, and after a rollback.
- **User is signed in during a release**: their session must stay valid, or expire as it normally would, without errors or lost work.
- **A release is waiting for approval**: it must never go live by itself, and it must not hold up or undo a rollback.
- **A package has no compatible version**: it is replaced, removed or kept with a recorded reason. It must not be forced into place silently.
- **A newer tool version checks less**: a tool can report success while skipping code. The results must be compared with the previous version's before it is adopted.
- **A vulnerability is published just before a release**: if a fixed version exists, it is used. If not, the step waits unless the maintainer approves an exception under FR-002.
- **An urgent fix is needed part-way through**: each step leaves the main branch releasable, so a fix can go out at any point.
- **The tool manager changes what a terminal uses**: two copies of a toolchain exist on one computer and only some terminals use the managed copy. The project must build the same way with either.

## Requirements *(mandatory)*

### Functional Requirements

**Supported platform**

- **FR-001**: Every platform component that runs in production MUST be a version its vendor supports, with at least 12 months of support left on the day it is released.
- **FR-002**: The packages shipped with the API and the website MUST have no known high or critical vulnerability at release. The only exception is a vulnerability with no fixed version available that also affects the version already live, or that cannot be exploited in how the package is used. The maintainer MUST approve each exception in writing before release, with the reason and a review date no more than 30 days away.
- **FR-003**: Known high or critical vulnerabilities in development-only packages MUST each be fixed or recorded with the reason they are accepted.

**No change for users**

- **FR-004**: All existing user journeys MUST give the same results as before the upgrade.
- **FR-005**: Every existing API endpoint MUST keep its address, request and response structure, status codes and access rules.
- **FR-006**: Existing accounts, passwords, sessions and stored data MUST keep working without users taking any action.
- **FR-007**: The upgrade MUST NOT need a change to the structure of stored data. If one proves unavoidable, it MUST be approved separately before work continues.
- **FR-008**: Visible differences on the website MUST be reviewed and accepted by the maintainer before release. The website MUST be checked in current versions of Chrome, Firefox and Safari on desktop, Safari on iPhone and Chrome on Android. Checks MUST be automated where the test tool can emulate the browser, and done by hand otherwise.

**Safe release**

- **FR-009**: The upgrade MUST be delivered as separate steps, at least hosting tools, hosting platform, API and website, and each MUST be releasable and reversible on its own.
- **FR-010**: Each step MUST be checked in the environment it was released to before users are moved onto it. The next step MUST NOT be released until the previous one has passed its checks in production; no further waiting time is required between steps.
- **FR-011**: The upgraded website MUST work with the current API, and the current website MUST work with the upgraded API.
- **FR-012**: Previewed hosting changes MUST be reviewed before they are applied, and MUST NOT delete or recreate a live resource or remove settings that were made by hand on purpose.
- **FR-013**: A written rollback procedure MUST exist for each step before that step is released, and MUST NOT depend on the release approval.
- **FR-024**: A production release of the API or the website MUST go live only after the maintainer explicitly approves that release. No release may go live because time has passed. This MUST be in place before the first upgrade step is released.

**Consistent tools**

- **FR-014**: The project MUST state the tool versions it needs in a form that the tools themselves enforce wherever they support it.
- **FR-015**: Developer computers and automated pipelines MUST use the same major version of each tool.
- **FR-016**: The project MUST build and pass its tests whichever of a computer's installed toolchain copies the terminal or editor finds first.
- **FR-017**: Setup instructions MUST cover installing and selecting the required versions, checking which version is active, and correcting a partly configured tool manager.
- **FR-018**: Project setup MUST NOT remove or change tool versions that other projects on the computer rely on.

**Packages and quality tools**

- **FR-019**: Every direct package, command-line tool, pipeline tool and hosting tool MUST be listed with its old version, its new version, and the decision to upgrade, keep, replace or remove it.
- **FR-020**: Packages and tools that nothing uses MUST be removed.
- **FR-021**: All existing automated checks MUST keep running. None may be deleted, skipped or weakened to make the upgrade pass.
- **FR-022**: A new version of a quality tool MUST be adopted only after showing that it covers the same code as the version it replaces.
- **FR-023**: The README, contributor guidance and roadmap MUST describe the new versions and setup once each step is released.

### Key Entities

- **Platform component**: something the live service or its build depends on. It has a name, a current version, a target version and a support end date.
- **Upgrade step**: a part of the work that is released on its own. It has checks to pass, a rollback procedure and a place in the order.
- **Upgrade record entry**: one package or tool, with its old version, new version, decision and reason.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: 100% of the platform components in production are vendor-supported, with at least 12 months of support left on release day (today: the two main ones are out of support).
- **SC-002**: The shipped packages have zero known high or critical vulnerabilities, other than exceptions approved under FR-002 (today: 7 in the website and 1 in the API).
- **SC-003**: 100% of the existing automated checks pass after each step (today: 434 API tests, 174 website tests and 3 live journeys), with none removed or skipped.
- **SC-004**: Users report no new faults caused by the upgrade in the 14 days after each production release, and monitoring shows no rise in failed requests. These 14 days may overlap the release of later steps.
- **SC-005**: No production release needs planned downtime, and a rollback returns users to the previous version within 30 minutes of the decision.
- **SC-006**: The website's first visit downloads no more than 10% more data than before the upgrade.
- **SC-007**: A developer following the setup instructions from a fresh checkout has both parts built and tested within 30 minutes, and gets the same tool versions from every terminal and editor tried.
- **SC-008**: 100% of direct packages and tools appear in the upgrade record with a decision.
- **SC-009**: The code quality score for changed files stays at 80% or higher, and no file that was checked before the upgrade is left out afterwards. Four bid files that already score lower, named under Assumptions, are exempt from the 80% threshold but are still checked.
- **SC-010**: A fixed set of read requests is timed against production in the same way before the API upgrade goes live and on three days in the 14 days after. The time within which 95% of them complete, over the three days combined, stays under 200 ms or no more than 10% above its level before. If it goes over both limits, the API is rolled back. Real traffic is not used, because there is too little of it to compare.

## Assumptions

The versions themselves are the subject of this feature, so they are named here and nowhere else in this specification.

**Target versions** (support dates checked 2027-01-01)

| Component | Today | Target | Supported until |
|---|---|---|---|
| API platform | .NET 8 (ended 2026-11-10) | .NET 10 | 2028-11-14 |
| Website framework | Angular 19 (ended 2026-05-19) | Angular 22 | 2028-06-30 |
| Website build tool | Node 22 in pipelines, 20 on the maintainer's computer | Node 24 everywhere | 2028-04-30 |
| Hosting definition tool | Azure provider 3.x for Terraform | 4.x | Not checked |

- **.NET 10 rather than 11**: both are supported until the same date. .NET 10 has been tried with this project and is the smaller change.
- **Angular 22 rather than 21**: 21 is supported only until 2027-06-30, which would fail FR-001. This replaces the target of 21 in the roadmap.
- **Node 24**: 24.15.0 is already installed through NVM on the maintainer's computer, and it is the lowest 24.x version that Angular 22 accepts. It is installed but not active; 20.20.2 is.
- **dotnetup**: this tool is partly configured. Its copy of .NET is used only by terminals that load the maintainer's PowerShell profile, and other programs use the separate copy in Program Files. The project will work with both and will not require dotnetup. Changing the maintainer's computer is a documented step that the maintainer carries out or approves.
- **Package choices**: packages move to the newest version compatible with the targets when that is needed for support, security or compatibility. Other major upgrades are decided one by one in the upgrade record. Any package that handles passwords or sign-in needs human review before it changes.
- **Timing**: this work happens before feature `008`, while no other feature is in progress.
- **Files exempt from the 80% threshold in SC-009**: `GetBids` (74.1% today), `SubmitInvestorResponse` (73.2%), `SubmitResearchDevelopmentResponse` (70.4%) and `SubmitSalesMarketingResponse` (67.4%).
- **Existing safeguards stay**: the staging environment and the nightly checks remain in use. The 24-hour production wait is replaced by the maintainer's approval (FR-024).

**Out of scope**

- New product features, visual redesign, and rewriting working code only to use newer styles
- Key Vault, database sign-in changes, the health check redesign and the activation code problem, which the roadmap tracks separately
- Upgrading other projects on the maintainer's computer
- The missing bid tests for the four files exempted in SC-009, which are written as part of feature `008`
- Changing the database firewall for release pipelines. A release can fail at the migration step when GitHub runs it outside Azure; it is then re-run

**Dependencies**

- The uncommitted `007` documentation and mutation testing tool changes are merged first
- A current mutation score from the nightly quality run, to use as the baseline for SC-009
- Maintainer approval for each change to live hosting and each production release
