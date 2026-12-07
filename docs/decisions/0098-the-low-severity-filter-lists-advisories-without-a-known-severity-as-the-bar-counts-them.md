# 0098: The Low severity filter lists advisories without a known severity, as the bar counts them

- **Status:** Proposed
- **Date:** 2026-12-07
- **Area:** List pages
- **Source:** Issue #643
- **Supersedes:** —

## Context

On the Vulnerabilities page the severity bar counts an advisory whose severity is not one of the four known ones as
low, as #457 asked ("an advisory of a severity other than the four counts as low"), and so does the bar on the
dashboard, which shares the component; the severity chip of such an advisory reads `Unknown` in the low tone
([Web UI](../areas/web-ui.md), [List pages](../areas/list-pages.md#vulnerabilities-page-header-and-panel)). The
*Severity* select compared the advisory's raw severity text with the option, so `Low` left those advisories out and
the legend could read `13 low` while `Low` listed 9 (#643).

## Options considered

1. **Filter like the bar (chosen)** — `Low` lists every advisory the bar counts as low; one rule for the bar, the chip
   tone and the filter, as #457 set it, and only the page's filter changes. A row under `Low` can read `Unknown`.
2. **Show unknown separately** — a neutral *unknown* segment and legend entry in the shared bar and an `Unknown`
   option. It reverses #457's rule on both pages that show the bar (the dashboard included), needs a fifth segment
   color that keeps the contrast steps of [0087](0087-colors-told-apart-differ-in-contrast-and-never-carry-the-meaning-alone.md)
   in both themes, and changes the assessment tone rule of Web UI with it; a product decision beyond this issue.
3. **Keep the filter, relabel the legend `low (incl. unknown)`** — explains the number but leaves a legend count no
   filter option reproduces, which is the defect, and lengthens a legend shared with the dashboard.

## Decision

The *Severity* select lists an advisory under the option of its severity as the bar counts it: a severity that does
not parse as critical, high, medium or low is listed under `Low`. The rule lives in one helper of
`VulnerabilityOverviewFormatter` that the page's filter calls.

## Consequences

- Each legend count equals the number of advisories its option lists, and the four options together list every
  advisory once.
- `Low` lists rows whose chip reads `Unknown`; the chip keeps telling the user the severity is not known.
- The unknown-as-low rule now stands in the bar (`SeverityBar`) and in the filter helper; a page test pins that they
  agree. Showing unknown separately later (option 2) changes both, the dashboard's bar and Web UI's tone rule
  included.