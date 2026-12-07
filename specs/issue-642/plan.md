# Plan: Dashboard advisory query reads every active finding on each load

Source: Issue #642
Tier: standard — a schema change (a new migration with an index) and a refactoring of the advisory item builders; no behavior a user sees changes and no security control is touched.
Security areas touched: Database and migrations (a new migration `Update8` in `src/DockerUpdateGuard.Data/Migrations/`; the query stays parameterized and unchanged)

## Problem / root cause

`DashboardVulnerabilityQuery.CreateAdvisoryFindingsQuery` (`src/DockerUpdateGuard/UI/DashboardVulnerabilityQuery.cs:23-24`)
filters `IsActive AND lower("AdvisoryId") = ANY(@ids)`. No index of `VulnerabilityFindings` starts with `AdvisoryId`
and none holds `lower("AdvisoryId")`, so PostgreSQL reads the whole table on every dashboard load
(`ApplicationViewService.LoadDashboardVulnerabilitiesAsync`, line 1989). The case-insensitive lookup itself is
required: a row takes its values from all active findings of the advisory, also of image versions no container runs
(decision 0080, *Consequences*; test `ApplicationViewServiceDashboardVulnerabilitiesTakeValuesFromAllActiveFindingsAsync`),
and advisory ids are stored as the providers report them (`TrivyVulnerabilityProvider.cs:115`,
`DockerScoutVulnerabilityProvider.cs:193`, `VulnerabilityEnrichmentService.cs:144`). The fix gives that exact lookup an
index; the query is not changed.

