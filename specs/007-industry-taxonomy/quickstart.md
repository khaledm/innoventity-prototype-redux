# Quickstart: Industry Taxonomy Validation

## Prerequisites

- .NET 8 SDK
- SQL Server available for deployed/API validation
- Angular dependencies restored in `src/Innoventity.Client`

## API validation

1. Start the API:

   ```powershell
   cd src/Innoventity.API
   dotnet run
   ```

2. Request `GET /industries` and verify:
   - 10 top-level Industries are returned.
   - Every Supersector has exactly one parent Industry.
   - Every Sector has exactly one parent Supersector.
   - Every Subsector has exactly one parent Sector.
   - The total tree contains 20 Supersectors, 41 Sectors, and 114 Subsectors.
   - `"Pharmaceuticals"` appears under `"Pharmaceuticals & Biotechnology"`.

3. Create or update a draft Innovation with one or more Subsector IDs and verify target IDs are leaf nodes.

4. Attempt publication with zero target Subsectors and verify the existing readiness rule blocks submission.

5. Request `GET /innovations?taxonomyNodeId={nodeId}` for one node at every hierarchy level:
   - An Industry/Supersector/Sector result includes every Innovation targeting descendants.
   - A Subsector result includes only Innovations targeting that exact Subsector.
   - A branch with no matches returns an empty list, not an error.

6. In the Angular innovation create/edit form, verify the Subsector picker resolves a leaf selection via both the hierarchical drill-down path and the live name-search path (FR-011), and that a person unfamiliar with the hierarchy can locate and select the correct Subsector in well under 30 seconds (SC-001).

7. Submit a `targetSubsectorIds` value containing a disabled Subsector ID directly to `POST /innovations` or `PUT /innovations/{id}` and verify the API rejects it with `400` (FR-009 Edge Case), independent of whatever the picker UI displays.

8. Attempt to disable a taxonomy node (at any level) that is referenced by at least one Innovation's target Subsectors or one Actor's affiliations, and verify the domain-entity guard blocks it; then disable an unreferenced node and verify it succeeds (FR-009).

## Partner affiliation validation

1. Authenticate as a Manufacturing, SalesMarketing, or RD actor.
2. PUT `subsectorIds` through `/actors/me/industry-affiliations`.
3. GET the same endpoint and verify selected leaf nodes are immediately returned.
4. GET `/innovations/matching` and verify it contains only published innovations whose target Subsectors intersect the affiliations.
5. Repeat with an IdeaGenerator or Investor actor and verify affiliation access is forbidden.
6. PUT a disabled Subsector ID through `/actors/me/industry-affiliations` and verify the API rejects it with `400`.

## Test commands

```powershell
dotnet test
cd src/Innoventity.Client
npm test
npm run e2e
dotnet build -c Release --no-restore
```

The feature is ready for implementation planning review; implementation still requires approval for the breaking public target-industry association change.
