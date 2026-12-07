# Plan: Dashboard advisory query reads every active finding on each load

Source: Issue #642
Tier: trivial — a test of existing behavior, a helper extraction without behavior or control-flow change (pinned by existing tests), area lines and a decision record.
Security areas touched: none

## Problem / root cause

The dashboard's second query (`DashboardVulnerabilityQuery.cs:23-24`, `lower("AdvisoryId") = ANY(@ids)`) reads the
findings table on every load. The read is inherent (AC4, `measurements.md`, decision 0097): the running versions' ids
match 91.5 % of the active findings, and the planner scans even with a matching partial index; no index is added.
What remains: the missing service test of the case merge and the duplicated item builders.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 6 | No service test covers two spellings on two image versions | `ApplicationViewServiceDashboardTests.cs:416` | confirmed |
| 7 | `CreateDashboardVulnerabilityItem` (`ApplicationViewService.cs:487`) repeats the representative finding and maxima of `CreateVulnerabilityOverviewItem` (line 1283) | read | confirmed |
| 9 | PostgreSQL uses a partial index on `lower("AdvisoryId") WHERE "IsActive"` on live-set data | `measurements.md`: Seq Scan with and without, equal shared buffers | refuted |

## Acceptance criteria

- AC1: An advisory found as `CVE-1` and `cve-1` on two running image versions and as `Cve-1` on one no container
  runs appears on the dashboard once, with the spelling of its highest-severity finding, the maxima and unions of all
  three, the running versions' container sum, counted once in the severity summary (data below).
- AC3: Both item builders take their shared values from one helper; the existing tests of both
  (`ApplicationViewServiceDashboardTests`, `ApplicationViewServiceVulnerabilityOverviewTests`) stay unchanged and green.
- AC4: The query is measured without and with a partial index on `lower("AdvisoryId") WHERE "IsActive"` on PostgreSQL
  with live-set data: the result in `measurements.md`, decision 0097 and the PR description.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `ApplicationViewServiceDashboardVulnerabilitiesMergeAdvisorySpellingsAcrossImageVersionsAsync` (passes today; step 6) | `src/Tests/DockerUpdateGuard.Tests/ApplicationViewServiceDashboardTests.cs` |
| AC3 | check: the Reviewer reads both builders in the diff; the existing tests of AC3 run unchanged in step 7 | — |
| AC4 | manual: done (`measurements.md`); the Reviewer checks 0097 carries its figures | — |

AC1 data: `CVE-1` Medium, CVSS 5.0, `libA`, fixed `1.0` on version A (1 container); `cve-1` High, 7.5, `libB`, fixed
`2.0` on version B (2 containers); `Cve-1` Low, 9.0, `libC`, no fix on version C (no container). Expected: item
`cve-1`, `High`, 9.0, `[libA, libB, libC]`, `[1.0, 2.0]`, 3; `HighCount` 1, `TotalCount` 1.

## Approach

New `internal sealed class AdvisorySummaryData` (`src/DockerUpdateGuard/UI/AdvisorySummaryData.cs`) and a private
static `SummarizeAdvisoryFindings` in `ApplicationViewService` (region *Static methods*) holding the
representative-finding ordering, both maxima, `SelectAffectedPackages`, `SelectFixedVersions` and
`CountAffectedContainers`. Both builders keep their signatures; the overview still adds title, reference URL and
affected images. Query, orderings and output unchanged. Steps 4 and 5 skipped (tier); the Tester writes AC1 in step 6.

## Options considered

In decision 0097.

## Signatures (for the Dev's skeleton)

- `internal sealed class AdvisorySummaryData` with `public required VulnerabilityFinding RepresentativeFinding { get; init; }`,
  `public VulnerabilitySeverity Severity { get; init; }`, `public decimal? CvssScore { get; init; }`,
  `public IReadOnlyList<string> AffectedPackages { get; init; } = [];`, `public IReadOnlyList<string> FixedVersions { get; init; } = [];`,
  `public int AffectedContainerCount { get; init; }`.
- private static `SummarizeAdvisoryFindings(IGrouping<string, VulnerabilityFinding> advisoryGroup, Dictionary<Guid, int> containerCountsByImageVersion)`
  returning `AdvisorySummaryData`.

## Test files

`ApplicationViewServiceDashboardTests.cs` only; no existing call site changes; no file without unit tests.

## Areas

- `docs/areas/list-pages.md (+32 words)`, Dev: under *Table* of the Vulnerabilities page, first bullet: one row stands
  for all active findings whose ids differ only in letter case, shows the id of its highest-severity (then score)
  finding and the values of all of them.
- `docs/areas/web-ui.md (+12 words)`, Dev: 0097 under *Related decisions*.

## Documentation updates

- The *Areas* lines. `docs/ARCHITECTURE.md`: no change; no changelog file, the PR carries its release-notes label.
- PR description (orchestrator, step 10): the issue's second criterion and its index-restricted query are not met,
  no query or index changed, because the running versions' ids match 91.5 % of the active findings and PostgreSQL
  scans even with a matching partial index, while exact matching would drop findings a row shows (0080); the AC4
  figures (both sizes, medians, PostgreSQL 16.15, shipped 18); "before" and "after" are one query; a link to 0097
  and its way to revisit. With that the PR closes #642.

## Architecture check

Layering holds; no guarantee in `.squad/project.md` is touched.

## Decision records

- `docs/decisions/0097-the-dashboards-advisory-lookup-gets-no-index.md` (Proposed)

## Challenge

- **Major — the measurement data was unrealistic** (active findings sit only on live versions, so the running set's
  ids match most of them; dataset S could pass while the index helps no installation). Accepted: fact 13 confirms it
  (`DeactivateStaleFindingsAsync`, cleanup). The datasets S and O are replaced by data built from the live set, the
  match share is reported, the measurement moves before the skeleton, and the *Gate* states what happens when the
  planner does not use the index: `Update8` is dropped and 0097 records why, with option 3 escalated as a product
  decision only above the stated time.
- **Minor — the PR description must state the replaced criterion and why.** Accepted: a line under *Documentation
  updates* (PR description).

## Out of scope / follow-ups

- Proposed issue "[UI] An advisory's shown spelling and title depend on row order when findings tie": add a
  tie-break (advisory id, ordinal) after severity and CVSS score to the representative finding.
- #27 and #28 stay separate, as the issue says.

## Amendments

| Criterion | Change | Reason | Step | Decided by |
| --------- | ------ | ------ | ---- | ---------- |
| AC2 | dropped: `Update8`, its tests, the ARCHITECTURE.md note | measurement gate failed (`measurements.md`) | 4 | Lead |
| AC4 | gate sentence replaced by the result in 0097 and the PR | the gate decided: no index | 4 | Lead |