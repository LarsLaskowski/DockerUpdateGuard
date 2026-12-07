# Measurements: issue 642

Reported by the Dev in step 4 (before the skeleton). Scratch databases, generator (`gen.sql`), script and migrator
program were outside the repository.

## Setup

- PostgreSQL 16.15 (Ubuntu 16.15-0ubuntu0.24.04.1) on x86_64-pc-linux-gnu; the shipped version is 18.
- Schema migrated up to `Update7`; data from `gen.sql` (`setseed(0.42)`, `generate_series`), modelled on the live set.
- Query: `SELECT v."AdvisoryId", v."ImageVersionId", v."Severity", v."CvssScore", v."AffectedPackage", v."FixedVersion" FROM "VulnerabilityFindings" AS v WHERE v."IsActive" AND lower(v."AdvisoryId") = ANY (@ids)`
- With index: `CREATE INDEX "IX_VulnerabilityFindings_AdvisoryId_Lower" ON "VulnerabilityFindings" (lower("AdvisoryId")) WHERE "IsActive";` then `ANALYZE`.
- ids: the lower-cased distinct ids of the active findings of the running versions; five `EXPLAIN (ANALYZE, BUFFERS)` runs per state and size.

## Result

| | Size 1 | Size x4 |
|---|---|---|
| Distinct ids passed | 2,658 | 10,591 |
| Active findings | 10,899 | 43,598 |
| Matched by the ids | 9,973 | 39,898 |
| Match share | 91.5 % | 91.5 % |
| Plan without index | Seq Scan, shared hit=351 | Seq Scan, shared hit=1407 |
| Plan with index | Seq Scan, shared hit=351 | Seq Scan, shared hit=1407 |
| Execution times without (ms) | 5.060, 4.533, 4.693, 6.778, 4.498 | 28.680, 16.967, 24.718, 18.846, 22.578 |
| Median without | 4.693 ms | 22.578 ms |
| Execution times with (ms) | 4.645, 4.810, 4.955, 7.536, 7.228 | 17.202, 27.349, 16.933, 17.673, 16.978 |
| Median with | 4.955 ms | 17.202 ms |

Plan node (size 1, identical in all runs with and without the index):

```
Seq Scan on "VulnerabilityFindings" v  (cost=6.65..739.11 rows=10899 width=265) (actual time=0.095..4.2 rows=9973 loops=1)
  Filter: ("IsActive" AND (lower(("AdvisoryId")::text) = ANY (''::text[])))
  Rows Removed by Filter: 11825
  Buffers: shared hit=351
```

Size x4: same node, `cost=26.48..2959.41`, `rows=39898`, `Rows Removed by Filter: 47298`, `Buffers: shared hit=1407`.

The planner estimates the query returns nearly all active rows, so it prefers the sequential scan; the index is not
used on either size and shared buffers are equal. Gate of the plan: failed.