Related, out of scope: the builders' representative finding (`OrderByDescending(Severity).ThenByDescending(Cvss).First()`)
has no tie-break, so with two findings of equal severity and score the shown spelling (and on the Vulnerabilities page
the title and reference URL) depends on the database's row order (*Out of scope*).

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | The second query applies `lower()` to the column and matches with `= ANY` | `DashboardVulnerabilityQuery.cs:23-24`; `DashboardVulnerabilityQueryTests` asserts `lower(` and `= ANY` in `ToQueryString()` | confirmed |
| 2 | "The only index on the findings table is the unique `(ImageVersionId, AdvisoryId, …)`" | `DockerUpdateGuardDbContextModelSnapshot.cs` (VulnerabilityFinding): indexes on `ResolvedByScanRunId`, `ScanRunId`, unique `(ImageVersionId, AdvisoryId, AffectedPackage)` filtered `"IsActive"`, `(ImageVersionId, Severity, IsActive)`; in detail; the point holds: no index starts with `AdvisoryId` or holds `lower("AdvisoryId")` | refuted |
| 3 | An exact, case-sensitive `AdvisoryId = ANY(@ids)` (the issue's example) could use an existing index | `AdvisoryId` is the second column of the only index holding it; it needs a new index too | refuted |
| 4 | Narrowing to the loaded image versions or to the exact ids keeps the results | 0080 *Consequences*; `ApplicationViewServiceDashboardTests.cs` (test of finding values from a retired image version); a differently spelled finding on a non-running version would be dropped by exact matching | refuted |
| 5 | The dashboard reloads on every refresh signal, broadcast to all sessions | `DashboardRefreshState` registered as singleton (`ServiceCollectionExtensions.cs:162`), `Dashboard.razor.cs:147,175` | confirmed |
| 6 | No service test covers two spellings on two image versions; the "cve-4" test has one finding | `ApplicationViewServiceDashboardTests.cs:416` | confirmed |
| 7 | `CreateDashboardVulnerabilityItem` (`ApplicationViewService.cs:487`) repeats the representative finding and the severity/CVSS maxima of `CreateVulnerabilityOverviewItem` (line 1283) | read | confirmed |
| 8 | Npgsql EF Core cannot model an expression index, so it is created by `migrationBuilder.Sql` and the model snapshot stays unchanged | to verify: the Dev, step 4, checks Npgsql EF Core 11.0.0 for a modelled expression index (none known; no migration here uses raw SQL yet); one found is reported before use, the Lead decides | unverified |
| 9 | PostgreSQL uses a partial btree index on `lower("AdvisoryId")` `WHERE "IsActive"` for `v."IsActive" AND lower(v."AdvisoryId") = ANY (@ids)` on realistic data, where the running set's ids match most active findings (fact 13) | to verify: the Dev, step 4, before the skeleton, *Measurement* below; refuted, the gate in *Measurement* applies | unverified |
| 10 | Migrations are excluded from the coverage measure | `COVERAGE_EXCLUDES` in `squad_settings.py`; `sonar.coverage.exclusions` in `ci.yml:81` | confirmed |
| 11 | The release does not contain PR #594 (0080 is unreleased, but this plan does not edit it) | `git merge-base --is-ancestor 00b46ef v1.3.9` → not an ancestor | confirmed |
| 12 | The shipped database is PostgreSQL 18 (`docs/docker-compose.*.yml`); the session has PostgreSQL 16 (cluster `16 main`, down) | read; `pg_lsclusters`; the measurement names its version | confirmed |
| 13 | Active findings sit only on live image versions (running, current version of an observed image, direct base image of either): a full refresh deactivates the others, cleanup deletes them | `VulnerabilityEnrichmentService.DeactivateStaleFindingsAsync` (`VulnerabilityEnrichmentService.cs:480-506`); `ScanCleanupBackgroundService`; `scan-engine.md` *Live images* | confirmed |

## Acceptance criteria

- AC1: An advisory found as `CVE-1` on one running image version, as `cve-1` on a second running image version and as
  `Cve-1` on an image version no container runs appears on the dashboard once: `VulnerabilityCount` 1, one item whose
  `AdvisoryId` is the spelling of its highest-severity finding, `Severity` and `CvssScore` the maxima of all three,
  `AffectedPackages` and `FixedVersions` the union of all three, `AffectedContainerCount` the sum of the containers of
  the two running versions, and a severity summary that counts it once.
- AC2: The id comparison of the dashboard's advisory query is the expression an index of `Update8` holds: the query's
  SQL compares `lower(<alias>."AdvisoryId")` with the id list and filters `"IsActive"`, and `Update8.Up` creates a
  btree index on `"VulnerabilityFindings" (lower("AdvisoryId")) WHERE "IsActive"`; `Update8.Down` drops it.
- AC3: `CreateDashboardVulnerabilityItem` and `CreateVulnerabilityOverviewItem` take the representative finding,
  severity, CVSS score, packages, fixed versions and container count from one shared helper; the existing tests of
  both (`ApplicationViewServiceDashboardTests`, `ApplicationViewServiceVulnerabilityOverviewTests`) stay unchanged and
  green.
- AC4: The query is measured without and with the index on PostgreSQL with realistic data built from the live set
  (*Measurement*): the result, with the share of active findings the running set's ids match, in `measurements.md`
  and summarized in the PR description. The index stays only when the planner uses it on that data with fewer shared
  buffers than without it (the gate in *Measurement*).


## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `ApplicationViewServiceDashboardVulnerabilitiesMergeAdvisorySpellingsAcrossImageVersionsAsync` (passes on today's code: deferred to step 6, written in the Tester's coverage pass) | `src/Tests/DockerUpdateGuard.Tests/ApplicationViewServiceDashboardTests.cs` |
| AC2 | `DashboardVulnerabilityQueryAdvisoryFindingsQueryComparesTheExpressionOfTheUpdate8Index`; `Update8UpCreatesPartialIndexOnLowerCaseAdvisoryId`; `Update8DownDropsTheIndex` | `src/Tests/DockerUpdateGuard.Tests/DashboardVulnerabilityQueryTests.cs`; `src/Tests/DockerUpdateGuard.Data.Tests/Update8MigrationTests.cs` |
| AC3 | check: the Reviewer reads both builders in the diff; the existing tests of AC3 run unchanged in step 7 | — |
| AC4 | manual: the Reviewer checks in its round the measurement the Dev ran in step 4 before the skeleton (*Measurement*), whose reported output the orchestrator writes verbatim to `specs/issue-642/measurements.md` | — |

AC1 data: `CVE-1` Medium, CVSS 5.0, `libA`, fixed `1.0` on version A (1 container); `cve-1` High, 7.5, `libB`, fixed
`2.0` on version B (2 containers); `Cve-1` Low, 9.0, `libC`, no fix on version C (no container). Expected: item
`cve-1`, `High`, 9.0, `[libA, libB, libC]`, `[1.0, 2.0]`, 3; `HighCount` 1, `TotalCount` 1.

AC2: the migration tests read `new Update8 { ActiveProvider = "Npgsql.EntityFrameworkCore.PostgreSQL" }.UpOperations`
/ `DownOperations` as `Update7MigrationTests` does (one `SqlOperation` each). The query test builds the SQL as the
existing Npgsql test does (`ToQueryString()`, no connection) and asserts that the expression compared with `= ANY`
is `lower(` + the table alias + `."AdvisoryId")` and that the `Update8` index SQL holds `lower("AdvisoryId")` with
`WHERE "IsActive"`. Both fail on the skeleton (its `Up`/`Down` throw).

## Approach

1. **Migration `Update8`** (only after the *Gate* below passed) (`src/DockerUpdateGuard.Data/Migrations/Update8.cs` and `Update8.Designer.cs`, file names
   without timestamp, attribute `[Migration("20261207120000_Update8")]`). `Up`:
   `migrationBuilder.Sql("CREATE INDEX \"IX_VulnerabilityFindings_AdvisoryId_Lower\" ON \"VulnerabilityFindings\" (lower(\"AdvisoryId\")) WHERE \"IsActive\";")`;
   `Down`: `DROP INDEX "IX_VulnerabilityFindings_AdvisoryId_Lower";`. Not `CONCURRENTLY` (migrations run in a
   transaction under the migration lock, decision 0032/0033). The Designer's `BuildTargetModel` is the model of
   `Update7.Designer.cs` unchanged; `DockerUpdateGuardDbContextModelSnapshot.cs` and the entity configuration are
   not touched. The SQL is also valid on SQLite (expression and partial indexes), the provider of the migrator tests.
2. **Query unchanged.** `DashboardVulnerabilityQuery`, its XML doc and the CA1304/CA1311 suppressions in
   `src/GlobalSuppressions.cs` stay; the Dev extends the method's summary by "served by the partial index on the
   lower-cased advisory id (`Update8`)".
3. **Shared helper.** New `internal sealed class AdvisorySummaryData` (`src/DockerUpdateGuard/UI/AdvisorySummaryData.cs`)
   and a private static `SummarizeAdvisoryFindings` in `ApplicationViewService` (region *Static methods*), which holds
   the representative-finding ordering, `Max(Severity)`, `Max(CvssScore)`, `SelectAffectedPackages`,
   `SelectFixedVersions` and `CountAffectedContainers`. `CreateDashboardVulnerabilityItem` and
   `CreateVulnerabilityOverviewItem` keep their signatures and copy from it (`Severity.ToString()`); the overview
   still adds title, reference URL and affected images from the summary's representative finding. The orderings in
   `LoadDashboardVulnerabilitiesAsync` and `GetVulnerabilityOverviewCoreAsync` stay as they are.
4. No user-visible output changes.

**Measurement (AC4)**, Dev, in step 4 **before the skeleton**, so the gate decides before any `Update8` code or test
exists. On the session's PostgreSQL 16 (`pg_ctlcluster 16 main start`, or `initdb` as user `postgres` into the
scratchpad), a scratch database with the schema of the migrations up to `Update7` (a scratch program outside the
repository calling `IMigrator.MigrateAsync`); "with the index" is the `CREATE INDEX` statement of *Approach* 1 run by
hand. Data from one SQL script with `generate_series` and a fixed seed (`setseed`), modelled on the live set (fact 13):

