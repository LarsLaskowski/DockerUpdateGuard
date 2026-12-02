# Plan: Record 0083 no longer says ResourceUsageChartBuilder stays until 8/9

Source: Issue #614
Tier: trivial — the only edit is to an unreleased decision record under `docs/decisions/`, which the `docs` tier excludes; no code, behavior or control flow changes.
Security areas touched: none

## Problem / root cause

The last *Consequences* bullet of
[0083](../../docs/decisions/0083-resource-histories-are-drawn-as-svg-sparklines-from-one-shared-path-builder.md) says
`ResourceUsageChartBuilder` stays for the Docker Instances page until 8/9, but 8/9 (#612, commit `3cd5dab`) deleted
the builder and its tests, and the Docker Instances page draws its histories with the shared chart.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | `ResourceUsageChartBuilder` no longer exists | `grep -rn ResourceUsageChartBuilder` on the tree at `b5db59f`: only the record; `git show --stat 3cd5dab` deletes `UI/ResourceUsageChartBuilder.cs` and `ResourceUsageChartBuilderTests.cs` | confirmed |
| 2 | The Docker Instances page draws its histories with the shared chart | `Components/Pages/DockerInstances.razor` uses `ResourceUsageCells`, whose `ResourceUsageCells.razor:5,10,15` render `ResourceHistoryChart` | confirmed |
| 3 | No page uses MudBlazor's line chart any more | `grep -rln "MudChart\|ChartSeries" src`: no hit | confirmed |
| 4 | Record 0083 is unreleased, so it is edited in place | added by `6d0ff4f`; `git tag --contains 6d0ff4f` after `git fetch --tags`: none (latest tag `v1.3.9`) | confirmed |

## Acceptance criteria

- AC1: The *Consequences* of record 0083 no longer state that `ResourceUsageChartBuilder` stays until 8/9; they state
  that the Docker Instances page draws its histories with the same chart and the builder is gone.
- AC2: Record 0083 keeps its status `Accepted`, its index row is unchanged, and `decision-check.py` passes.

## Verification without tests

- AC1: check: the Reviewer reads the record's diff against facts 1–3 (step 8).
- AC2: check: `decision-check.py` in the step-7 stamp (`config-check.py`); the index row in `docs/decisions/README.md` is untouched.

## Approach

Done by the Lead in this step (records are the Lead's): the last *Consequences* bullet of 0083 now reads
"The Docker Instances page draws its histories with the same chart, so no page uses MudBlazor's line chart and
`ResourceUsageChartBuilder` is gone." *Context* ("the Docker Instances page will use the same chart (8/9)") stays: it
describes the situation when the decision was taken, and the new consequence records the outcome. No Dev or Tester
work remains; step 6 has nothing to build.

Early draft PR: no

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| — | `docs/decisions/0083-resource-histories-are-drawn-as-svg-sparklines-from-one-shared-path-builder.md` | last consequence rewritten (done) |

## Signatures (for the Dev's skeleton)

None: no API changes.

## Test files

None. Existing test call sites affected: none. Files no unit test can cover: none.

## Areas

None (no change in behavior); `docs/areas/detail-pages.md` already describes the charts as built.

## Documentation updates

None beyond the record edit above. Sweep: `grep -rn "ResourceUsageChartBuilder\|8/9" docs/areas docs/ARCHITECTURE.md`
finds nothing; no changelog entry, the change is not user-visible.

## Architecture check

No guarantee of `docs/ARCHITECTURE.md` or `.squad/project.md` is touched.

## Security considerations

- [x] No limits.
- [x] No exceptions: no code changes.

## Decision records

- `docs/decisions/0083-resource-histories-are-drawn-as-svg-sparklines-from-one-shared-path-builder.md` (Accepted,
  unreleased) — edited in place; no new record.

## Out of scope / follow-ups

None.
