# Data Model: Supported Platform Upgrade

**Feature**: [spec.md](./spec.md) | **Date**: 2027-01-01

**No stored data changes** (FR-007). No entity, table, column or migration is added, changed or removed. The database keeps its 14 migrations.

The three entities in the spec are records kept in the feature's documents, not in the database.

## Platform component

Kept in `upgrade-record.md`. Checked against SC-001 on each release day.

| Field | Rule |
|---|---|
| `Name` | Required, unique |
| `CurrentVersion`, `TargetVersion` | Required |
| `SupportEnds` | Required for anything that runs in production; at least 12 months after `ReleasedOn` |
| `ReleasedOn` | Empty until production passes its checks |

## Upgrade step

Kept in `release-log.md`, one section per step.

| Field | Rule |
|---|---|
| `Order` | 0 to 5; a step is not released until the one before it is `Verified` (FR-010) |
| `State` | See below |
| `PreviousRunId` | Required before release for steps 2 to 4: the GitHub run that holds the version to return to |
| `PreviousBuildExpires` | Must be at least 30 days after release |
| `PreviousStack` | Required for steps 2 and 3, for example `DOTNETCORE\|8.0` |
| `RollbackRehearsedOn` | Required before release (FR-013) |
| `ApprovedBy` | Required for live hosting changes and production releases |

```text
Planned → OnStaging → AwaitingApproval → Live → Verified
              │               │            │
              └──── Failed ───┴────────────┴──→ RolledBack → Planned
```

- `OnStaging → AwaitingApproval` needs the pipeline's own checks to pass.
- `AwaitingApproval → Live` happens only when the maintainer approves, after every staging check has passed. Time alone never causes it (FR-024).
- `Live → Verified` needs every production check to pass. The 14-day watch runs on after `Verified` and does not hold up the next step.
- Step 1 has no slot and goes straight from a reviewed plan to `Live`. Step 4 uses the preview site in place of staging.

## Upgrade record entry

Kept in `upgrade-record.md`; starts from the table in [research.md](./research.md#r12-packages).

| Field | Rule |
|---|---|
| `Item` | Required. Every direct package, command-line tool, pipeline tool and hosting tool appears once (SC-008) |
| `OldVersion`, `NewVersion` | Required; "none" when added or removed |
| `Decision` | `Upgrade`, `Keep`, `Replace` or `Remove` |
| `Reason` | Required. For `Keep` and `Remove`, also say what would change the decision |

## Vulnerability exception

Kept in `upgrade-record.md`. Only for FR-002.

| Field | Rule |
|---|---|
| `Advisory`, `Package`, `Severity` | Required |
| `Basis` | `AlsoInLiveVersion` or `NotExploitable`, with an explanation |
| `ApprovedBy`, `ApprovedOn` | Required before release |
| `ReviewBy` | No more than 30 days after `ApprovedOn` |
