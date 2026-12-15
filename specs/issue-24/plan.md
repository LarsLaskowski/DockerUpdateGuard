# Plan: Render tests for the advisory-link sink and the last reflection-helper tests

Source: Issue #24
Tier: tests — the gap left on `main` is test code and `docs/UNIT_TESTS.md` only; no production file changes.
Security areas touched: none

## Problem / root cause

Most of F-049 is met on `main` (facts 1-6). Left: no test renders a page from a stored hostile reference URL, and
four test classes still reach private component members by reflection (fact 7).

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | bUnit is referenced (the issue says not) | `Directory.Packages.props:9`, `DockerUpdateGuard.Tests.csproj:19` | confirmed |
| 2 | F-034 guard keeps only absolute `http`/`https` (scheme lowercased by `Uri`) | `UI/VulnerabilityViewMapper.cs:130-148`; applied at `:235` (findings table) and `ApplicationViewService.cs:1324` (overview) | confirmed |
| 3 | The guard is tested at service level only; render tests feed view data already sanitized | `ApplicationViewServiceTests.cs:1012`, `ApplicationViewServiceVulnerabilityOverviewTests.cs:569`, `VulnerabilitiesTests.cs:317` | confirmed |
| 4 | Both sinks render `MudLink Href` for any non-blank `ReferenceUrl`, else the id as plain text | `Common/VulnerabilityFindingsTable.razor:42-49`, `Pages/Vulnerabilities.razor:90-97` | confirmed |
| 5 | F-036 met: loading, not found and failed are render-tested on all four detail pages | `*DetailTests.cs`: `…UnknownIdShowsNotFoundPanel`, `…LoadFailureShowsFixedErrorAndLogs`, `…PendingLoadShowsSkeletonOnly` | confirmed |
| 6 | F-035 met: no `ToLocalTime` in production code | `grep -rn ToLocalTime src/DockerUpdateGuard`: no hit | confirmed |
| 7 | Reflection into private component members remains in `DashboardTests.cs:18`, `MainLayoutTests.cs:19`, `MyImagesTests.cs:31`, `VulnerabilityFindingsTableTests.cs:383-416` | read | confirmed |
| 8 | `MyImagesRenderTests.MyImagesRenderPanelTitleIsUserNameOrFallback` covers every row of the two reflection tests | `MyImagesRenderTests.cs:78-83` | confirmed |
| 9 | Dashboard render tests assert only the Observed Images cell's `href` | `DashboardRenderTests.cs:851` | confirmed |
| 10 | Layout render tests cover only both-credentials-set and none | `MainLayoutRenderTests.cs:139-175` | confirmed |
| 11 | `docs/UNIT_TESTS.md:316-319` endorses reflection with `MyImagesTests.cs` as reference | read | confirmed |
| 12 | The tab-in-scheme and protocol-relative forms are rejected by `Uri.TryCreate` on Linux | to verify: AC1/AC2 rows, Tester, step 6 | unverified |

## Acceptance criteria

- AC1: The Vulnerabilities page, rendered with the real `ApplicationViewService` over an InMemory database holding a
  finding whose reference URL is one of the forms below, shows the advisory id as plain text with no anchor in the
  Advisory cell; with `https://nvd.nist.gov/vuln/detail/CVE-2026-2401` it shows a link with that `href`.
- AC2: The same for the findings table of `ObservedImageDetail`.
- AC3: Every dashboard inventory cell links to its overview route (`/my-images`, `/observed-images`,
  `/runtime-containers`, `/docker-instances`, `/base-images`), asserted on the rendered `href`; `DashboardTests.cs` is deleted.
- AC4: The layout's header navigation shows `My Images` only when both `UserName` and `Pat` are non-blank, for every
  row of the deleted `MainLayoutTests.cs`; that file is deleted.
- AC5: `MyImagesTests` has no reflection (its two helper tests deleted; fact 8).
- AC6: `VulnerabilityFindingsTableTests` drives search, `Show resolved` and `Fix available` through the rendered
  controls and asserts rendered row ids; no `System.Reflection` remains in it.
- AC7: `docs/UNIT_TESTS.md` says components are tested through rendered markup, not reflection into private members.

