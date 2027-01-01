# Trial Findings: Supported Platform Upgrade

Input for `/speckit-plan`. Recorded 2027-01-01 from trials in throwaway copies of `Main` (`627dd91`). Nothing here has been applied to the project or to Azure.

## Results

| Trial | Result |
|---|---|
| API on .NET 10 (packages 10.0.16) | 434 of 434 tests pass after the changes below |
| Today's .NET 8 build on the .NET 10 runtime, with SQL Server | Migrations, registration, sign-in, innovations, discovery, matching and Swagger work |
| Today's .NET 8 tests on the .NET 10 runtime | 264 of 434 fail; the errors point to the 8.0.0 in-memory test server |
| Angular 19 → 20 → 21 → 22 on Node 24.15.0 | Production build passes with one style-size warning; 174 of 174 unit tests pass |
| Terraform Azure provider 4.x, read-only plans | No real deletion or replacement |

Not tried: Linux, Azure itself, Playwright journeys on the new versions, visual comparison of pages, and Stryker on .NET 10.

## Suggested order

1. **Azure provider 3.x → 4.x**, with no other change.
2. **Azure runtime 8 → 10**, staging first. Set `DOTNET_ROLL_FORWARD=LatestMajor` beforehand, or the .NET 8 build will not start. The runtime setting moves with a slot swap.
3. **API → .NET 10.** Keep running tests on .NET 8 until this step.
4. **Website → Angular 22 and Node 24**, one commit per major version.

Pin the .NET SDK and the Node version in whichever step first needs them.

## API changes needed

- `Program.cs`: rewrite the Swagger security setup for the new `Microsoft.OpenApi` types.
- 23 test files: also remove `IDbContextOptionsConfiguration<AppDbContext>` before re-registering the test database. Without this, 276 tests fail.
- 19 uses of `WithOpenApi` raise `ASPDEPR002` and must be replaced to keep the release build free of warnings.
- `Microsoft.Bcl.Cryptography` 10.0.2 is a transitive package with a high-severity advisory (GHSA-jhxf-6qff-p2jg) and needs a direct pin. Adding it needs approval under `AGENTS.md`.
- Entity Framework reports no pending model changes, so no migration is expected.

## Website changes needed

- Pin every `@angular/*` package to one major version at each step. `ng update --force` alone mixed versions 20 and 21.
- The 22 update's own install step crashed inside npm while Jest 29 was still present. Installing Jest 30 and `jest-preset-angular` 18 together with it worked.
- `tsconfig.json`: remove `baseUrl` and start the `paths` entries with `./`. TypeScript 6 otherwise fails the build with `TS5101`.
- The Karma and Jasmine packages are leftovers: tests run on Jest, and only the unused `test` target in `angular.json` refers to Karma. Remove that target and the packages together.
- Known vulnerabilities in shipped packages: 11 today (7 high, 4 moderate), 0 in the trial. Including development packages: 72 today, 40 in the trial. Direct packages still affected are `@angular-devkit/build-angular`, `@openapitools/openapi-generator-cli` and `jest-environment-jsdom`.

## Hosting changes needed

- Provider 4.x would clear the repository link on the Static Web App. Add `repository_url` and `repository_branch` to `ignore_changes`.
- Replace the deprecated `metric` block in the diagnostic settings with `enabled_metric`.
- Run plans from PowerShell, or set `MSYS_NO_PATHCONV=1` in Git Bash. Git Bash rewrites Azure resource IDs as Windows paths, which looks like a resource replacement.

## Versions in use

"Latest" is the newest release on 2027-01-01, not necessarily the target.

| Item | Where | Today | Trial or latest |
|---|---|---|---|
| `Microsoft.AspNetCore.*`, `Microsoft.EntityFrameworkCore.*` | API and tests | 8.0.0 | 10.0.16 tried |
| `Swashbuckle.AspNetCore` | API | 6.5.0 | 10.3.1 tried |
| `Scalar.AspNetCore` | API | 1.2.42 | 3.6.0 latest; not tried |
| `Microsoft.ApplicationInsights.AspNetCore` | API | 2.22.0 | 3.2.0 latest; not tried |
| `BCrypt.Net-Next` | API, handles passwords | 4.0.3 | 4.2.0 latest; not tried, needs human review |
| `System.Text.Json`, `System.Formats.Asn1`, `Microsoft.Data.SqlClient` | API, direct pins | 8.0.6, 8.0.2, 5.2.3 | Check whether the pins are still needed |
| `xunit`, its runner, `Microsoft.NET.Test.Sdk`, `coverlet.collector` | Tests | 2.5.3, 2.5.3, 17.8.0, 6.0.0 | 2.9.3, 4.0.2, 18.13.0, 10.1.1 latest; not tried |
| `dotnet-ef` | `deploy.yml` | 8.* | Must match the Entity Framework major version |
| `dotnet-stryker` | `dotnet-tools.json` | 5.1.0 pending | 5.2.0 and 5.3.0 drop every mutant in `ListInnovations.cs` |
| `@angular/core`, `@angular/material`, `@angular/cli` | Website | 19.2.x | 22.3.4, 22.3.6, 22.3.2 tried |
| `typescript` | Website | 5.7 | 6.0.3 tried |
| `jest`, `jest-preset-angular`, `jsdom` | Website tests | 29.7, 14.6, none | 30.5.2, 18.0.0, 29.1.1 tried |
| `@testing-library/angular` | Website tests | 16 | 19.7.0 tried |
| Node | Pipelines; maintainer's computer | 22; 20.20.2 | 24.15.0 tried |
| Azure provider for Terraform | `infrastructure/` | ~>3.117 | 4.81.0 supports .NET 10 |
| Terraform | Pipelines | ~1.6 | Not checked |

## Maintainer's computer

| Shell | `dotnet` found | SDK chosen |
|---|---|---|
| PowerShell that loads the profile | dotnetup copy in `AppData\Local\dotnetup\dotnet` | 10.0.402, runtime 10.0.13 |
| A process using only the saved PATH | `C:\Program Files\dotnet` | 11.0.101 |

- The project has no `global.json`, so the newest SDK found is used. Pinning 10.0.4xx and allowing patch updates would fit both copies (10.0.402 and 10.0.405).
- dotnetup is a preview (0.3.0-preview.1) in `admin` access mode. In that mode `dotnetup list` fails as unsupported. Its PATH and `DOTNET_ROOT` changes exist only in the PowerShell profiles.
- Neither copy has a final .NET 8 SDK, only 8.0.100-rc.2. The .NET 8 project is built with a newer SDK.
- Global tools differ from the project: `dotnet-ef` is 11.0.0 and `dotnet-stryker` is 5.3.0. Prefer tools pinned in the project.
- NVM has 24.15.0 and 20.20.2, with 20.20.2 active. `nvm use` changes the version for the whole computer, including other projects.
