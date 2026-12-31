# Known Bugs

Confirmed bugs, with their causes and how they were fixed. When you fix one, update its status and add a "Fix" paragraph. Keep the entry, so the history is not lost.

| ID | Summary | Severity | Status |
| --- | --- | --- | --- |
| [KF-1](#kf-1-private-innovation-data-is-visible-to-other-accounts) | Drafts and owners' email addresses are visible to other accounts | High | Fixed 2026-12-28 |
| [KF-2](#kf-2-an-innovation-can-be-resubmitted-after-partners-are-selected) | An innovation can be resubmitted after partners are selected | Medium | Fixed 2026-12-28 |

Both were found while testing feature 007 and confirmed on 2026-12-28. Neither was caused by that feature. The IDs match the [007 test plan](../specs/007-industry-taxonomy/test-plan.md), where INN-9 and INN-10 cover KF-1, and SEL-5 covers KF-2. The descriptions below say how the code behaved before the fix.

## KF-1: Private innovation data is visible to other accounts

**Status**: fixed on 2026-12-28, on branch `007-industry-taxonomy`.

**What happened**: `GET /innovations/{id}` returned the full record to any signed-in account. This exposed two things:

- **Drafts**: every field of an unpublished innovation, including its technology description and IPR status.
- **The owner's email address**: in `owner.email`, for published innovations as well as drafts.

**What should happen** ([platform spec](../specs/001-platform-core/spec.md)):

- R3.1: drafts are visible only to their owner. The "Phase 0 Simplification" under that rule opens up published innovations only.
- R8.3: email addresses are not shared with other actors without consent.

**How likely it was**: a draft's ID is a random GUID and the innovation lists leave drafts out, so someone needed the draft's address to open it. An owner's email address was easy to get once they had published something, because the lists give the ID of every published innovation.

**Cause**: the handler in [GetInnovation.cs](../src/Innoventity.API/Features/Innovations/GetInnovation.cs) required sign-in but never checked who was asking. It had been this way since the endpoint was added (`aed7c15`, 2026-02-11).

**To reproduce**:

1. Sign in as an Idea Generator and create a draft.
2. Sign in as an Investor and call `GET /innovations/{id}` with the draft's ID.
3. Before the fix, the response was `200` with the whole draft and `owner.email`. It is now `404`.

**Fix**: the handler reads the caller's `actorId` claim. A draft the caller does not own returns `404`, so the reply does not confirm that the draft exists. `owner.email` is `null` unless the caller is the owner. A token without a valid `actorId` returns `401`, as it does on the endpoints that change innovations.

**API change**: `owner.email` in the [006 API contract](../specs/006-productidea-composition/contracts/innovations-api.md) can now be `null`. The project owner approved this and the authorization change on 2026-12-28, as `AGENTS.md` requires.

## KF-2: An innovation can be resubmitted after partners are selected

**Status**: fixed on 2026-12-28, on branch `007-industry-taxonomy`.

**What happened**: after choosing partners, the owner could call `PATCH /innovations/{id}/submit` again. It returned `200`, and then:

- The status went from `PartnersSelected` back to `Published`, and `SubmittedAt` was overwritten.
- The innovation was listed again and accepted new bids.
- The original choice was kept, and choosing again was refused with `403` "Selection Immutable". The new bids could therefore never be accepted.

No endpoint puts the status back, so records affected before the fix need repairing by hand.

**What should happen**: R5.3 in the [platform spec](../specs/001-platform-core/spec.md) makes a selection final, with a status that shows partners have been selected. The call should return `409` and change nothing.

**How likely it was**: only the owner could do it, and only by calling the API directly. The client shows the Submit button on drafts only.

**Cause**: [SubmitInnovation.cs](../src/Innoventity.API/Features/Innovations/SubmitInnovation.cs) refused an innovation only if its status was `Published`. That was enough when the check was written (`6bf387f`, 2026-02-17). It stopped being enough when partner selection added a way to reach `PartnersSelected` (`558694c`, 2026-06-07).

**To reproduce**:

1. Publish an innovation, collect Manufacturing, Sales & Marketing and R&D bids, and select partners.
2. As the owner, call `PATCH /innovations/{id}/submit`.
3. Before the fix, the response was `200` with status `Published`. It is now `409`.

**Fix**: any status other than `Draft` is refused with `409`, as in `UpdateInnovation.cs`. After partner selection, the message says that partners have already been selected.

**Finding affected records**: a published innovation should never have a selection date. This query lists any that do:

```sql
SELECT Id, OwnerId, SubmittedAt, PartnerSelectionCompletedOn
FROM Innovations
WHERE Status = 'Published'
  AND PartnerSelectionCompletedOn IS NOT NULL;
```

To repair one, set `Status` to `'PartnersSelected'` and decide what to tell anyone who bid after it reopened. The original `SubmittedAt` cannot be recovered from this table.

## Regression tests

These tests guard the fixes. Both bugs were put back to check that the tests fail without them.

- **KF-1**, in [GetInnovationTests.cs](../tests/Innoventity.API.Tests/Integration/Features/Innovations/GetInnovationTests.cs): another account gets the same reply for a draft as for an ID that does not exist, and `null` for `owner.email` on published and partner-selected innovations. The owner still gets both. [InvalidActorClaimTests.cs](../tests/Innoventity.API.Tests/Integration/Features/Innovations/InvalidActorClaimTests.cs) covers tokens without a valid `actorId`.
- **KF-2**, in [SubmitInnovationTests.cs](../tests/Innoventity.API.Tests/Integration/Features/Innovations/SubmitInnovationTests.cs): submitting a published or partner-selected innovation returns `409` and changes nothing. In [SelectPartnersTests.cs](../tests/Innoventity.API.Tests/Integration/Features/Bids/SelectPartnersTests.cs): after partners are selected through the API, submitting again does not put the innovation back in the list.

The KF-2 tests use complete innovations, because an incomplete one is refused with `400` even without the fix.
