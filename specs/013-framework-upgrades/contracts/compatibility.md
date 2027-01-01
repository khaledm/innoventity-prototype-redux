# Contract: What Must Not Change

Covers FR-004 to FR-007, FR-011, FR-021 and FR-022.

## API

Compared with the live version, captured in step 0.

| Item | Rule | Check |
|---|---|---|
| Paths, methods, parameters | Identical | Comparison of the API descriptions |
| Request and response fields, types, required or optional, enum values | Identical | Comparison, and 434 tests |
| Status codes and error bodies, including validation keys | Identical | 434 tests |
| Who can call what | Identical | 434 tests, and human review of the sign-in changes |
| Summaries and descriptions | May differ | Reviewed |
| Duplicate-bid rule | One partner's bid does not block another's; a second bid from the same partner is refused | By hand on a local copy, because tests for it come with `008` |

## Sessions and data

- An access token and a refresh token issued by the old version work on the new one, and the other way round after a rollback. The signing key, issuer and audience do not change.
- An account created on the old version signs in on the new one with the same password.
- No migration is added. `dotnet ef migrations has-pending-model-changes` reports none.
- The previous API works with the database as the upgraded API leaves it. Rollback depends on this.

## Mixed versions

| Website | API | When |
|---|---|---|
| Angular 19 | .NET 8 build on .NET 10 | After step 2 |
| Angular 19 | .NET 10 | After step 3 |
| Angular 22 | .NET 10 | After step 4 |
| Angular 22 | .NET 8 build on .NET 10 | If step 3 is rolled back after step 4 |

Each pair must complete every journey.

## Automated checks

- The counts do not fall: 434 API tests, 174 website tests, 3 live journeys.
- No test is deleted, skipped or weakened. Changing how tests start, such as registering the test database, is allowed.
- Stryker mutates the same files as [the baseline run](https://github.com/khaledm/innoventity-prototype-redux/actions/runs/53170766635). A file with fewer mutants needs an explanation; a file with none fails the check.
- Changed files score at least 80%, except the four named in the spec. Those four must not score lower than today.
