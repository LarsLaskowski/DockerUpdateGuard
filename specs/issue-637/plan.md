# Plan: Controls below 44 px and hover-only or focus-losing controls

Source: Issue #637
Tier: standard — changes UI behavior (the pager's end buttons, the tag candidate display, the browser's color scheme, control sizes) and creates, changes or removes no security control.
Security areas touched: none

## Problem / root cause

- **Below 44 px.** The 44 px rule of `wwwroot/app.css` sits only on filled-primary and outlined default/primary
  buttons (`app.css:795-800`, `:816-822`), the fields (`:856-858`), the pager select (`:971-979`) and icon buttons
  (`:843-848`). `.dug-dashboard__footer-link` (`:1613-1620`) is an inline block of 13 px text;
  `.summary-card__detail-toggle.mud-button-root` (`:380-389`) is a small text button with `padding: 0.1rem 0.35rem`;
  Stop and Restart (`RuntimeContainerDetail.razor:160-161`, outlined, `Color.Error`) and both buttons of
  `ContainerActionConfirmation.razor:19-20` (text default, filled error) match no 44 px rule.
- **Tag candidate reason.** `UpdateFindingsTable.razor:27-34` puts the reason only into a `MudTooltip` around a
  non-focusable `MudChip`.
- **Pager focus.** `Vulnerabilities.razor:163` and `:169` set `Disabled` on the button that cannot move; pressing
  *Next page* onto the last page disables the focused button in that render.
