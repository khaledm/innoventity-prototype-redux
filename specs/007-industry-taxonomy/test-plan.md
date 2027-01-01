# Test Plan: Industry Taxonomy and End-to-End Regression

**Feature**: `007-industry-taxonomy` | **Prepared**: 2026-12-28 | **Requirements**: [spec.md](./spec.md)

This plan checks the industry taxonomy feature and every platform feature it touches, from registration to partner selection. It has three parts:

1. **Automated tests** (section 3): run these first. Stop if any fail.
2. **Manual tests** (section 4): one tester, following the steps in order.
3. **The 30-second test for SC-001** (section 5): five people who have never seen the app.

Record results in section 8. Section 6 lists the known limits.

## 1. What can be tested, and where

Some features have no screens yet and can only be tested through the API. Section 2 has commands that make this quick.

| Feature | Test it in | Automated | Manual tests |
| --- | --- | --- | --- |
| Registration and activation | API | Yes | ACC-3 to ACC-6 |
| Sign-in, session and lockout | Browser and API | Yes | ACC-1, ACC-2, ACC-7 to ACC-9 |
| Create, edit and publish an innovation | Browser and API | Yes | INN-1 to INN-10 |
| Industry picker and taxonomy | Browser and API | Yes | TAX-1 to TAX-10 |
| Discovery, filters and paging | Browser and API | Yes | DIS-1 to DIS-6 |
| Industry affiliations and matching | Browser and API | Yes | AFF-1 to AFF-7 |
| Bids from all four bidder types | API | Yes | BID-1 to BID-6 |
| Partner selection | API | Yes | SEL-1 to SEL-5 |
| Finding a Subsector in under 30 seconds | Browser, with people | No | Section 5 |
| Deployment and database migrations | GitHub Actions | In the workflow | DEP-1 |

**Not built, so not tested**: screens for registration, bids and partner selection; a sign-out button; a list of your own drafts; editing or withdrawing a bid; the virtual incubator; business plans; notifications.

## 2. Set up

You need Windows with PowerShell 7 (`pwsh`), the .NET 8 SDK, Node.js 20, SQL Server LocalDB and `sqlcmd`. Run every command from the repository root unless it says otherwise.

Stop any copy of the API that is already running, for example from Visual Studio. It uses the same port (5073).

### 2.1 Terminal 1: database and API

These commands use a separate database, `InnoventityUat`, so your development data is not touched.

```powershell
$env:ConnectionStrings__DefaultConnection = 'Server=(localdb)\MSSQLLocalDB;Database=InnoventityUat;Trusted_Connection=True;TrustServerCertificate=True'

# The project needs version 8 of the EF tool. Newer versions fail with a System.Runtime error.
dotnet tool install dotnet-ef --version '8.*' --tool-path "$env:TEMP\ef8-uat"
& "$env:TEMP\ef8-uat\dotnet-ef" database update --project src/Innoventity.API

dotnet run --project src/Innoventity.API
```

Leave it running. Open <http://localhost:5073/health>: it should say `Healthy` for both `database` and `jwt_config`.

### 2.2 Terminal 2: client

```powershell
cd src/Innoventity.Client
npm ci
npx playwright install chromium
npm start
```

Leave it running, then open <http://localhost:4200>. Always test with `npm start`. A production build (`npm run build:prod`) connects to the deployed API instead of yours.

### 2.3 Terminal 3: test commands

Open this terminal with `pwsh` and paste in the whole block. It defines the five commands that the manual tests use. If you use a database other than `InnoventityUat`, change `$Database` to match.

