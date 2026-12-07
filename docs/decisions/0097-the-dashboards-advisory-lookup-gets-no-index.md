# 0097: The dashboard's advisory lookup gets no index

- **Status:** Proposed
- **Date:** 2026-12-07
- **Area:** Web UI
- **Source:** Issue #642
- **Supersedes:** —

## Context

The dashboard lists the advisories of running containers with the severity, score, packages and fixed versions of
all their active findings, also those of image versions no container runs, and treats advisory ids that differ only
in letter case as one advisory ([0080](0080-the-dashboard-counts-the-containers-advisories-and-own-images-it-lists.md),
[Web UI](../areas/web-ui.md#shared-display)). Its second query therefore compares `lower("AdvisoryId")` with the
lower-cased ids found on the running image versions. No index of the findings table starts with the advisory id and
none holds that expression, so PostgreSQL reads the table on every dashboard load, and every scan's refresh signal
reloads every open dashboard (#642). Advisory ids are stored as the providers report them, not normalized.

Active findings sit only on live image versions (running, current version of an observed image, direct base image of
either): a full refresh deactivates the others and cleanup deletes them. So the running versions' ids match most
active findings. For #642 the query was measured on PostgreSQL 16.15 (the shipped version is 18) with data built from
the live set, as many inactive findings as active ones, at two sizes, without and with a partial btree index on
`lower("AdvisoryId") WHERE "IsActive"`:

| | Size 1 | Size x4 |
| - | - | - |
| Active findings / matched by the ids | 10,899 / 9,973 (91.5 %) | 43,598 / 39,898 (91.5 %) |
| Plan, without and with the index | Seq Scan, shared hit 351 | Seq Scan, shared hit 1,407 |
| Median of five runs, without / with | 4.7 / 5.0 ms | 22.6 / 17.2 ms |

The planner did not use the index on either size; the timing differences are within the spread of the runs.

## Options considered

1. **A partial expression index on `lower("AdvisoryId")` over the active findings, created by raw SQL in a
   migration** — the query would stay unchanged, but the planner does not use the index when the ids match 91.5 % of
   the active findings, so every write of a finding would maintain an index no read uses, outside the EF Core model.
2. **Match the exact ids found on the running image versions, case-sensitively, then merge in memory** (the issue's
   example) — drops the findings of another spelling on image versions no container runs, so a row could lose
   packages, fixed versions or its severity; it needs a new index, and it would match the same share of rows.
3. **Read only the findings of the running image versions** (the issue's other example) — served by the existing
   index, but a row no longer shows the values of findings of image versions no container runs, which 0080 decided
   it does; a product decision.
4. **A stored generated column with the lower-cased id and an ordinary index on it** — the SQL applies no function to
   the column, but the InMemory provider of the service tests does not compute generated columns, and the index
   would meet the same match share as option 1.
5. **A case-insensitive (nondeterministic) collation on the advisory id column** — the unique index of the active
   findings would start to treat two spellings in one image version as one, so the migration can fail on existing
   data.
6. **Compute the dashboard once per refresh signal and share it between sessions** — fewer reads with many open
   dashboards, but the scoped view service gains shared state and staleness rules for a read that costs milliseconds.
7. **Keep the query and add no index (chosen)** — the results stay as they are and nothing is added to maintain; the
   table is read on every load, which the measurement shows costs some 20 ms at four times the modelled fleet.

## Decision

The dashboard's advisory query stays as it is — `lower("AdvisoryId")` compared with the lower-cased ids, the
spellings merged in memory — and no index or migration is added for it.

## Consequences

- The query reads the findings table by a sequential scan on every dashboard load, the inactive findings included;
  91.5 % of the active ones are rows the result needs, so an index would not spare the read.
- No migration carries an index outside the EF Core model.
- Revisit this when a measurement on the shipped PostgreSQL with data from a real fleet shows a median above 100 ms,
  or many open dashboards make the repeated reads count: option 3 (a product decision about 0080) narrows the read to
  the running versions' findings, option 6 reads less often; an index alone does not help while the running
  versions' ids match most active findings.