- **Range not announced.** `.dug-pager__range` (`Vulnerabilities.razor:158`) has no live region.
- **Select.** `.dug-pager__select` has no `:focus-visible` rule; `color-scheme` is set nowhere in `app.css`.
- **Docs.** `docs/areas/web-ui.md:61` (the issue's `:69`; lines moved) limits the 44 px rule to primary and secondary
  buttons and says error buttons keep MudBlazor's look.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | Footer link, detail toggle, outlined-error buttons and pager select have no 44 px rule / focus rule as the issue says; its `app.css` line numbers are stale, the content matches | `app.css:380-389`, `:816-822`, `:971-979`, `:1613-1620` | confirmed |
| 2 | Four footer links exist: `Open scan history`, `{n} more in …` / `Open …` of Updates and Vulnerabilities, `{n} more in My Images` | `Dashboard.razor:63`, `:144`, `:177`, `:212` | confirmed |
| 3 | MudBlazor 9.14.0 renders every `MudButton` with the classes `mud-button-root mud-button` (text and outlined-error included) and `MudIconButton` with `mud-button-root mud-icon-button`, without `mud-button` | bUnit probe in a scratch worktree (removed): rendered markup of `MudButton` Text/Default and Outlined/Error and of `MudIconButton` | confirmed |
| 4 | `MudIconButton` passes an unmatched `aria-disabled="true"` through to its `<button>` and renders no `aria-disabled` of its own; `Disabled` renders the `disabled` attribute | same probe | confirmed |
| 5 | `ShowPreviousPage` and `ShowNextPage` already do nothing at the first and the last page | `Vulnerabilities.razor.cs:224-242` | confirmed |
| 6 | Every stored candidate's reason is the finding's summary: the update scan writes `Summary = evaluation.Summary` and each candidate's `Reason = evaluation.Summary`, the only `new TagCandidate` in production code, unchanged since the first commit | `RuntimeContainerScanOrchestrator.cs:1287`, `:1311`; `git log -S`; [Update detection](../../docs/areas/update-detection.md#update-findings-and-tag-candidates) | confirmed |
| 7 | The dark token block may hold only custom properties, and only it may name `.dug-dark` | `AppStylesheetTests.AppStylesheetHasNoDarkRuleBesideTokenBlock` | confirmed |
| 8 | Existing tests assert `disabled` on the pager buttons | `VulnerabilitiesRenderTests.cs:374-375`, `:401-402`; `AppStylesheetVulnerabilitiesTests.cs:105`, `:115-116` | confirmed |
| 9 | Outside the issue, `VulnerabilityFindingsTable.razor:23`, `:27`, `:88` uses two `MudSwitch` and a `MudTablePager`; no 44 px rule of `app.css` reaches the switches or the pager's icon buttons (rendered size not measured here) | file read; `grep` of `app.css` | confirmed |

## Acceptance criteria

- AC1: Every `MudButton` — any variant and color, disabled or not — is at least 44 px high: a top-level rule
  `.mud-button-root.mud-button { min-height: 44px; }` exists; a rendered `MudButton` of the variants Text, Filled and
  Outlined with the colors Default, Primary and Error carries both classes; no rule that names
  `.summary-card__detail-toggle` sets `height`, `max-height` or `min-height`; the rendered detail toggle carries both
  classes.
- AC2: The dashboard footer links are at least 44 px high: `.dug-dashboard__footer-link` declares
  `display: inline-flex`, `align-items: center` and `min-height: 44px`.
- AC3: `UpdateFindingsTable` renders no `MudTooltip`; a row shows its finding's summary as text in the `Summary`
  cell and each candidate's tag as a chip.
- AC4: The pager button that cannot move carries `aria-disabled="true"` and no `disabled` attribute, the other one
  `aria-disabled="false"`, on the first and on the last page; activating the unavailable button leaves the range
  text and the rows unchanged. `.dug-pager__button[aria-disabled="true"]` keeps `color: var(--dug-text-muted)
  !important` and a `1px` border, and no rule names `.dug-pager__button:disabled`.
- AC5: `.dug-pager__range` carries `aria-live="polite"` and `aria-atomic="true"`.
- AC6: `:root` declares `--dug-color-scheme: light` and `color-scheme: var(--dug-color-scheme)`; the dark token block
  declares `--dug-color-scheme: dark`.
- AC7: `.dug-pager__select:focus-visible` has `outline: 2px solid var(--dug-primary)` and `outline-offset: 2px`.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `AppStylesheetEveryButtonIsAtLeastControlHeight`, `AppStylesheetDetailToggleSetsNoHeight`; `AppStylesheetButtonClassesMatchRenderedButtons` adapted (asserts `mud-button`; new rows Text/Default, Text/Error) | `AppStylesheetSharedComponentsTests.cs` |
| AC1 | `VulnerabilityAssessmentCardDetailToggleCarriesButtonClasses` | `VulnerabilityAssessmentCardTests.cs` |
| AC2 | `AppStylesheetDashboardFooterLinksAreControlHeight` | `AppStylesheetDashboardTests.cs` |
| AC3 | `UpdateFindingsTableShowsReasonAsSummaryWithoutTooltip` | `UpdateFindingsTableTests.cs` |
| AC4 | `VulnerabilitiesPagerFirstPageMarksPreviousUnavailable`, `VulnerabilitiesPagerLastPageMarksNextUnavailable`, `VulnerabilitiesPagerUnavailableButtonChangesNothing` | `VulnerabilitiesRenderTests.cs` |
| AC4 | `AppStylesheetVulnerabilitiesButtonsAreFortyFourPixels` adapted | `AppStylesheetVulnerabilitiesTests.cs` |
| AC5 | `VulnerabilitiesPagerRangeIsLiveRegion` | `VulnerabilitiesRenderTests.cs` |
| AC6 | `AppStylesheetDarkThemeSetsDarkColorScheme` | `AppStylesheetTests.cs` |
| AC7 | `AppStylesheetVulnerabilitiesPageSelectHasSharedFocusOutline` | `AppStylesheetVulnerabilitiesTests.cs` |

## Approach

- **44 px (AC1).** One new rule `.mud-button-root.mud-button { min-height: 44px; }`, placed next to
  `.mud-button-root` (`app.css:336`); size only, no color, so error buttons keep MudBlazor's colors and the color
  tests (`AppStylesheetPrimaryAndSecondaryRulesMatchOnlyTheirColors`) still hold. It reaches the detail toggle,
  Stop, Restart and the confirmation dialog's two buttons; icon buttons are not matched (fact 3) and keep their own
  44 × 44 px rules. The `min-height` of the existing filled/outlined shape rules stays (their tests pin it).
- **Footer link (AC2).** `.dug-dashboard__footer-link` gets `display: inline-flex; align-items: center;
  min-height: 44px;` and its `margin-top` drops from `12px` to `0`, so the text stays about where it was.
- **Tag candidates (AC3).** Remove the `MudTooltip` wrapper in `UpdateFindingsTable.razor`; chip and resolved version
  stay. Layout otherwise unchanged ([0092](../../docs/decisions/0092-tag-candidate-chips-carry-no-tooltip-because-their-reason-is-the-findings-summary.md)).
- **Pager (AC4, AC5).** In `Vulnerabilities.razor` replace each `Disabled="…"` by
  `aria-disabled="@(… ? "true" : "false")"` (a string: a bool attribute value would render without `true`); the
  handlers stay as they are (fact 5). Add `aria-live="polite" aria-atomic="true"` to the range span. In `app.css`
  replace `.dug-pager__button:disabled` by `.dug-pager__button[aria-disabled="true"],
  .dug-pager__button[aria-disabled="true"]:hover` with the existing muted color (`!important`) and border plus
  `background-color: transparent; cursor: default;` (no hover feedback on a button that does nothing). The shared
  focus outline still reaches it through `.mud-button-root:focus-visible`
  ([0091](../../docs/decisions/0091-the-pagers-end-buttons-are-marked-unavailable-and-keep-the-focus.md)).
- **Color scheme (AC6).** New token `--dug-color-scheme: light` in `:root` with `color-scheme:
  var(--dug-color-scheme)` there, and `--dug-color-scheme: dark` in the dark block, which so keeps custom
  properties only (fact 7; extension of [0077](../../docs/decisions/0077-the-dark-theme-tokens-apply-to-the-whole-document-while-the-layout-is-dark.md)).
- **Select focus (AC7).** Add `.dug-pager__select:focus-visible` to the shared outline selector list at `app.css:341-343`.

Early draft PR: no

## Options considered

- 44 px: **one size rule for every `MudButton`** (chosen) against **the issue's three selectors** (footer link,
  toggle, `.mud-button-outlined-error`) — the targeted list leaves the confirmation dialog's buttons (text default,
  filled error) at MudBlazor's height and needs a selector per new color; against **every `.mud-button-root`** —
  would also resize icon buttons, which have their own 44 × 44 rules.