```powershell
$Api      = 'http://localhost:5073'
$Password = 'Test123!@#Uat'
$Database = 'InnoventityUat'

# Sends one request and prints its status code. Shows errors instead of stopping on them.
function Invoke-Api {
    param([string]$Method, [string]$Path, $Body, $Account)
    if ($Account -and $Account.SignedInAt -lt (Get-Date).AddMinutes(-50)) { Update-SignIn $Account }
    $request = @{ Method = $Method; Uri = "$Api$Path"; SkipHttpErrorCheck = $true; StatusCodeVariable = 'code' }
    if ($Account) { $request.Headers = @{ Authorization = "Bearer $($Account.Token)" } }
    if ($null -ne $Body) {
        $request.ContentType = 'application/json'
        $request.Body = ConvertTo-Json $Body -Depth 10
    }
    $reply = Invoke-RestMethod @request
    Write-Host "$Method $Path -> $code" -ForegroundColor Cyan
    if ($reply -is [string] -and $reply) { $reply = $reply | ConvertFrom-Json }
    if ($code -ge 400 -and $reply) { Write-Host "   $($reply.errors ? ($reply.errors | ConvertTo-Json -Compress) : $reply.detail)" }
    $reply
}

# Signs an account in again. Invoke-Api does this for you before the one-hour sign-in runs out.
function Update-SignIn {
    param($Account)
    $login = Invoke-Api POST '/auth/login' @{ email = $Account.Email; actorType = $Account.ActorType; password = $Password }
    $Account | Add-Member -Force -NotePropertyMembers @{ Token = $login.accessToken; RefreshToken = $login.refreshToken; SignedInAt = Get-Date }
}

# Registers, activates and signs in a new account.
function New-Account {
    param([string]$ActorType, [string]$FirstName = 'Uat')
    $email = "uat-$($ActorType.ToLower())-$([guid]::NewGuid().ToString('N').Substring(0, 8))@example.test"
    $registered = Invoke-Api POST '/auth/register' @{ email = $email; firstName = $FirstName; lastName = 'Tester'; actorType = $ActorType; password = $Password }
    $null = Invoke-Api POST '/auth/activate' @{ email = $email; token = $registered.activationToken }
    $account = [pscustomobject]@{ Email = $email; ActorType = $ActorType }
    Update-SignIn $account
    $account
}

# Creates an innovation that is ready to publish and returns its ID. -Publish also publishes it.
function New-Innovation {
    param($Owner, [string]$Title, [string[]]$Targets, [string]$Category = 'Engineering', [switch]$Publish)
    $created = Invoke-Api POST '/innovations' @{
        title = $Title; productType = 'Device'; researchCategory = $Category
        researchBackground = 'Five years of laboratory work on materials, sensors and control software.'
        hasIPR = $false; hasRightToUse = $true
        productDescription = 'A test product'; technologyDescription = 'A test technology'; targetBeneficiaries = 'Testers'
        relevantMarketSize = 1000; potentialMarketSize = 5000
        targetSubsectorIds = @($Targets); partnersNeeded = @('RD', 'Manufacturing', 'SalesMarketing')
    } $Owner
    if ($Publish) { $null = Invoke-Api PATCH "/innovations/$($created.innovationId)/submit" $null $Owner }
    $created.innovationId
}

# Sends a valid bid for the account's type. -Change replaces fields; -As uses another type's route.
function Send-Bid {
    param($Account, [string]$InnovationId, [hashtable]$Change = @{}, [string]$As)
    $why = 'Based on comparable projects we have delivered.'
    $bid = @{
        location = 'Europe'; participationType = 'Joint venture'
        participationProposal = 'We offer our facilities, a dedicated project team and shared funding for the first three years of this product.'
    }
    $route = switch ($As ? $As : $Account.ActorType) {
        'Manufacturing'  { 'manufacturing'; $bid.yearlyManufacturingCosts = @(1..3 | ForEach-Object { @{ year = $_; productionVolume = 1000 * $_; productionVolumeRationale = $why; unitCost = 12.5; unitCostRationale = $why; averageGlobalDistributionExpense = 300; avgDistributionExpenseRationale = $why } }) }
        'SalesMarketing' { 'sales'; $bid.yearlySales = @(1..3 | ForEach-Object { @{ year = $_; unitsSold = 900 * $_; unitsSoldRationale = $why; unitPrice = 40; unitPriceRationale = $why; salesMarketingExpense = 500; salesMarketingExpenseRationale = $why } }) }
        'RD'             { 'rd'; $bid.productDevelopmentDuration = 2; $bid.yearlyDevelopmentCosts = @(1..2 | ForEach-Object { @{ year = $_; infrastructureCost = 1000; infrastructureCostRationale = $why; peopleCost = 2000; peopleCostRationale = $why } }) }
        'Investor'       { 'investor'; $bid.feedback = 'A promising product with a clear market; we would like to see unit economics.' }
    }
    foreach ($key in $Change.Keys) { $bid[$key] = $Change[$key] }
    Invoke-Api POST "/innovations/$InnovationId/bids/$route" $bid $Account
}
```

### 2.4 Test data

A new database contains the taxonomy but no accounts or innovations. Create them in terminal 3:

```powershell
$owner    = New-Account IdeaGenerator 'Olivia'
$other    = New-Account IdeaGenerator 'Oscar'
$rd       = New-Account RD
$mfg      = New-Account Manufacturing
$mfg2     = New-Account Manufacturing
$sales    = New-Account SalesMarketing
$investor = New-Account Investor

$chip = New-Innovation $owner 'Chip Cooler' 'IND04-SS01-SC02-SB03' -Publish                               # Semiconductors
$meds = New-Innovation $owner 'Migraine Tablet' 'IND03-SS01-SC02-SB01' -Category NaturalScience -Publish  # Pharmaceuticals
1..21 | ForEach-Object { $null = New-Innovation $owner "Water Meter $_" 'IND08-SS01-SC02-SB03' -Publish } # Water

$owner, $other, $rd, $mfg, $mfg2, $sales, $investor | Format-Table ActorType, Email
```