Hostile forms (AC1, AC2): `javascript:alert(1)`, `JavaScript:alert(1)`, ` javascript:alert(1)` (leading space),
`java` U+0009 `script:alert(1)`, `data:text/html,<script>alert(1)</script>`, `vbscript:msgbox(1)`,
`//evil.example/x`, `/relative/path`, `file:///etc/passwd`. The tab row asserts its input contains U+0009, so a lost
escape fails. A hostile row that renders an anchor is a production defect: report it to the Lead, do not adapt the test.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `VulnerabilitiesRenderUnsafeReferenceUrlShowsPlainIdentifier` (DataRow per form), `VulnerabilitiesRenderHttpsReferenceUrlShowsLink` | `VulnerabilitiesRenderTests.cs` |
| AC2 | `ObservedImageDetailRenderUnsafeReferenceUrlShowsPlainIdentifier` (DataRow per form), `ObservedImageDetailRenderHttpsReferenceUrlShowsLink` | `ObservedImageDetailRenderTests.cs` |
| AC3 | `DashboardInventoryCellLinksToItsOverviewRoute` (DataRow per label) | `DashboardRenderTests.cs` |
| AC4 | `MainLayoutShowsMyImagesOnlyWithBothCredentials` (DataRows of the deleted file) | `MainLayoutRenderTests.cs` |
| AC5 | check: `grep -n Reflection MyImagesTests.cs` empty; fact 8's test passes | `MyImagesTests.cs` |
| AC6 | `VulnerabilityFindingsTableFilterAppliesSearchAndResolvedToggle`, `VulnerabilityFindingsTableWithFixableFindingsShowsToggleAndFilters`, `VulnerabilityFindingsTableShowResolvedRendersOptionalDetailsAndResolvedFindings` (rewritten) | `VulnerabilityFindingsTableTests.cs` |
| AC7 | check: Reviewer reads the paragraph | `docs/UNIT_TESTS.md` |

## Approach

- AC1/AC2 seed one image version, an observed image and one active finding through `ImageCatalogRepository` as the
  service tests at fact 3 do, in one shared helper `Helper/AdvisoryReferenceTestData.cs` (static `SeedAsync(dbContext,
  referenceUrl)` returning the observed image id), used by both test classes.
- AC4 waits for the `Observed Images` entry before asserting on `My Images`.
- AC6: the search-input, switch and row-id helpers now private in `VulnerabilityFindingsTablePagingTests.cs:386-420`
  move to `Helper/VulnerabilityFindingsTableDriver.cs`, used by both table test classes. `…GetFilteredFindingsAppliesFixableFilter`
  is deleted, its assertion folded into the rewritten `…ShowsToggleAndFilters` (row ids `["CVE-2026-0001"]`).
- Deleting `DashboardTests.cs` leaves the throw arm of `Dashboard.GetMetricNavigationTarget` uncovered (one line).
- Kept: `RuntimeContainerDetailTests.cs:1880` (structural check), `NavMenuTests.cs:275` (framework internals).

Early draft PR: no

## Signatures (for the Dev's skeleton)

None: no production API changes; the test helpers are described in *Approach*.

## Test files

`VulnerabilitiesRenderTests.cs`, `ObservedImageDetailRenderTests.cs`, `DashboardRenderTests.cs`,
`MainLayoutRenderTests.cs`, `MyImagesTests.cs`, `VulnerabilityFindingsTableTests.cs`,
`VulnerabilityFindingsTablePagingTests.cs` (adapted to the driver, Tester); deleted: `DashboardTests.cs`, `MainLayoutTests.cs`.

Files no unit test can cover: none.

## Areas

none (no change in behavior; the http/https rule stands in `docs/areas/list-pages.md:119`).

## Documentation updates

- `docs/UNIT_TESTS.md` (Tester): lines 316-319 replaced as AC7 says.

## Architecture check

None touched.

## Security considerations

- [x] no limits.
- [x] none.

## Decision records

- none: no decision beyond the obvious fix

## Out of scope / follow-ups

F-035, F-036 (met); reflection in non-UI tests.