- Pager ends: `aria-disabled` with the existing no-op handlers (chosen) against `disabled` plus moving the focus to
  the other button (issue's alternative) — record 0091.
- Tag candidate reason: dropping the tooltip (chosen) against a muted line under each chip and a focusable chip with
  `aria-describedby` (both offered by the issue), and showing only differing reasons — record 0092.
- Color scheme: a token (chosen) against `color-scheme: dark` directly in the dark block — that breaks the block's
  custom-properties-only rule (fact 7), which would need loosening.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `wwwroot/app.css` | rules above |
| DockerUpdateGuard | `Components/Pages/Vulnerabilities.razor` | `aria-disabled`, live region |
| DockerUpdateGuard | `Components/Common/UpdateFindingsTable.razor` | tooltip removed |

## Signatures (for the Dev's skeleton)

None: markup and stylesheet only, no new or changed member. No skeleton.

## Test files

`AppStylesheetSharedComponentsTests.cs`, `AppStylesheetDashboardTests.cs`, `AppStylesheetVulnerabilitiesTests.cs`,
`AppStylesheetTests.cs`, `VulnerabilitiesRenderTests.cs`, `UpdateFindingsTableTests.cs`,
`VulnerabilityAssessmentCardTests.cs`, all in `src/Tests/DockerUpdateGuard.Tests/`.

Existing tests whose input a criterion handles differently, adapted by the Tester in step 5:
`VulnerabilitiesRenderTests.VulnerabilitiesPagerShownAboveTwentyFiveMatchesWithTwoNamedButtons` and
`VulnerabilitiesNextPageShowsRemainingRows` (assert `disabled`, now `aria-disabled`),
`AppStylesheetVulnerabilitiesTests.AppStylesheetVulnerabilitiesButtonsAreFortyFourPixels` (`:disabled` selector).
No changed signature.

Files no unit test can cover: none.

## Areas

- `docs/areas/web-ui.md` (+60 words) — *Shared display*: the 44 px bullet; *Light and dark mode*: browser controls dark.
- `docs/areas/list-pages.md` (+70 words) — *Paging*: unavailable buttons, live range, select focus; *Related decisions*: 0091.
- `docs/areas/detail-pages.md` (+45 words) — *Update findings* chips without tooltip; *Related decisions*: 0092.

## Documentation updates

For the Dev, once the code is green:

- `docs/areas/web-ui.md:61` — replace the 44 px sentence: every button, field and select, and every link that stands
  as a control on its own (the dashboard's panel footers) is at least 44 px high in its hit area; links inside text or
  a table cell are sized by their text; error and disabled buttons keep MudBlazor's colors; exception: the
  vulnerability findings table of the detail pages keeps MudBlazor's own pager and switches.
- `docs/areas/web-ui.md`, *Light and dark mode*, the "whole document" bullet — the browser also draws its own
  controls (a native select's option list, scrollbars) in its dark scheme.
- `docs/areas/list-pages.md`, *Paging* — the button that cannot move is announced as unavailable, does nothing when
  activated and keeps the focus, with a muted icon and its border; the range is announced politely when it changes;
  the select shows the shared focus outline. *Related decisions*: link 0091.
- `docs/areas/detail-pages.md`, image detail item 2 *Update findings* — each candidate is a chip without tooltip, its
  reason being the finding's summary; Runtime Container detail item 4 refers to it. *Related decisions*: link 0092.
- `docs/ARCHITECTURE.md:400-401`, *Design tokens* — the tokens cover colors, radii, fonts, the transition and the
  browser's color scheme.
- Sweep: `docs/areas/layout-navigation.md:23` (header toggle 44 px) and `web-ui.md:132` (Stop and Restart "outlined, in
  the error color") stay true. No changelog file exists; `README.md` has no UI sizing.

## Architecture check

No guarantee of `.squad/project.md` is touched. The token layer stays the only place of theme values; the dark block
keeps custom properties only (decision 0077 extended).

## Security considerations

- [x] No limits.
- [x] None: no exception path changes.

## Decision records

- `docs/decisions/0091-the-pagers-end-buttons-are-marked-unavailable-and-keep-the-focus.md` (Proposed)
- `docs/decisions/0092-tag-candidate-chips-carry-no-tooltip-because-their-reason-is-the-findings-summary.md` (Proposed)
- `docs/decisions/0077-…` (unreleased, edited in place: one consequence sentence for the color-scheme token)

## Out of scope / follow-ups

- Proposed issue "[UI] Findings table controls below 44 px": the `MudTablePager` and the *Show resolved* / *Fix
  available* switches of `VulnerabilityFindingsTable.razor` (fact 9) are sized by MudBlazor; bring them to 44 px or
  move the table to the page's own pager (0084's consequence).
- Proposed issue "[UI] Dashboard links lack the shared focus outline": `.dug-dashboard__footer-link`,
  `.dug-dashboard__row` and `.dug-inventory__cell` show focus only by underline or background, not the 2 px outline.