Keep the table on screen. Sign in to the browser with these email addresses and the password `Test123!@#Uat`. To change account, open a new private window, because there is no sign-out button. Sign-ins last one hour. In the browser, sign in again after that. Terminal 3 renews its own sign-ins, so you may see an extra `POST /auth/login -> 200`.

Run this block only once per database, because a second run creates duplicate innovations and changes the count in DIS-2. If you close terminal 3, its accounts are lost: delete the database (section 9) and set up again.

## 3. Automated tests

Keep terminals 1 and 2 running for AUT-3. Run the suites one after another: running them together can make a browser test time out.

| ID | Command | Expect |
| --- | --- | --- |
| AUT-1 | `dotnet test -c Release` | All pass (434 on 2026-12-30) |
| AUT-2 | In `src/Innoventity.Client`: `npm test` | All pass (174 on 2026-12-29) |
| AUT-3 | In `src/Innoventity.Client`: `npx playwright test industry-taxonomy journey-1` | 7 pass |
| AUT-4 | `dotnet build -c Release --no-incremental` | 0 warnings, 0 errors |
| AUT-5 | In terminal 3: `& "$env:TEMP\ef8-uat\dotnet-ef" migrations list --no-build --project src/Innoventity.API --connection "Server=(localdb)\MSSQLLocalDB;Database=$Database;Trusted_Connection=True;TrustServerCertificate=True"` | 14 migrations, none marked `(Pending)`. The last is `AddIndustryTaxonomyHierarchy` |
| AUT-6 | In `src/Innoventity.API`: `dotnet stryker` | Score of 80% or higher for each file with logic. Allow at least 40 minutes, or read the nightly quality run |

Do not use plain `npm run e2e` here. It also picks up `nightly.spec.ts`, which is meant for the deployed site and fails without its credentials.

**Covered only by automated tests**: blocking the disabling or deletion of a taxonomy node that is in use (FR-009). No screen or endpoint does either, so AUT-1 checks it in `TaxonomyNodeGuardTests`.

## 4. Manual tests

Each group has browser steps, then a block of commands for terminal 3. The commands print a status code such as `-> 409`. Compare it, and any message, with the table.

### 4.1 Accounts and sign-in

**Browser**

| ID | Do this | Expect |
| --- | --- | --- |
| ACC-1 | Sign in as each of the five actor types in turn | Everyone reaches the innovations list. The menu shows **Innovations** for all; **New Innovation** for the Idea Generator only; **Matching Innovations** and **Industry Affiliations** for R&D, Manufacturing, and Sales & Marketing only |
| ACC-2 | Sign in as R&D with a wrong password, then with the right password but **Investor** selected | Both times you stay on the sign-in page and see "Invalid email or password." |
| ACC-7 | In a new private window, open `http://localhost:4200/innovations` without signing in. Then sign in and press F5 | You are sent to the sign-in page. After signing in, a refresh keeps you signed in |

**Terminal 3**

```powershell
$pending = "uat-pending-$([guid]::NewGuid().ToString('N').Substring(0, 8))@example.test"
$new = @{ email = $pending; firstName = 'Pat'; lastName = 'Tester'; actorType = 'RD'; password = $Password }
$registered = Invoke-Api POST '/auth/register' $new                                                            # ACC-3a
$null = Invoke-Api POST '/auth/login' @{ email = $pending; actorType = 'RD'; password = $Password }            # ACC-3b
$null = Invoke-Api POST '/auth/activate' @{ email = $pending; token = 'wrong' }                                # ACC-3c
$null = Invoke-Api POST '/auth/activate' @{ email = $pending; token = $registered.activationToken }            # ACC-3d
$null = Invoke-Api POST '/auth/register' $new                                                                  # ACC-4
$new.actorType = 'Investor'
$null = Invoke-Api POST '/auth/register' $new                                                                  # ACC-5
$null = Invoke-Api POST '/auth/register' @{ email = 'uat-weak@example.test'; firstName = 'Pat'; lastName = 'Tester'; actorType = 'RD'; password = 'password' } # ACC-6
1..5 | ForEach-Object { $null = Invoke-Api POST '/auth/login' @{ email = $pending; actorType = 'RD'; password = 'Wrong123!' } } # ACC-8a
$null = Invoke-Api POST '/auth/login' @{ email = $pending; actorType = 'RD'; password = $Password }            # ACC-8b
$null = Invoke-Api POST '/auth/refresh-token' @{ refreshToken = $owner.RefreshToken }                          # ACC-9a
$null = Invoke-Api GET '/innovations'                                                                          # ACC-9b
```