- 30 repositories; 45 running image versions with 60 containers, about 150 active findings each;
- 15 direct base images, each the base of about 3 running versions, about 60 active findings each, 90 % of their
  advisories also on their children;
- 15 current versions of observed own images that are newer than their running version, 80 % of their advisories
  shared with it; 10 manual observed images whose current version no container runs, 30 % of their advisories in the
  shared pool;
- inactive findings retained within `RetainScanRunsDays`: as many as the active ones, spread over the same versions
  and image versions that left the fleet;
- about 2 % of the ids stored lower-case. A second size scales every count by 4.

Per size and state: `ANALYZE`, then `EXPLAIN (ANALYZE, BUFFERS)` of the SQL `ToQueryString()` prints, with the
lower-cased distinct ids of the running versions as array, five runs. Report the share of active findings these ids
match, the plan's scan node, shared buffers hit/read, the median execution time and the PostgreSQL version.

**Gate.** The index (*Approach* 1, AC2, its tests and documentation) is built only when the plan with it scans the new
index and reads fewer shared buffers than without it on both sizes. Otherwise the result goes to the Lead (mode
`decide`) before step 4 continues, and my decision then is: `Update8`, AC2 and its tests are dropped (amendment), AC1,
AC3 and AC4 stay, and 0097 is rewritten to record that no index is added because the running set's ids match most
active findings, with the measured figures; reading those findings is inherent to 0080's rule, so restricting the
rows further (option 3 of 0097) is escalated to the Product Manager as a product decision only when the measured median
on the larger size exceeds 100 ms, otherwise named in the record as the way to revisit it.

Early draft PR: no

## Options considered

