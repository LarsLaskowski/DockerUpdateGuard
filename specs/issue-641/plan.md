# Plan: Dashboard rows announce merged words and values differ from the issue

Source: Issue #641
Tier: standard — the vulnerability row's text changes (a hidden separator, the advisory id no longer twice) and the dashboard's column layout changes behavior (three columns only from a 948 px content width, stacked below), besides style values; no control flow outside the page and no security control.
Security areas touched: none

## Problem / root cause

PR #594 (#453) built the dashboard with values that differ from #453 *Scope* 1–7 and its mockup
(`docs/ui-concept/flat-refresh/mockups/dashboard.html`), and recorded none of them as a deviation:

- `Components/Pages/Dashboard.razor:169` renders the title and the visually hidden advisory id with nothing between
  them, and always renders the id, also when `DashboardTextFormatter.FormatVulnerabilityTitle` already returned it
  (no package): the row's text is `openssl, libssl3CVE-2026-0001` or `CVE-1CVE-1`.
- `wwwroot/app.css`: headline `line-height: 1.25` without letter spacing or width (1518–1525); columns a fixed
  three-column grid with `gap: 16px` and a viewport media query at 959.98 px (1545–1557, 1736–1740); panel counts 15 px
  in the body font (1563–1567); rows `padding: 10px 0` inside the panel's 20 px body padding with `border-top` on every
  row (1577–1591); the available tag `--dug-link` 600 (1616–1619); no tabular figures on the second line (1609–1614);
  scan segments `--dug-radius-sm` (4 px, 1668–1672); inventory cells without hairlines (1704–1712).