| ID | Checks | Expect |
| --- | --- | --- |
| ACC-3 | Activation | a: 201. b: 401, asks you to activate. c: 400, invalid token. d: 200 |
| ACC-4 | Same email and actor type again | 409, already registered |
| ACC-5 | Same email, different actor type | 201 |
| ACC-6 | Weak password | 400, lists the password rules |
| ACC-8 | Lockout | a: 401 five times. b: 423, locked for 15 minutes, even with the right password |
| ACC-9 | Tokens | a: 200. b: 401 without a token |

### 4.2 Create, edit and publish

**Browser, signed in as the Idea Generator `$owner`**

| ID | Do this | Expect |
| --- | --- | --- |
| INN-1 | Open **New Innovation**. Enter only a title and select **Save**. Then select **Submit for Publication** | The draft is saved. Submitting is refused with a list of everything missing, including "At least one target industry is required" |
| INN-2 | Select **Edit Draft**. Fill in every text field, with at least 50 characters in Research Background. Set both market sizes and a partner, but no target industry. Save and submit | Refused. The only reason given is "At least one target industry is required" |
| INN-3 | Edit the draft. Under **Target Industries**, open Health Care > Health Care > Health Care Equipment & Services and select **Medical Equipment**. Then search for `renew` and select **Renewable Energy Equipment**. Save | The innovation shows both targets, although they belong to different industries |
| INN-4 | Edit the draft, empty **Relevant Market Size**, save, and open the draft again | That field is empty. Potential Market Size is unchanged |
| INN-5 | Enter the market size again, save, and select **Submit for Publication** | The status changes to **Published**. The Submit and Edit buttons disappear |

**Terminal 3**

```powershell
$draft = New-Innovation $owner 'Private Draft' 'IND04-SS01-SC02-SB03'
$null = Invoke-Api PUT "/innovations/$draft" @{ title = 'Changed' } $other          # INN-6a
$null = Invoke-Api PATCH "/innovations/$draft/submit" $null $other                  # INN-6b
$null = Invoke-Api PUT "/innovations/$chip" @{ title = 'Changed' } $owner           # INN-7a
$null = Invoke-Api PATCH "/innovations/$chip/submit" $null $owner                   # INN-7b
$null = New-Innovation $rd 'Not allowed' 'IND04-SS01-SC02-SB03'                     # INN-8
$null = Invoke-Api GET "/innovations/$draft" $null $investor                         # INN-9
(Invoke-Api GET "/innovations/$chip" $null $owner).owner.email                       # INN-10a
(Invoke-Api GET "/innovations/$chip" $null $investor).owner | ConvertTo-Json -Compress # INN-10b
```

| ID | Checks | Expect |
| --- | --- | --- |
| INN-6 | Someone else edits or submits your draft | a and b: 403 |
| INN-7 | Changing or resubmitting a published innovation | a and b: 409 |
| INN-8 | A partner creates an innovation | 403 |
| INN-9 | Someone else opens your draft | 404, so nothing is shown |
| INN-10 | Who sees the owner's email address | a: 200, and the owner sees their own. b: 200, and the owner's details include `"email":null`, because it is hidden from everyone else |

### 4.3 Industry picker and taxonomy

**Browser, signed in as `$owner`, on the New Innovation page**

| ID | Do this | Expect |
| --- | --- | --- |
| TAX-1 | Look at the list under **Target Industries** without searching | 10 industries: Basic Materials, Consumer Goods, Consumer Services, Financials, Health Care, Industrials, Oil & Gas, Technology, Telecommunications, Utilities |
| TAX-2 | Open Health Care > Health Care > Pharmaceuticals & Biotechnology | It contains **Pharmaceuticals** and **Biotechnology** |
| TAX-3 | Search for `SOFTware`, then `zzz` | The first lists **Software** first, with its full path, then Computer Services and Internet, whose Sector is Software & Computer Services. The second says "No matching Subsectors." |
| TAX-10 | Search for `eng` | **Commercial Vehicles & Trucks** and **Industrial Machinery**, because their Sector is Industrial Engineering |
| TAX-4 | Select **Software** by search. Clear the search and open Technology > Technology > Software & Computer Services | Software is ticked there and shown as a chip above the list. Removing the chip clears the tick |
| TAX-5 | Using only the keyboard, open an industry with Enter, move with Tab, and select a Subsector | It works, and you can always see where the focus is |
| TAX-6 | In the browser's developer tools, block requests to `/industries`, then reload. Unblock it and select **Try again** | First: "The industry list could not be loaded." After retrying, the list appears |
| TAX-9 | Narrow the window to phone width (375 pixels). Search for `truck`, then clear the search and open Industrials > Industrial Goods & Services > Industrial Engineering | Every name, path and tick box is fully visible inside its own row, and nothing overlaps |

