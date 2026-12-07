# 0097: The dashboard's advisory lookup is served by an index on the lower-cased advisory id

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
none holds that expression, so PostgreSQL reads the whole table on every dashboard load, and every scan's refresh
signal reloads every open dashboard (#642). Advisory ids are stored as the providers report them, not normalized.

## Options considered

1. **A partial expression index on `lower("AdvisoryId")` over the active findings, created by raw SQL in a migration
   (chosen)** — the query and its results stay as they are; the index is outside the EF Core model, which cannot
   express it, so the model snapshot does not know it; every write of a finding maintains one more index entry.
2. **Match the exact ids found on the running image versions, case-sensitively, then merge in memory** (the issue's
   example) — drops the findings of another spelling on image versions no container runs, so a row could lose
   packages, fixed versions or its severity; it also needs a new index, because none starts with the advisory id.
3. **Read only the findings of the running image versions** (the issue's other example) — served by the existing
   index, but a row no longer shows the values of findings of image versions no container runs, which 0080 decided
   it does; a product decision.
4. **A stored generated column with the lower-cased id and an ordinary index on it** — modelled in EF Core and the SQL
   applies no function to the column, but the InMemory provider of the service tests does not compute generated
   columns, and the entity grows a column that only serves one query.
5. **A case-insensitive (nondeterministic) collation on the advisory id column** — an ordinary index then serves a
   plain comparison, but the unique index of the active findings would also start to treat two spellings in one
   image version as one, so the migration can fail on existing data.
6. **Compute the dashboard once per refresh signal and share it between sessions** — fewer reads with many open
   dashboards, but each read still scans the table, and the scoped view service gains shared state and staleness
   rules.

## Decision

Migration `Update8` creates a btree index on `lower("AdvisoryId")` restricted to the active findings by raw SQL; the
dashboard's query keeps comparing that expression with the lower-cased ids and merges the spellings in memory, so its
results do not change.

## Consequences

- Active findings sit only on live image versions, so the running versions' ids match most of them; the index is kept
  only because PostgreSQL uses it on data built from the live set, measured without and with it for #642. Had it not,
  no index would have been added and this record would say so.
- A later EF Core migration does not see the index: a change of the advisory id column or the table has to carry the
  index along by raw SQL, as `Update8` does.
- Revisiting this means either option 3 (a product decision about 0080) or normalizing the stored advisory ids.