Line numbers moved by about 100 since the issue was written; every value is as the issue states.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | Title and hidden id are adjacent without separator, and the hidden id is rendered unconditionally | `Dashboard.razor:169`; `FormatVulnerabilityTitle` returns `AdvisoryId` when `AffectedPackages` is empty (`UI/DashboardTextFormatter.cs`) | confirmed |
| 2 | The row's DOM text has no spaces between its parts: Blazor drops whitespace-only text between elements, and the project sets no `@preservewhitespace` | ASP.NET Core Razor whitespace removal (default since .NET 5); `grep -rn preservewhitespace src/DockerUpdateGuard` empty | confirmed |
| 3 | A screen reader in a browser reads "libssl3CVE-…" (the issue's wording) | to verify: Reviewer, AC10 (Chromium accessibility snapshot of the row link on `origin/main`). The fix does not rest on it: the separator is in the text itself | unverified |
| 4 | The existing render test checks only the hidden span's text | `DashboardRenderTests.cs:393` | confirmed |
| 5 | Headline, columns, counts, rows, available tag, detail line, scan radius and inventory values are as the issue's table says | `app.css` lines in *Problem* | confirmed |
| 6 | #453 *Scope* and mockup ask: headline 1.15 / −0.025 em / max 860 px; 24 px gaps, columns ≥ 300 px sharing the width, stacked below; counts 20 px `--dug-font-display`; rows 11 px / 20 px; available tag `--dug-text` 500; update line 2 tabular figures; segment radius 2 px; hairlines between inventory cells | #453 body §1, §4, §5; mockup lines 39, 42–43, 46, 48–50, 104, 123, 142 | confirmed |
| 7 | The mockup draws the row divider above every row, the first included (a line under the header); #453 *Scope* says "separated from the next", #641 says "dividers only between rows" | mockup lines 48, 86, 110 (`border-top` on each row); the issue's "mockup" column is wrong on this row, the plan follows #641 and *Scope* (*Options considered*) | confirmed |
| 8 | The mockup's hairlines are `--dug-border` between inventory cells and `--dug-border-inner` between rows, in both themes | `#E3E6EB`/`#272D36` and `#EEF0F3`/`#20262E` in `dashboard.html`/`dashboard-dark.html` equal `--dug-border`/`--dug-border-inner` (`app.css:22`, 77–78) | confirmed |
| 9 | Three 300 px columns with two 24 px gaps need 948 px of content; at a 960 px window the content is 928 px (16 px padding at ≤ 960 px), so today's grid gives about 293–299 px columns there | `.page-container` padding (`app.css:297-302`, 1350–1355) | confirmed |
| 10 | `--dug-radius-xs` is 2 px and a radius outside the token blocks must be a token (0096) | `app.css:63`; decision 0096 | confirmed |
| 11 | The panel body has 20 px inline padding, so rows reach the panel edges only with a −20 px inline margin on the list | `.dug-panel__body` (`app.css:783-785`); `SectionPanel`'s `Flush` gives non-table children 20 px margins again (`app.css:791-793`) | confirmed |
| 12 | The stylesheet already uses a named size container (`dug-usage`, decision 0089), and `StylesheetReader.GetRules` returns `@container` rules with their prelude as context | `app.css:1181-1186, 1219-1220`; `Helper/StylesheetReader.cs:160-170, 398-401` | confirmed |
| 13 | Both dashboard branches (loading and loaded) render the page in a `MudStack` with `Class="page-shell"`, and the skeleton uses `.dug-dashboard__columns` | `Dashboard.razor:7, 67`; `Components/Common/DashboardSkeleton.razor` | confirmed |
| 14 | No decision record or #453 working document records a deviation of these values | `docs/decisions/` (0080, 0087 only on the dashboard); #453 `plan.md` at `30be4a1` | confirmed |

## Acceptance criteria

The condition for the hidden text is decided by `DashboardTextFormatter.FormatVulnerabilityAdvisorySuffix`
(*Signatures*): `null` when `FormatVulnerabilityTitle(item)` equals `item.AdvisoryId` (ordinal) or the id is blank,
else `", " + item.AdvisoryId`.

- AC1: A vulnerability row with packages `openssl`, `libssl3` and advisory `CVE-2026-0001`: the text content of
  `.dug-dashboard__row-title` is `openssl, libssl3, CVE-2026-0001`, the `, CVE-2026-0001` part in a
  `span.dug-visually-hidden`; the row's text contains the id exactly once; the texts of the row's three parts (title,
  aside, detail), joined with one space, read `openssl, libssl3, CVE-2026-0001 Critical Fixed in 3.0.1 · 2 running
  containers`.
- AC2: A vulnerability row without packages (advisory `CVE-2026-0002`): the title's text content is `CVE-2026-0002`,
  the row holds no `.dug-visually-hidden` element, its text contains the id exactly once, and the three parts read
  `CVE-2026-0002 High No fix available · 1 running container`. A blank advisory id with packages gets no hidden span.
- AC3: `.dug-dashboard__headline` declares `line-height: 1.15`, `letter-spacing: -0.025em` and `max-width: 860px`, and
  keeps `font-family: var(--dug-font-display)`, `font-size: 34px`, `font-weight: 600`.
- AC4: `.dug-dashboard` declares `container-type: inline-size` and `container-name: dug-dashboard`;
  `.dug-dashboard__columns` declares `grid-template-columns: minmax(0, 1fr)` and `gap: 24px`; `.dug-dashboard__column`
  declares `gap: 24px`; one rule inside `@container dug-dashboard (min-width: 948px)` sets `.dug-dashboard__columns`
  to `grid-template-columns: repeat(3, minmax(0, 1fr))`; no `@media` rule names `.dug-dashboard__columns`. The page's
  root stack carries the classes `page-shell` and `dug-dashboard` while loading and once loaded.
- AC5: `.dug-dashboard__count--warning, .dug-dashboard__count--danger` declares `font-family: var(--dug-font-display)`,
  `font-size: 20px`, `font-weight: 600`.
- AC6: `.dug-dashboard__list` declares `margin: 0 -20px`; `.dug-dashboard__row` declares `padding: 11px 20px` and no
  `border-top`; `.dug-dashboard__list > li + li` declares `border-top: 1px solid var(--dug-border-inner)`.
- AC7: `.dug-dashboard__row-target` declares `color: var(--dug-text)` and `font-weight: 500`;
  `.dug-dashboard__row-detail` declares `font-variant-numeric: tabular-nums`.
- AC8: `.dug-scan-strip__segment` declares `border-radius: var(--dug-radius-xs)`.
- AC9: `.dug-inventory__cell:not(:last-child)` declares `border-right: 1px solid var(--dug-border)`.
- AC10: On local builds of the branch head and of `origin/main`, with data that fills all three lists (a vulnerability
  with and one without packages): screenshots of the dashboard at a 1360 px window, light and dark, before and after;
  after: three columns at least 300 px wide and 24 px apart at 1360 px, stacked at 1000 px; the accessible name of the
  two vulnerability row links (Chromium accessibility snapshot) holds `, CVE-…` after the packages and the id once
  without packages, and on `origin/main` the names fact 3 is checked against.
- AC11: `docs/areas/web-ui.md`, *Dashboard*, states how a vulnerability row is announced and when the panels stand in
  three columns (*Areas*).

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `DashboardTextFormatterFormatVulnerabilityAdvisorySuffixWithPackagesReturnsSeparatedId`; `DashboardVulnerabilityRowWithPackagesReadsPackagesThenAdvisoryId` | `src/Tests/DockerUpdateGuard.Tests/DashboardTextFormatterTests.cs`; `src/Tests/DockerUpdateGuard.Tests/DashboardRenderTests.cs` |
| AC2 | `DashboardTextFormatterFormatVulnerabilityAdvisorySuffixWhenTitleIsIdOrIdBlankReturnsNull` (rows: no packages; blank id with packages); `DashboardVulnerabilityRowWithoutPackagesReadsAdvisoryIdOnce` | same two files |
| AC3 | `AppStylesheetDashboardHeadlineHasIssueSpacingAndWidth` | `src/Tests/DockerUpdateGuard.Tests/AppStylesheetDashboardTests.cs` |
| AC4 | `AppStylesheetDashboardColumnsShareWidthFromContainerOf948Pixels`; `DashboardRootCarriesContainerClassWhileLoadingAndLoaded` | `AppStylesheetDashboardTests.cs`; `DashboardRenderTests.cs` |
| AC5 | `AppStylesheetDashboardPanelCountsUseDisplayFontAt20Pixels` | `AppStylesheetDashboardTests.cs` |
| AC6 | `AppStylesheetDashboardRowsReachPanelEdgesWithDividersBetween` | `AppStylesheetDashboardTests.cs` |
| AC7 | `AppStylesheetDashboardAvailableTagIsMediumTextAndDetailUsesTabularFigures` | `AppStylesheetDashboardTests.cs` |
| AC8 | `AppStylesheetDashboardScanSegmentsUseExtraSmallRadius` | `AppStylesheetDashboardTests.cs` |
| AC9 | `AppStylesheetDashboardInventoryCellsAreSeparatedByHairlines` | `AppStylesheetDashboardTests.cs` |
| AC10 | manual: Reviewer, round 1 — runs the stamped head locally (`dotnet run` against the session's PostgreSQL, synthetic rows) and `origin/main` in a scratch worktree, measures with Playwright in Chromium (column widths and gap at 1360 and 1000 px; accessibility snapshot of the two vulnerability rows; light and dark via the toggle) and saves the four screenshots at 1360 px outside the repository | — |
| AC11 | check: Reviewer — the *Dashboard* section of `docs/areas/web-ui.md` against the built page | — |

## Approach

1. `UI/DashboardTextFormatter.cs`: add `FormatVulnerabilityAdvisorySuffix` (*Signatures*), reusing
   `FormatVulnerabilityTitle` for the comparison, so the condition has one home.
2. `Dashboard.razor:169`: compute the suffix once per row; render the title, then
   `<span class="dug-visually-hidden">@suffix</span>` only when the suffix is not `null`. No `aria-label`.
3. `Dashboard.razor:7, 67`: both `MudStack`s get `Class="page-shell dug-dashboard"`.
4. `app.css` — each value merged into the existing block of its selector (no second block of a selector, `css:S4666`):
   - `.dug-dashboard__headline`: `line-height: 1.15`, `letter-spacing: -0.025em`, `max-width: 860px`.
   - new `.dug-dashboard` (before `.dug-dashboard__headline`): `container-type: inline-size; container-name:
     dug-dashboard`. `.dug-dashboard__columns`: `grid-template-columns: minmax(0, 1fr)`, `gap: 24px`;
     `.dug-dashboard__column`: `gap: 24px`. Replace the `@media (max-width: 959.98px)` block of the columns
     (1736–1740) by `@container dug-dashboard (min-width: 948px)` with `.dug-dashboard__columns {
     grid-template-columns: repeat(3, minmax(0, 1fr)); }` (948 = 3 × 300 + 2 × 24, fact 9). The wide column's
     `grid-column: 1 / -1` stays.
   - counts: `font-family: var(--dug-font-display)`, `font-size: 20px`.
   - `.dug-dashboard__list`: `margin: 0 -20px`; `.dug-dashboard__row`: `padding: 11px 20px`, `border-top` removed;
     new `.dug-dashboard__list > li + li { border-top: 1px solid var(--dug-border-inner); }`.
   - `.dug-dashboard__row-target`: `color: var(--dug-text)`, `font-weight: 500`. `.dug-dashboard__row-detail`:
     `font-variant-numeric: tabular-nums` — on all three lists' second line, a superset of *Scope* (update rows) and
     the issue (update and vulnerability rows) with one rule; it changes no text.
   - `.dug-scan-strip__segment`: `border-radius: var(--dug-radius-xs)`.
   - new `.dug-inventory__cell:not(:last-child) { border-right: 1px solid var(--dug-border); }` after
     `.dug-inventory__cell`; on a wrapped strip a line's last cell keeps its hairline at the panel edge, as in the
     mockup.
5. The Dev runs the *Image build check* (a `.razor` file and a static web asset change); its publish lists
   `wwwroot/app.css`.

No new user-visible text: the hidden suffix is the existing id with a separator. Screenshots: the orchestrator attaches
the Reviewer's files to the PR in step 10; if the session cannot upload images, it hands them to the Product Manager
with the PR link (as for #636).

Early draft PR: no

## Options considered

- **`aria-label` on the row link** (the issue names it): lost — it replaces the whole name, so the severity, fix and
  container count must be composed into it as well and kept in step with the visible text; the hidden separator keeps
  one source.
- **The mockup's wrapping flex row (`flex: 1 1 300px`)**: lost — between 624 and 947 px of content it shows two
  columns and the third below, but *Scope* says the columns stack below 300 px each; a size container gives exactly
  three or one. **A viewport media query recalculated to 948 px of content**: lost — it depends on page padding and a
  scrollbar's width, which the container query does not.
- **Divider above every row, the first included** (the mockup, fact 7): lost — #641 and *Scope* ask for dividers
  between rows; the header already ends the panel's title area.
- **Keep the built values and record each as a deviation in `web-ui.md`**: lost — no reason for any deviation exists
  (fact 14), and `web-ui.md` has 4,937 of its 5,000 words.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `UI/DashboardTextFormatter.cs` | new method |
| DockerUpdateGuard | `Components/Pages/Dashboard.razor` | row title markup, root stack class |
| DockerUpdateGuard | `wwwroot/app.css` | Approach 4 |
| DockerUpdateGuard.Tests | `DashboardTextFormatterTests.cs`, `DashboardRenderTests.cs`, `AppStylesheetDashboardTests.cs` | new tests, one assertion adapted |

## Signatures (for the Dev's skeleton)

In `DashboardTextFormatter`, region `Methods`, after `FormatVulnerabilityTitle`:

- `public static string? FormatVulnerabilityAdvisorySuffix(DashboardVulnerabilityItemData item)`

The skeleton adds only this method; the markup and stylesheet changes are step 6's, so the render and stylesheet tests
fail on the skeleton and none is deferred.

## Test files

The files of *Tests per criterion*, all in `src/Tests/DockerUpdateGuard.Tests/`. Stylesheet tests use
`StylesheetReader.GetDeclarations` for top-level rules and `GetRules` with the `@container` context for AC4.

Existing test code: `DashboardVulnerabilitiesPanelRendersBarRowsAndAccessibleIdentifier` (`DashboardRenderTests.cs:393`)
expects the hidden span's text `CVE-2026-0001`; it becomes `, CVE-2026-0001` — the Tester adapts it in step 5.
`DashboardRendersExternalTextAsText` (id `<u>CVE</u>` with a package) still finds no `u` element and stays.
`AppStylesheetDashboardRulesUseOnlyTokenColors`, `AppStylesheetDashboardRuleExists`, the scan segment and footer link
tests and the radius test of 0096 read no value this change alters in a way they check, and stay. No changed signature.

Files of the change no unit test can cover: none.

## Areas

- `docs/areas/web-ui.md (+14 words)`, *Dashboard*: the vulnerability row sentence — the packages are followed by the
  advisory id for a screen reader, the id alone when it names none (replacing "which a screen reader announces with the
  row anyway"); the layout sentence — three equal columns while each is at least 300 px wide, stacked below in the
  stated order (replacing "on a narrow screen"). No style values go into the document.

## Documentation updates

- `docs/areas/web-ui.md` — as *Areas*, Dev, against the built page.
- Sweep: `docs/ARCHITECTURE.md` (only `DashboardRefreshState`), `docs/areas/layout-navigation.md`, `list-pages.md`,
  `detail-pages.md` (their 960 px statements are their own pages), `README.md`: no change. No changelog file exists;
  the PR's release-notes label is the orchestrator's.
- PR description: before/after screenshots (AC10), as `docs/CONTRIBUTING.md` asks for UI changes.

## Architecture check

No guarantee of `.squad/project.md` or `docs/ARCHITECTURE.md` is touched: markup and styling of one page; the
stylesheet keeps the token rule of 0096 (the new radius and borders are token references).

## Security considerations

- [x] No limits.
- [x] None: no exception path changes; the advisory id stays rendered as text.

## Decision records

- none: the change restores the values #453 *Scope* states; the hidden separator and the container are the direct way
  to do it, their alternatives recorded above.

## Out of scope / follow-ups

Mockup-only differences found on the way, which neither #453 *Scope* nor #641 names: the footer link has no divider
above it and weight 600 (mockup: `--dug-border` divider, 500, 46 px — the 44 px minimum is documented in `web-ui.md`);
the failed-scan line is muted (mockup `--dug-text`); inventory cells grow from 140 px (mockup 180 px); the headline has
no `text-wrap: balance`. Proposed follow-up issue: "[UI] Dashboard footer links, failed-scan line and inventory cells
differ from the mockup" — body: the four differences with their `app.css` rules and mockup lines, asking to fix them or
record them as deviations.

## Challenge notes

Devil's Advocate, mode plan: issue #641, plan at /home/user/DockerUpdateGuard/specs/issue-641/plan.md

The plan holds up. I checked its claims against the code and found them correct:
- **Row text:** `Dashboard.razor:169` puts the title and the hidden id next to each other with nothing between them. `FormatVulnerabilityTitle` returns `AdvisoryId` when the advisory names no package (`UI/DashboardTextFormatter.cs:118-123`).
- **Test data for AC1:** the existing fixture (`DashboardRenderTests.cs:373-381`: openssl and libssl3, Critical, 3.0.1, 2 containers) produces exactly the joined text AC1 asks for. The `Trim()` assertion at :393 only needs the `, ` prefix, as the plan says.
- **Old values:** every value in `app.css` (1518-1525, 1545-1557, 1563-1567, 1577-1591, 1609-1619, 1668-1672, 1704-1712) and the media query at 1736-1740 is as stated.
- **Tokens and layout:** `--dug-radius-xs` is 2px (`app.css:63`). The panel body has 20px padding (783-785). The dashboard does not use `Flush` panels, so the -20px list margin is not overridden.
- **No collisions:** no `.dug-dashboard` rule exists yet. The existing tests in `AppStylesheetDashboardTests.cs` assert none of the old values. Decision 0096 makes only colors, radii and font families tokens, so the new 20px, 860px and 948px values may stay literal. `StylesheetReader.GetRules` returns the `@container` context.
- **Loading state:** a test for it already exists (`DashboardWhileLoadingRendersDashboardSkeleton`, `DashboardRenderTests.cs:775`), so the loading half of AC4 can be tested.
- **Docs and scope:** `ARCHITECTURE.md` makes no claim about the dashboard layout. Using a size container follows decision 0089. The word budget of `web-ui.md` holds (4,937 words today).

Objections:

1. **minor:** `docs/areas/web-ui.md:249` lists every text set in Space Grotesk ("page titles, entity names, the figures of the dashboard's inventory strip and the product name"). AC5 moves the panel counts to `var(--dug-font-display)`, which is Space Grotesk (`app.css:65`), so that sentence becomes incomplete. The plan's *Areas* and the documentation sweep both miss it. Why minor: it is a one-line doc fix the Dev can make without changing the plan. Instruction for the Dev: in the same change, add "the dashboard's panel counts" to that list in `web-ui.md:249`, keeping the document under its 5,000-word limit.