**Terminal 3**

```powershell
$tree = Invoke-Api GET '/industries'                                                                            # TAX-7
"$($tree.Count) / $($tree.superSectors.Count) / $($tree.superSectors.sectors.Count) / $($tree.superSectors.sectors.subsectors.Count)"

# TAX-8: switch off "Diamonds & Gemstones", check it is refused everywhere, then switch it back on
$off = @('IND09-SS02-SC03-SB02')
$draft = New-Innovation $owner 'Taxonomy Draft' 'IND04-SS01-SC02-SB03'
sqlcmd -S '(localdb)\MSSQLLocalDB' -d $Database -Q "UPDATE IndustrySubsectors SET IsEnabled = 0 WHERE Id = '$off'"
$null = New-Innovation $owner 'Refused' $off                                                                    # TAX-8a
$null = Invoke-Api PUT "/innovations/$draft" @{ targetSubsectorIds = $off } $owner                              # TAX-8b
$null = Invoke-Api PUT '/actors/me/industry-affiliations' @{ subsectorIds = $off } $rd                          # TAX-8c
(Invoke-Api GET '/industries').superSectors.sectors.subsectors.name -contains 'Diamonds & Gemstones'            # TAX-8d
sqlcmd -S '(localdb)\MSSQLLocalDB' -d $Database -Q "UPDATE IndustrySubsectors SET IsEnabled = 1 WHERE Id = '$off'"
$null = Invoke-Api PUT "/innovations/$draft" @{ targetSubsectorIds = @('IND04') } $owner                        # TAX-8e
```

| ID | Checks | Expect |
| --- | --- | --- |
| TAX-7 | Size of the taxonomy | `10 / 20 / 41 / 114` |
| TAX-8 | Targets that must be refused | a, b and c: 400, disabled. d: `False`. e: 400, because an industry is not a Subsector |

### 4.4 Discovery

**Browser, signed in as `$investor`**

| ID | Do this | Expect |
| --- | --- | --- |
| DIS-1 | Open **Innovations** | Published innovations only, 20 on the first page. "Private Draft" is not listed. The next page shows the rest |
| DIS-2 | Select **Filter by Industry**, open Utilities and select **Filter by all of "Utilities"** | 21 innovations, all Water Meters. The filter stays on when you go to page 2 |
| DIS-3 | Change the filter to **Semiconductors**, then to **Computer Hardware**, which is in the same Sector | Semiconductors includes Chip Cooler. Computer Hardware does not |
| DIS-4 | Filter by **Tobacco**, then select **Clear Filter** | "No Innovations Found" and a suggestion, not an error. Clearing brings the full list back |
| DIS-5 | Narrow the window to phone width (375 pixels) | The list and filter still work, with no sideways scrolling |

**Terminal 3**

```powershell
foreach ($node in 'IND04', 'IND04-SS01', 'IND04-SS01-SC02', 'IND04-SS01-SC02-SB03', 'IND04-SS01-SC02-SB01') {   # DIS-6a
    $found = Invoke-Api GET "/innovations?taxonomyNodeId=$node&pageSize=100" $null $investor
    "$node includes Chip Cooler: $($found.items.innovationId -contains $chip), includes Migraine Tablet: $($found.items.innovationId -contains $meds)"
}
(Invoke-Api GET '/innovations?researchCategory=NaturalScience' $null $investor).items.ideaSummary.researchCategory  # DIS-6b
$null = Invoke-Api GET '/innovations?page=0' $null $investor                                                        # DIS-6c
(Invoke-Api GET '/innovations?page=2147483647' $null $investor).items.Count                                         # DIS-6d
```

| ID | Checks | Expect |
| --- | --- | --- |
| DIS-6 | Filters at every level, and paging limits | a: Chip Cooler is `True` for the first four and `False` for the last. Migraine Tablet is always `False`. b: only `NaturalScience`. c: 400. d: 200 and `0` |

### 4.5 Affiliations and matching

**Browser**

| ID | Do this | Expect |
|---|---|---|
| AFF-1 | As `$rd`, open **Matching Innovations** | "Declare Your Affiliations First", with a button to do so |
| AFF-2 | Select **Declare Affiliations**, choose **Semiconductors** and save | "Affiliations saved." It is still there after a refresh |
| AFF-3 | Open **Matching Innovations** straight away | Chip Cooler is listed. No Water Meters or Migraine Tablet |
| AFF-4 | Change the affiliation to **Tobacco**, save, and open the matches again | "No Matching Innovations". Chip Cooler has gone |
| AFF-5 | Repeat AFF-2 and AFF-3 as `$mfg` and as `$sales` | The same results |
| AFF-6 | As `$owner` and as `$investor`, open `/profile/industry-affiliations` and `/innovations-matching` by typing the address | A message says the page is only for Manufacturing, Sales & Marketing, and R&D. There is no picker |