The options and why each lost are in decision 0097: exact case-sensitive ids (drops other spellings on non-running
versions; needs a new index anyway), only the running image versions (changes 0080's rows: product decision), a stored
generated lower-case column (InMemory service tests do not compute it), a case-insensitive collation (changes the
unique index's meaning; the migration can fail on existing data), a shared per-signal dashboard cache (each read still
scans). The issue's criterion "no `lower()` on the column" is replaced by AC2: the `lower()` stays and is indexed.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard.Data | `Migrations/Update8.cs`, `Migrations/Update8.Designer.cs` | new |
| DockerUpdateGuard | `UI/AdvisorySummaryData.cs` | new |
| DockerUpdateGuard | `UI/ApplicationViewService.cs` | `SummarizeAdvisoryFindings` added; the two builders use it |
| DockerUpdateGuard | `UI/DashboardVulnerabilityQuery.cs` | summary sentence only |

## Signatures (for the Dev's skeleton)

- `public partial class Update8 : Migration` with `protected override void Up(MigrationBuilder migrationBuilder)` and
  `protected override void Down(MigrationBuilder migrationBuilder)` in region `Migration`, as `Update7`.
- `internal sealed class AdvisorySummaryData` with `public required VulnerabilityFinding RepresentativeFinding { get; init; }`,
  `public VulnerabilitySeverity Severity { get; init; }`, `public decimal? CvssScore { get; init; }`,
  `public IReadOnlyList<string> AffectedPackages { get; init; } = [];`, `public IReadOnlyList<string> FixedVersions { get; init; } = [];`,
  `public int AffectedContainerCount { get; init; }`.

The private helper `SummarizeAdvisoryFindings(IGrouping<string, VulnerabilityFinding> advisoryGroup, Dictionary<Guid, int> containerCountsByImageVersion)`,
returning `AdvisorySummaryData`, is written in step 6 (*Approach* 3); no test calls it. The skeleton holds nothing for
real.

## Test files

`src/Tests/DockerUpdateGuard.Tests/ApplicationViewServiceDashboardTests.cs`,
`src/Tests/DockerUpdateGuard.Tests/DashboardVulnerabilityQueryTests.cs`,
`src/Tests/DockerUpdateGuard.Data.Tests/Update8MigrationTests.cs` (new).

Existing test code that calls a changed signature: none (no public or internal signature changes; the existing
`DashboardVulnerabilityQueryAdvisoryFindingsQueryTranslatesOnNpgsqlWithLowerCaseMatchAsync` stays valid).

Files of the change no unit test can cover: none beyond the migrations, already excluded (fact 10).

## Areas

- `docs/areas/list-pages.md (+32 words)`: under *Table* of the Vulnerabilities page, before the first bullet: one row
  stands for all active findings whose advisory ids differ only in letter case; it shows the id of its finding with
  the highest severity, then score, and the values of all of them. The dashboard's row already takes its values "as
  the Vulnerabilities page shows them" (`web-ui.md`, *Dashboard*), which is why the sentence is not repeated there;
  `web-ui.md` stays untouched (4,972 words, near `AREA_MAX_WORDS`). Behavior exists today and was undocumented; AC1
  pins it on the dashboard.

## Documentation updates

- `docs/areas/list-pages.md` — the bullet above, and decision 0097 under *Related decisions* (Dev).
- `docs/ARCHITECTURE.md` §5.3 *Migrations* — `Update7` → `Update8` as the latest, plus one sentence: `Update8` creates
  an index the EF Core model does not hold (raw SQL), linking 0097 (Dev).
- Sweep: no area document or `ARCHITECTURE.md` lists the findings' indexes; `vulnerabilities.md` *Stored lengths* and
  the data-layer entity table are unaffected. `README.md`: no configuration change. No changelog file exists; the PR
  carries its release-notes label (`CONTRIBUTING.md`).
- PR description (orchestrator, step 10): it states that the issue's criterion "no `lower()` on the column" is
  replaced by AC2 (the `lower()` stays and is indexed), because exact matching would drop the findings of another
  spelling on live image versions no container runs, whose values a row shows (decision 0080), and it gives the
  measured figures of AC4; after the gate's other outcome it says that no index was added and why.

## Architecture check

Layering holds: the migration lives in `.Data`, the helper in the host's `UI`. Migrations stay serialized under the
lock and run under `MigrationCommandTimeoutSeconds` (0032, 0033); an index build on the findings table is one
statement. The catalog write path and the other guarantees in `.squad/project.md` are untouched.

## Security considerations

- [x] No limits.
- [x] Exceptions that reach a user: none new; a failing `Update8` fails startup like any migration (Hosting, *Startup
  sequence*), with the migrator's fixed log message.

## Decision records

- `docs/decisions/0097-the-dashboards-advisory-lookup-is-served-by-an-index-on-the-lower-cased-advisory-id.md` (Proposed)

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

- Proposed issue "[UI] An advisory's shown spelling and title depend on row order when findings tie": the
  representative finding of both builders has no tie-break after severity and CVSS score; add one (e.g. advisory id,
  ordinal) so the dashboard and the Vulnerabilities page show the same spelling, title and reference URL on every load.
- #27 (N+1 queries) and #28 (test database fidelity) stay separate, as the issue says.