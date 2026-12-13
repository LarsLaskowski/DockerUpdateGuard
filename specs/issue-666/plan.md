# Plan: Dashboard footer links, failed-scan line and inventory cells differ from the mockup

Source: Issue #666
Tier: trivial — stylesheet values only (no markup, logic or control flow), but the tests and the manual screenshot check exceed what `patch` allows.
Security areas touched: none

## Problem / root cause

`src/DockerUpdateGuard/wwwroot/app.css` was aligned with the #453 dashboard mockup by #641 for the values #641 named
only. Four rules still differ from `docs/ui-concept/flat-refresh/mockups/dashboard.html` (and `dashboard-dark.html`,
`dashboard-all-clear.html`): `.dug-dashboard__footer-link` (line 1640), `.dug-dashboard__scan-problem` (1671),
`.dug-inventory__cell` (1723), `.dug-dashboard__headline` (1530). While checking, one more: the problem line stands 4 px
below the counts, the mockup 12 px (flex `gap: 12px`, mockup line 120).

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | Footer link has no divider, weight 600, `inline-flex`, `min-height: 44px` | `app.css` 1640–1649 | confirmed |
| 2 | Mockup footer: `display: flex`, `min-height: 46px`, `padding: 0 20px`, `border-top: 1px solid` border color, weight 500, flush with the panel's bottom and sides | `dashboard.html` 68, 102, 137 (`#E3E6EB` = light `--dug-border`, app.css 21); `dashboard-dark.html` 137 (`#272D36` = dark `--dug-border`, 77) | confirmed |
| 3 | Every dashboard footer link is the last child of `.dug-panel__body`, whose padding is `0 20px 20px` and which no dashboard panel makes flush | `Dashboard.razor` 65, 146, 181, 216; `app.css` 790–792; `SectionPanel.razor.cs` 58 | confirmed |
| 4 | Failed-scan line (`.dug-dashboard__scan-problem`) uses `--dug-text-muted`; mockup `#16191D` / `#E7EAEE` = `--dug-text` light / dark | `app.css` 1673, 24, 80; `dashboard.html` 135; `dashboard-dark.html` 135 | confirmed |
| 5 | Inventory cells `flex: 1 1 140px`; mockup `1 1 180px` | `app.css` 1725; `dashboard.html` 142–158 | confirmed |
| 6 | Headline lacks `text-wrap: balance`; all three mockups set it | `app.css` 1530–1539; mockups line 39 | confirmed |
| 7 | `docs/areas/web-ui.md` requires footer links of at least 44 px; 46 px keeps it true | `web-ui.md` 64–65 | confirmed |
| 8 | The only test pinning a changed value is `AppStylesheetDashboardFooterLinksAreControlHeight` (`inline-flex`, `44px`); render tests read no style | `AppStylesheetDashboardTests.cs` 148–155; grep of `src/Tests` | confirmed |

## Acceptance criteria

- AC1: `.dug-dashboard__footer-link` spans its panel below a divider: `display: flex`, `align-items: center`,
  `min-height: 46px`, `margin: 16px -20px -20px`, `padding: 0 20px`, `border-top: 1px solid var(--dug-border)`,
  `font-weight: 500`; color `var(--dug-link)` and `font-size: 13px` unchanged.
- AC2: `.dug-dashboard__list + .dug-dashboard__footer-link` sets `margin-top: 0`, so the divider follows the last row
  directly as in the mockup.
- AC3: `.dug-dashboard__scan-problem` uses `color: var(--dug-text)` and `margin: 12px 0 0`.
- AC4: `.dug-inventory__cell` uses `flex: 1 1 180px`.
- AC5: `.dug-dashboard__headline` sets `text-wrap: balance`; its other values unchanged.
- AC6: Before and after screenshots of the dashboard at 1360 px, light and dark.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `AppStylesheetDashboardFooterLinksSpanPanelBelowDivider` (adapts `AppStylesheetDashboardFooterLinksAreControlHeight`) | `src/Tests/DockerUpdateGuard.Tests/AppStylesheetDashboardTests.cs` |
| AC2 | `AppStylesheetDashboardFooterLinkFollowsListWithoutGap` | same |
| AC3 | `AppStylesheetDashboardScanProblemLineUsesTextColor` | same |
| AC4 | `AppStylesheetDashboardInventoryCellsGrowFrom180Pixels` | same |
| AC5 | `AppStylesheetDashboardHeadlineHasIssueSpacingAndWidth` (adds the `text-wrap` assert and `AC5`) | same |
| AC6 | manual: the Reviewer, step 8, on local Release builds of `origin/main` and the branch head (procedure in `docs/ui-concept/README.md`, PostgreSQL in the session), seeded with at least one `Failed` scan run with target and error message; 1360 × 900, light and dark, full page; files handed to the orchestrator, added to the PR by the Product Manager (the API cannot attach images) | — |

`AppStylesheetDashboardRulesUseOnlyTokenColors` covers the new rule unchanged.

## Approach

Edit only the five rules above in `app.css` (≈ 10 lines) and add the sibling rule of AC2 directly after
`.dug-dashboard__footer-link:hover, :focus-visible`. The negative margins cancel the panel body's padding (fact 3),
like `.dug-dashboard__list` does; the 16 px top margin separates the divider from an empty text or the scan lines,
matching the mockup's 16 px inner padding. The shared focus outline rule (line 351) stays. No markup change, no new
user-visible text. No *Image build check*: no asset is added or removed.

Early draft PR: no

## Options considered

- Keep a deviation and record it in `web-ui.md` (the issue's alternative): lost, no value has a reason to differ;
  46 px still meets the 44 px rule.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `wwwroot/app.css` | values of AC1–AC5 |
| DockerUpdateGuard.Tests | `AppStylesheetDashboardTests.cs` | tests of AC1–AC5 |

## Signatures (for the Dev's skeleton)

None: stylesheet and test changes only.

## Test files

`src/Tests/DockerUpdateGuard.Tests/AppStylesheetDashboardTests.cs`.

Existing test code: `AppStylesheetDashboardFooterLinksAreControlHeight` is rewritten and renamed for AC1, and
`AppStylesheetDashboardHeadlineHasIssueSpacingAndWidth` extended for AC5, both by the Tester; categories take this
plan's ids.

Files no unit test can cover: none.

## Areas

`docs/areas/web-ui.md (+0 words)`: unchanged; it states no pixel values of these rules, and its 44 px minimum stays
true.

## Documentation updates

none.

## Architecture check

No guarantee touched; theming stays token-only.

## Security considerations

- [x] No limits.
- [x] None.

## Decision records

- none: no decision beyond aligning with the mockup.

## Out of scope / follow-ups

- Inventory cells that wrap keep a right border at the strip edge and have no divider between rows (same in the
  mockup); not raised by the issue.