**Terminal 3**

```powershell
foreach ($account in $owner, $investor) {                                                                      # AFF-7
    $null = Invoke-Api PUT '/actors/me/industry-affiliations' @{ subsectorIds = @('IND04-SS01-SC02-SB03') } $account
    $null = Invoke-Api GET '/innovations/matching' $null $account
}
```

| ID | Checks | Expect |
| --- | --- | --- |
| AFF-7 | The API refuses the same people | 403 four times |

### 4.6 Bids

These tests cover each rule once. For more detail, see the [005 runbook](../005-formalresponse-hierarchy/MANUAL_TEST_RUNBOOK.md).

```powershell
$bidOn = New-Innovation $owner 'Bid Target' 'IND04-SS01-SC02-SB03' -Publish

$null = Send-Bid $owner $bidOn -As Manufacturing                                       # BID-1a
$null = Send-Bid $rd $bidOn -As Manufacturing                                          # BID-1b
$null = Send-Bid $mfg $draft                                                           # BID-1c
$null = Send-Bid $mfg $bidOn @{ participationProposal = 'Too short' }                  # BID-2a
$null = Send-Bid $mfg $bidOn @{ location = 'Mars' }                                    # BID-2b
$null = Send-Bid $mfg $bidOn @{ yearlyManufacturingCosts = @() }                       # BID-2c
$null = Send-Bid $rd $bidOn @{ productDevelopmentDuration = 11 }                       # BID-2d
$null = Send-Bid $investor $bidOn @{ feedback = 'Nice' }                               # BID-2e

$bidMfg   = Send-Bid $mfg $bidOn                                                       # BID-3
$bidMfg2  = Send-Bid $mfg2 $bidOn
$bidRd    = Send-Bid $rd $bidOn
$null = Invoke-Api POST "/innovations/$bidOn/select-partners" @{ selectedResponseIds = @($bidMfg.responseId, $bidRd.responseId) } $owner  # SEL-1
$bidSales = Send-Bid $sales $bidOn
$bidInv   = Send-Bid $investor $bidOn
$null = Send-Bid $mfg $bidOn                                                           # BID-4

foreach ($viewer in $owner, $mfg, $other) {                                            # BID-5
    $bids = (Invoke-Api GET "/innovations/$bidOn/bids" $null $viewer).responses
    "$($viewer.ActorType) sees $($bids.Count) bids, $(@($bids | Where-Object participationProposal).Count) with full details"
}
(Invoke-Api GET "/innovations/$bidOn/bids?type=rd" $null $owner).responses.responseType   # BID-6
```

| ID | Checks | Expect |
| --- | --- | --- |
| BID-1 | Who can bid, and on what | a: 403, Idea Generators cannot bid. b: 403, wrong bid type. c: 404, not published |
| BID-2 | Incomplete bids | a and b: 400. c, d and e: 422. Each names the field at fault |
| BID-3 | Valid bids from all four types | 201 five times, counting the second manufacturer |
| BID-4 | A second bid from the same account | 409 |
| BID-5 | Who sees the details | Everyone sees 5 bids. The owner has full details for 5, the first manufacturer for 1 (their own) and the other Idea Generator for 0 |
| BID-6 | Filter by type | `ResearchDevelopmentResponse` only |

### 4.7 Partner selection

Continue with the bids from 4.6. SEL-1 is in that block because it must run before the sales bid arrives.

```powershell
function Select-Partner($Account, $Bids) {
    Invoke-Api POST "/innovations/$bidOn/select-partners" @{ selectedResponseIds = @($Bids.responseId) } $Account
}
$null = Select-Partner $mfg ($bidMfg, $bidRd, $bidSales)                                       # SEL-2a
$null = Select-Partner $owner ($bidMfg, $bidMfg2, $bidSales)                                   # SEL-2b
$null = Select-Partner $owner ($bidMfg, $bidRd, $bidInv)                                       # SEL-2c
$null = Select-Partner $owner ($bidMfg, $bidRd, $bidSales)                                     # SEL-3a
(Invoke-Api GET "/innovations/$bidOn/bids" $null $owner).responses | Format-Table responseType, status  # SEL-3b
$null = Select-Partner $owner ($bidMfg2, $bidRd, $bidSales)                                    # SEL-4a
$null = Send-Bid (New-Account Manufacturing) $bidOn                                            # SEL-4b
$null = Invoke-Api PATCH "/innovations/$bidOn/submit" $null $owner                             # SEL-5a
(Invoke-Api GET "/innovations/$bidOn" $null $owner).status                                     # SEL-5b
```

