# 0083: Resource histories are drawn as SVG sparklines from one shared path builder

- **Status:** Accepted
- **Date:** 2026-11-30
- **Area:** Web UI
- **Source:** Issue #456, Issue #644
- **Supersedes:** —

## Context

The flat refresh (#450) draws the 24-hour resource histories of a container as small charts without axes, 72 px high,
with a constant 1.5 px stroke and an area fill in the chart tokens (#456); the Docker Instances page will use the same
chart (8/9). The detail page drew them with MudBlazor's line chart (axes, labels, 280 px). The Runtime Containers list
already draws trends of the latest samples as inline SVG paths, built by a private method of that page that places one
sample at mid-height and a series of equal values at the bottom edge. Drawn at mid-height, a series of zeros (an idle
container's CPU) looked half busy (#644).

## Options considered

1. **One SVG chart component over a path builder shared with the list's sparklines** — the component and the list
   draw from the same code; MudBlazor's chart is not involved. The list's flat line of equal values moves from the
   bottom edge to mid-height.
2. **MudBlazor's line chart with axes, labels and legend switched off** — keeps one chart library, but its stroke
   scales with the drawing, its area fill and colors do not follow the chart tokens without overriding its generated
   markup, and its rendering would need a probe at 72 px.
3. **A new SVG component with its own path code beside the list's** — leaves the list untouched, but duplicates the
   path logic, which the quality gate's duplication condition on new code reports.
4. **A series of zeros on the bottom line, any other series of equal values at mid-height** (chosen for the flat
   line, #644) — an idle series reads as idle, and a constant load keeps reading as present.
5. **Every series of equal values on the bottom line**, as the list drew it before — a constant non-zero load would
   look like no load.
6. **A value range that starts at zero for every series** — puts a series of zeros at the bottom without a special
   case, but flattens a series that varies far above zero and gives up the series' own scales.

## Decision

Resource histories are drawn as SVG paths by a shared chart component in `Components/Common`, whose paths come from
one path builder that the Runtime Containers list uses too. One sample and a series of equal values are drawn as a
flat line at mid-height, except a series of zeros, which lies on the bottom line; the scale is set by the caller, so a
chart can draw two series on one scale. The resulting
behavior is stated where the pages that show it are described ([Detail pages](../areas/detail-pages.md)).

## Consequences

- The list's sparklines and the detail charts change together; a series of equal non-zero values on the list now sits
  at mid-height instead of the bottom edge, and a series of zeros stays at the bottom.
- No axes: the period's range is a text line under each chart instead of grid lines.
- The Docker Instances page draws its histories with the same chart, so no page uses MudBlazor's line chart and
  `ResourceUsageChartBuilder` is gone.