| ID | Checks | Expect |
| --- | --- | --- |
| SEL-1 | Selecting before every required type has bid | 409, names SalesMarketing |
| SEL-2 | Invalid selections | a: 403, not the owner. b: 422, two of one type. c: 422, an investor is not a required partner |
| SEL-3 | A valid selection | a: 200. b: the three chosen bids are `Accepted`; the second manufacturer and the investor are `Rejected` |
| SEL-4 | The selection is final | a: 403. b: the new account is created, then its bid gets 404 |
| SEL-5 | Submitting again does not reopen it | a: 409. b: `PartnersSelected` |

### 4.8 Deployment

| ID | Do this | Expect |
| --- | --- | --- |
| DEP-1 | After merging to `Main`, open the **Deploy** run in GitHub Actions, then the job **Apply EF Core migrations** | The step **Verify every migration was applied** ends with "All 14 migrations are applied." |

Before merging, check that all 14 `.Designer.cs` files in `src/Innoventity.API/Infrastructure/Persistence/Migrations` are committed. The deployment skips any migration without one.

## 5. SC-001: finding a Subsector in under 30 seconds

> An idea owner can locate and select the correct leaf-level Subsector for their innovation in under 30 seconds using a guided picker [...] without needing to know the full hierarchy path in advance.

This measures people, not page speed, so it cannot be automated. AUT-3 only proves that searching and browsing both work.

### 5.1 Pass mark

Five people each do six tasks, giving 30 timed attempts. SC-001 passes when **both** are true:

- At least **27 of the 30** attempts end with a correct answer in under 30 seconds.
- **No task** is failed by more than one person.

These thresholds come from SC-001 in [spec.md](./spec.md). Do not change them after seeing results.

### 5.2 Who to invite

Choose people who could plausibly submit an innovation, such as researchers, engineers or founders. They must not have seen this app or worked on this project. Do not use anyone who has read this document, because it contains the answers.

### 5.3 Prepare

1. Complete section 2. Sign in as `$owner` in a normal-sized desktop window.
2. Print the six task cards without the answers.
3. Have a stopwatch ready. If the person agrees, record the screen so you can check close times.
4. Do one trial run with a colleague. Leave it out of the results.

### 5.4 Task cards

| Card | What the person reads | Correct answer (facilitator only) | Where it is |
| --- | --- | --- | --- |
| Practice | You have invented a new soft drink. | Soft Drinks | Consumer Goods > Food & Beverage > Beverages |
| 1 | You have invented a set of wooden building blocks for toddlers. | Toys | Consumer Goods > Personal & Household Goods > Leisure Goods |
| 2 | You have invented a tablet that stops migraines. | Pharmaceuticals | Health Care > Health Care > Pharmaceuticals & Biotechnology |
| 3 | You have invented a running shoe that never wears out. | Footwear | Consumer Goods > Personal & Household Goods > Personal Goods |
| 4 | You have invented a faster computer chip. | Semiconductors | Technology > Technology > Technology Hardware & Equipment |
| 5 | You have invented a quieter blade for wind turbines. | Renewable Energy Equipment | Oil & Gas > Oil & Gas > Alternative Energy |
| 6 | You have invented a scanner that lets hospitals see inside the body. | Medical Equipment | Health Care > Health Care > Health Care Equipment & Services |

The cards use everyday words on purpose, because SC-001 says people should not need to know the hierarchy. Search matches the names in the taxonomy at any level, not everyday words. So "shoe", "chip", "wind" and "scanner" find nothing, and "drug" finds only retailers. People will have to try another word or browse.

### 5.5 Run a session

Read this aloud:

> "You have an invention and need to tell us which industry it belongs to. I'll give you a card. Read it, and say 'ready' when you understand it. When I say 'go', choose the best match under Target Industries. We are testing the page, not you. I can't help during a task."

1. Open **New Innovation** and scroll to **Target Industries**. Do the practice card. Do not explain or point out the search box or the list.
2. Reload the page before every card, so that nothing is selected, searched or open. Scroll back to **Target Industries**.
3. Hand over the card. When the person says "ready", say "go" and start the stopwatch.
4. Stop the stopwatch when the person's final choice appears as a chip above the list. If they change their mind before saying they are done, keep timing until the final choice appears.
5. Stop at 60 seconds if there is no choice, and record "none".
6. Record the time, the choice, and the first thing they tried: search (write down the word) or browsing.
7. Change the order so that practice does not favour the later cards. Person 1 starts at card 1, person 2 at card 2, and so on, continuing in order and returning to card 1 after card 6.

**An attempt passes** if the choice is the correct answer and the time is under 30.0 seconds. A wrong choice fails, however quick it was. Check the recording for any time between 28 and 32 seconds.

### 5.6 Record sheet

Copy this table for each person.

| Person 01 | Card 1 | Card 2 | Card 3 | Card 4 | Card 5 | Card 6 |
| --- | --- | --- | --- | --- | --- | --- |
| Seconds | | | | | | |
| Choice | | | | | | |
| First tried (search word, or browse) | | | | | | |
| Pass? | | | | | | |

**Total**: ___ of 30 passed. **Most failures on one card**: ___ of 5. **SC-001**: Not measured (waived 2027-01-01)

### 5.7 If it fails

Use the "first tried" row to see why:

- **Searches that found nothing**: search needs to match everyday words too, for example "shoe" for Footwear.
- **Browsing in the wrong industry**: the path is not obvious, as with wind power under Oil & Gas.

Repeat the test with five new people after any change.

## 6. Known failures and limits

There are no known failures. INN-9, INN-10 and SEL-5 check two older bugs that are now fixed: other accounts could open drafts and see owners' email addresses, and an innovation could be submitted again after its partners were selected. If one of these tests fails, the bug has come back.

These limits are not failures of this plan:

- In the browser, a locked account sees "Login failed. Please try again." and an account that is not activated sees "Invalid email or password." The API gives the real reason.
- An innovation can be published without ticking "Has the right to use this technology". Feature 006 left that field out on purpose.
- The registration reply includes the activation token, because no emails are sent yet.
- If a partner or investor opens `/innovations/new` by its address and saves, they land on the sign-in page, although they are still signed in.

## 7. When testing is finished

The feature is ready to release when:

- [x] AUT-1 to AUT-6 pass.
- [x] Every manual test passes.
- [x] The regression tests for the two older bugs in section 6 have been written and pass.
- SC-001 (section 5.1): not measured. The project owner waived the test on 2027-01-01 (T064), after the feature was released.
- [x] DEP-1 passes after the merge ([Deploy run](https://github.com/khaledm/innoventity-prototype-redux/actions/runs/52959602457), 2026-12-31: "All 14 migrations are applied.")

### Which tests cover each requirement

| Requirement | Tests |
| --- | --- |
| FR-001, FR-010 (hierarchy and its contents) | TAX-1, TAX-2, TAX-7, AUT-1 |
| FR-002, FR-003 (one or more targets, across industries) | INN-3 |
| FR-004 (a target is required to publish) | INN-1, INN-2 |
| FR-005, SC-002 (filter at any level) | DIS-2, DIS-3, DIS-4, DIS-6 |
| FR-006 (partners declare affiliations) | AFF-2, AFF-4, AFF-5 |
| FR-007 (no one else can) | ACC-1, AFF-6, AFF-7 |
| FR-008, SC-003 (matching, with no stale results) | AFF-1, AFF-3, AFF-4 |
| FR-009 (nodes in use are protected; disabled nodes are refused) | AUT-1, TAX-8 |
| FR-011 (search and browse) | INN-3, TAX-3, TAX-4, TAX-5, TAX-9, TAX-10, AUT-2, AUT-3 |
| FR-012 (all partner types can sign in) | ACC-1, AFF-5 |
| SC-001 (under 30 seconds) | Section 5 |
| SC-004, SC-005 (demo data has valid targets) | AUT-1 |
| Platform rules R1, R2, R3, R4, R5 and R8 | ACC, INN, DIS, BID and SEL groups |

## 8. Results

The manual tests were marked done by Mahmud Khaled on 2026-12-31. Individual results were not recorded, so the tables below are blank. SC-001 has not been measured; its test was waived on 2027-01-01 (T064).

| Tester | Date | Commit | Browser |
| --- | --- | --- | --- |
| | | | |

| Group | Passed | Failed | Known | Notes and issue links |
| --- | --- | --- | --- | --- |
| Automated (6) | | | | |
| Accounts (9) | | | | |
| Innovations (10) | | | | |
| Taxonomy (10) | | | | |
| Discovery (6) | | | | |
| Affiliations (7) | | | | |
| Bids (6) | | | | |
| Partner selection (5) | | | | |
| SC-001 (30 attempts) | | | | |
| Deployment (1) | | | | |

## 9. Clean up

Press Ctrl+C in terminals 1 and 2. Then delete the test database and the temporary tool:

```powershell
sqlcmd -S '(localdb)\MSSQLLocalDB' -Q "ALTER DATABASE InnoventityUat SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE InnoventityUat"
Remove-Item -Recurse "$env:TEMP\ef8-uat"
```
