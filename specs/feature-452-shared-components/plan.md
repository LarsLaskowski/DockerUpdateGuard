# Plan: Flat refresh 2/9 — shared components for status, severity, page header, panel and tables

Source: Issue #452 | [spec.md](spec.md)
Tier: standard — five new components, a new mapping type, a restyle of six shared components and of global table,
button and field rules, with a decision record; no security area.
Security areas touched: none

## Problem / root cause

See [spec.md](spec.md), *Problem*; the criteria are the spec's AC1–AC12.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | Scan statuses already share one mapping; #274 is fixed | `UI/ScanStatusDisplayFormatter.cs`, used by Dashboard, ScanHistory, ObservedImages, ObservedImageDetail, MyImages, MyImageDetail, RuntimeContainerDetail; #274 closed by #548; the issue's "seven copies" claim is stale | confirmed |
| 2 | `GetUpdateStateColor` exists twice, unknown states blue | `RuntimeContainers.razor.cs:114`, `RuntimeContainerDetail.razor.cs:153` (`_ => Color.Info`) | confirmed |
| 3 | Update state texts include `No tag data`, `Not evaluated` | `ApplicationViewService.cs:212-224` | confirmed |
| 4 | Scan status texts are `ScanRunStatus` names plus `NotScanned` | `ApplicationViewService.cs:900,967,1033,1089`; `ScanRunStatus.cs` | confirmed |
| 5 | `Pending` is never stored | `ScanRunStatus.Pending` is referenced only in `ScanStatusDisplayFormatter.cs:23` | confirmed |
| 6 | Runtime statuses are `ContainerRuntimeStatus` names, shown as a fixed info chip | `ContainerRuntimeStatus.cs`; `RuntimeContainerDetail.razor:53` | confirmed |
| 7 | Every token issue §2–§8 names exists in both themes | `wwwroot/app.css` token blocks (`--dug-chip-*-fg/bg`, `--dug-sev-*`, `--dug-radius-*`, `--dug-border-inner`, `--dug-border-control`, `--dug-surface-subtle`, `--dug-icon`, `--dug-on-primary`, `--dug-link`, `--dug-attention`) | confirmed |
| 8 | `--dug-chip-high-fg` on `--dug-surface` reaches 4.5:1 (ScanStatusIndicator warning text) | WCAG formula on `#9A3D00`/`#FFFFFF` = 6.90:1, `#FFB877`/`#171B21` = 10.18:1; the other indicator texts (`--dug-text`, `--dug-text-muted`, `--dug-link`, `--dug-danger`) are already pairs of `AppStylesheetTests.GetContrastPairs`; a new pair pins it (AC4) | confirmed |
| 9 | MudBlazor 9.14.0's stylesheet names buttons `mud-button-filled-<color>` / `mud-button-outlined-<color>` (`-default` for the default color) and draws the uppercase through `.mud-button`; `app.css` loads after `MudBlazor.min.css` | `~/.nuget/packages/mudblazor/9.14.0/staticwebassets/MudBlazor.min.css`; `Components/App.razor:10-11` | confirmed |
| 10 | The table pager sits outside `.mud-table-body` | `.mud-table-pagination` in `MudBlazor.min.css`; `VulnerabilityFindingsTable.razor` `PagerContent` | confirmed |
| 11 | The Stop/Restart confirm button is filled in the error color | `ContainerActionConfirmation.razor:20`, `.razor.cs:76` | confirmed |
| 12 | Row cards use `--dug-radius-md` and an uppercase label today | `app.css:775-799`; `AppStylesheetTests.cs:597-612` | confirmed |
| 13 | Page tests assert no markup of the shared components they render | `ScanStatusChipAssert` finds page chips by section, label and cell; `MyImagesTests:81` tests the page's own wrapper; `RuntimeContainersTests` clicks the first button (the page's) | confirmed |
| 14 | A text field's label sits inside the field in MudBlazor; moving it needs markup | `MudBlazor.min.css` `.mud-input-label-outlined` positions it on the border; moved to the spec's *Out of scope* | confirmed |
| 15 | A rendered `MudButton` carries the classes of fact 9 for its variant and color | to verify: the Tester's render test `AppStylesheetButtonClassesMatchRenderedButtons` (AC9), step 5 | unverified |

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `StatusToneFormatterGetStatusToneKnownValueReturnsTone` (DataRow per value of the issue's table, Q2 and Q4, mixed case); `StatusToneFormatterGetStatusToneUnknownOrEmptyValueReturnsNeutral` (`null`, `""`, `" "`, `NotSet`, `Completed`); `StatusToneFormatterGetSeverityToneKnownSeverityReturnsSameSeverity`; `StatusToneFormatterGetSeverityToneOtherValueReturnsLow` (`null`, `""`, `Unknown`, `Negligible`) | `StatusToneFormatterTests.cs` |
| AC2 | `StatusToneFormatterGetStatusToneFindingsDetectedReturnsHighestSeverity` (rows per highest severity); `StatusToneFormatterGetStatusToneFindingsDetectedWithoutKnownSeverityReturnsLow` (other only, empty, `null` summary, one-argument overload); `StatusToneFormatterGetStatusToneOtherStatusIgnoresSummary` (`Failed`, `No findings` with critical findings) | `StatusToneFormatterTests.cs` |
| AC3 | `StatusChipToneRendersToneClassAndText` (DataRow per tone, exact class); `StatusChipMarkupTextIsEncoded`; `AppStylesheetChipClassesUseTheirTokenPair` (DataRow per tone) | `StatusChipTests.cs`, `AppStylesheetSharedComponentsTests.cs` |
| AC4 | `ScanStatusIndicatorStatusRendersDotAndText` (each scan status and an unknown one: tone class, dot `aria-hidden="true"`, text); `AppStylesheetStatusIndicatorTonesUseIssueColors` (dot color, weight, text color per tone); new rows `--dug-chip-high-fg` on each ground in `GetContrastPairs` | `ScanStatusIndicatorTests.cs`, `AppStylesheetSharedComponentsTests.cs`, `AppStylesheetTests.cs` |
| AC5 | `SeverityBarAllSeveritiesRendersWeightedSegmentsLegendAndLabel`; `SeverityBarSomeSeveritiesRendersOnlyNonZero`; `SeverityBarOtherSeverityCountsAsLow` (other only, low plus other); `SeverityBarUnequalCountsKeepsEverySegment` (1 vs 500: weights 1 and 500); `SeverityBarEmptyOrMissingSummaryRendersNothing`; `AppStylesheetSeverityBarSegmentsHaveMinimumWidth` | `SeverityBarTests.cs`, `AppStylesheetSharedComponentsTests.cs` |
| AC6 | `PageHeaderTitleOnlyRendersOneHeadingWithoutOptionalParts`; `PageHeaderAllPartsRendersDescriptionActionsBreadcrumbAndTitleContent`; `PageHeaderSkeletonRendersPageHeaderShape` (replaces the `hero-panel` assertion); `AppStylesheetPageHeaderUsesDisplayFontAndMeasure` | `PageHeaderTests.cs`, `PageHeaderSkeletonTests.cs`, `AppStylesheetSharedComponentsTests.cs` |
| AC7 | `SectionPanelTitleOnlyRendersOneSectionHeadingAndContent`; `SectionPanelMetaRendersMuted`; `SectionPanelHeaderContentReplacesMeta`; `SectionPanelFlushAddsFlushClass`; `TableSkeletonRendersPanelShape` and the embedded test (replace `section-paper`); `AppStylesheetSectionPanelIsFlatBorderedSurface` | `SectionPanelTests.cs`, `TableSkeletonTests.cs`, `AppStylesheetSharedComponentsTests.cs` |
| AC8 | `AppStylesheetTableHeadIsSentenceCaseWithHairlines`; `AppStylesheetTableRowsUseInnerBorderPaddingAndTabularFigures`; `AppStylesheetFlushPanelTableHasNoOwnFrame`; `AppStylesheetRowCardLabelIsSentenceCaseFaint`; `AppStylesheetRowCardsBelowBreakpointAreFlatSurfaceCards` adapted to `--dug-radius-lg` | `AppStylesheetSharedComponentsTests.cs`, `AppStylesheetTests.cs` |
| AC9 | `AppStylesheetButtonsAreNotUppercase`; `AppStylesheetPrimaryAndSecondaryRulesMatchOnlyTheirColors` (every §8 color selector names `-primary` or `-default`, excludes `:disabled`, none names `-error`); `AppStylesheetRowIconButtonsAreBodyRowsOnly`; `AppStylesheetFieldsAreAtLeastControlHeight`; `AppStylesheetButtonClassesMatchRenderedButtons` (renders `MudButton` filled/outlined in primary, default and error color, asserts the classes the selectors rely on, fact 15); `VulnerabilityFindingsTableSearchFieldIsOutlined` | `AppStylesheetSharedComponentsTests.cs`, `VulnerabilityFindingsTableTests.cs` |
| AC10 | `VulnerabilityRescanControlButtonHasAriaLabelAndTooltip`; `VulnerabilityRescanControlRunningRescanDisablesButton` (gated scan service); existing click, failure and `Never scanned` tests kept | `VulnerabilityRescanControlTests.cs` |
| AC11 | `VulnerabilitySeverityChipsRendersStatusChipsInSeverityTones` (incl. `Unknown` low, `+N more` neutral); `VulnerabilityFindingsTableChipsUseTones` (severity, `New`, `Active`, `Resolved`); `VulnerabilityAssessmentCardChipsUseTones` (status by mapping, `+N since last scan`, `−N fixed since last scan`) | the three existing test files |
| AC12 | check: *Test* green with no page test file in `git diff --stat main...HEAD -- src/Tests` (Reviewer, step 8) | — |

The new stylesheet tests use `Helper/StylesheetReader` like `AppStylesheetTests`; that file is not split.

## Approach

**Mapping** (`UI/StatusToneFormatter.cs`, record 0079). One case-insensitive dictionary of status texts to tones: the
issue's table, Q2 and Q4; the values of different kinds do not collide (`Failed` is `Danger`, `Running` `Info`,
`Unsupported` `Neutral` in every kind). `Findings detected` takes the tone of
`VulnerabilitySeveritySummaryViewData.HighestSeverity` through `GetSeverityTone`, so a summary that is missing, empty or
holds only other severities gives `Low`. `GetCssName` maps each tone by an explicit `switch` to its lowercase class
suffix (`critical` … `neutral`; no `ToLowerInvariant`, CA1308); `StatusChip` and `ScanStatusIndicator` both use it.

**Markup** (all plain elements, encoded by Razor, classes `dug-*` in `app.css`):

- `StatusChip`: `<span class="dug-chip dug-chip--{tone}">{Text}</span>`.
- `ScanStatusIndicator`: `<span class="dug-status dug-status--{tone}"><span class="dug-status__dot" aria-hidden="true"></span><span class="dug-status__text">{Status}</span></span>`.
- `SeverityBar`: nothing for a missing summary or total 0; otherwise `<div class="dug-severity">`, then
  `<div class="dug-severity__bar" role="img" aria-label="Severity distribution: {legend}">` with one
  `<span class="dug-severity__segment dug-severity__segment--{critical|high|medium|low}" style="flex-grow: {count}">`
  per non-zero severity in order critical, high, medium, low (low = `LowCount + OtherCount`), then
  `<div class="dug-severity__legend">` with one `<span>{count} {severity}</span>` per segment; `{legend}` joins them
  with `, `. CSS: bar `display: flex`, height 8 px, radius 4 px, gap 2 px; segment `flex-basis: 0`, `min-width: 4px`;
  legend 12.5 px `--dug-text-muted`.
- `PageHeader`: `<header class="dug-page-header">`, optional `<div class="dug-page-header__breadcrumb">`, then
  `<div class="dug-page-header__main">` holding `<div class="dug-page-header__text">` (a
  `<div class="dug-page-header__title-row">` with `<h1 class="dug-page-header__title">` and the optional title
  content, then the optional `<p class="dug-page-header__description">`) and the optional
  `<div class="dug-page-header__actions">`. CSS as issue §5; the main row is a wrapping flex row, so actions move
  below the text on narrow screens; description `max-width: 70ch`.
- `SectionPanel`: `<section class="dug-panel">` (plus `dug-panel--flush`), `<div class="dug-panel__header">` with
  `<h2 class="dug-panel__title">` and either `<div class="dug-panel__header-content">` (when given) or
  `<span class="dug-panel__meta">`, then `<div class="dug-panel__body">`. CSS as issue §6; header
  `display: flex; flex-wrap: wrap; align-items: baseline; justify-content: space-between`; the body has padding
  0 20 px 20 px, none when flush.
- `PageHeaderSkeleton`: `<header class="dug-page-header">` with two `MudSkeleton`s (title 45 % × 34 px, description
  70 % × 18 px), no eyebrow skeleton. `TableSkeleton` (not embedded): `<section class="dug-panel">` with a
  `dug-panel__header` holding the title skeleton when `Title` is set and a `dug-panel__body` with the rows; embedded
  unchanged.
- `VulnerabilityRescanControl`: the `MudIconButton` gets `aria-label="Rescan vulnerabilities"` and
  `Class="dug-icon-button"`, loses `Size.Small`; the tooltip, `Disabled="@_isBusy"`, the checked text and the error
  span stay.
- Shared widgets: every `MudChip` of `VulnerabilitySeverityChips`, `VulnerabilityFindingsTable` (its private
  `GetSeverityColor` is deleted) and `VulnerabilityAssessmentCard` becomes a `StatusChip` with the spec's Q6 tone and
  the same text; the findings table's search field gets `Variant.Outlined` and `Margin.Dense`.

**Stylesheet** (`app.css`, tokens only; `AppStylesheetRulesOutsideTokenBlocksUseOnlyTokenColors` must stay green):
chip classes per issue §2 (12 px, 600, padding 1 px 8 px, `--dug-radius-sm`); indicator per issue §3 (8 px dot, gap
8 px); `.section-table` rewritten per AC8 (head cells 13 px 500 `--dug-text-muted`, `text-transform: none`,
`letter-spacing: normal`, borders top and bottom; body cells `border-bottom: 1px solid var(--dug-border-inner)`,
padding 12 px 16 px, first/last cell 20 px, `vertical-align: top`, hover row `--dug-surface-subtle`,
`font-variant-numeric: tabular-nums` on the table; `.table-secondary` 13 px muted); `.dug-panel--flush .section-table`
and its `.mud-table-container` without border, radius or background; below 960 px the row card rule takes
`--dug-radius-lg` and the `::before` label 12 px, 500, `text-transform: none`, no letter spacing, `--dug-text-faint`.
Buttons: `.mud-button-root { text-transform: none; }`; primary
`.mud-button-filled.mud-button-filled-primary:not(:disabled)`; secondary
`.mud-button-outlined.mud-button-outlined-default:not(:disabled)` and `…-primary:not(:disabled)`; row icon buttons
`.section-table .mud-table-body .mud-icon-button, .dug-icon-button` (44 × 44 px, border, radius, `--dug-icon`); no
selector names `-error`, so the outlined Stop/Restart and the filled confirm button keep MudBlazor's error colors, and
disabled buttons keep MudBlazor's disabled look. Fields: `.mud-input-control .mud-input` `min-height: 44px`;
`.mud-input-outlined-border` `--dug-border-control`, `--dug-radius-md`; `.mud-input-label` 13 px, 500.

Early draft PR: no

## Options considered

- Tone mapping placement — a new formatter (chosen), renaming `VulnerabilityDisplayFormatter`, or a tone beside each
  formatter's color: record 0079.
- One status entry point for all kinds against one per kind: the values do not collide (above), so one dictionary
  serves every kind; per-kind methods would repeat `Failed`/`Running`/`Unsupported` without a different answer.
  Severity has its own entry point because its default differs (spec Q5, E1).
- Segment widths as percentages against flex weights: percentages need rounding and a minimum-width correction in
  code; flex weights with a CSS minimum keep 1 vs 500 visible with no arithmetic (spec E6).
- Button uppercase off through the MudBlazor theme typography (`MainLayout.razor.cs`) against `app.css`: `app.css`
  keeps all §8 rules in one place and the layout untouched; it loads after MudBlazor's sheet (fact 9).
- Label above the field by CSS repositioning of MudBlazor's floating label: fragile across focus and fill states;
  moved to the page sub-issues (spec *Out of scope*).

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `UI/StatusTone.cs`, `UI/StatusToneFormatter.cs` | new |
| DockerUpdateGuard | `Components/Common/StatusChip`, `ScanStatusIndicator`, `SeverityBar`, `PageHeader`, `SectionPanel` (`.razor` + `.razor.cs`) | new |
| DockerUpdateGuard | `Components/Common/PageHeaderSkeleton.razor`, `TableSkeleton.razor`, `VulnerabilityRescanControl.razor`, `VulnerabilitySeverityChips.razor`, `VulnerabilityFindingsTable.razor(.cs)`, `VulnerabilityAssessmentCard.razor` | markup |
| DockerUpdateGuard | `wwwroot/app.css` | rules above |

## Signatures (for the Dev's skeleton)

- `public enum StatusTone` (namespace `DockerUpdateGuard.UI`), values in this order, each documented: Neutral (= 0),
  Info, Success, Warning, Danger, Critical, High, Medium, Low.
- `internal static class StatusToneFormatter`:
  - `public static StatusTone GetStatusTone(string? status)`
  - `public static StatusTone GetStatusTone(string? status, VulnerabilitySeveritySummaryViewData? severitySummary)`
  - `public static StatusTone GetSeverityTone(string? severity)`
  - `public static string GetCssName(StatusTone tone)`
- `public partial class StatusChip`: `[Parameter] public string? Text { get; set; }`, `[Parameter] public StatusTone Tone { get; set; }`
- `public partial class ScanStatusIndicator`: `[Parameter] public string? Status { get; set; }`
- `public partial class SeverityBar`: `[Parameter] public VulnerabilitySeveritySummaryViewData? Summary { get; set; }`
- `public partial class PageHeader`: `[Parameter, EditorRequired] public string Title { get; set; } = string.Empty;`,
  `[Parameter] public string? Description { get; set; }`, `[Parameter] public RenderFragment? Actions { get; set; }`,
  `[Parameter] public RenderFragment? Breadcrumb { get; set; }`, `[Parameter] public RenderFragment? TitleContent { get; set; }`
- `public partial class SectionPanel`: `[Parameter, EditorRequired] public string Title { get; set; } = string.Empty;`,
  `[Parameter] public string? Meta { get; set; }`, `[Parameter] public RenderFragment? HeaderContent { get; set; }`,
  `[Parameter] public RenderFragment? ChildContent { get; set; }`, `[Parameter] public bool Flush { get; set; }`

Private members (CSS class properties, the segment list and the label text of the severity bar) are the Dev's. Names
checked against *Writing code*: no nested type, no Flags or Enum suffix, at most two parameters, no keyword names.

Deleted: the private severity color method of `VulnerabilityFindingsTable`.
 The skeleton holds the `.razor` markup for real only for the changed
existing components' unchanged parts; the new components' markup comes with the implementation.

## Test files

New: `src/Tests/DockerUpdateGuard.Tests/StatusToneFormatterTests.cs`, `StatusChipTests.cs`,
`ScanStatusIndicatorTests.cs`, `SeverityBarTests.cs`, `PageHeaderTests.cs`, `SectionPanelTests.cs`,
`AppStylesheetSharedComponentsTests.cs`.
Adapted by the Tester: `PageHeaderSkeletonTests.cs` (`hero-panel`), `TableSkeletonTests.cs` (`section-paper`, lines 30
and 86), `AppStylesheetTests.cs` (row card radius, contrast pairs), `VulnerabilityRescanControlTests.cs`,
`VulnerabilitySeverityChipsTests.cs`, `VulnerabilityFindingsTableTests.cs`, `VulnerabilityAssessmentCardTests.cs`
(new tests; existing ones kept — they assert texts and `summary-*` classes that stay). Unchanged:
`VulnerabilityDisplayFormatterTests.cs`, `ScanStatusDisplayFormatterTests.cs` (record 0079), every page test (AC12).
No changed signature has a test call site. Files no unit test can cover: none.

## Areas

- `docs/areas/web-ui.md (+260 words)` on 3870: a *Shared display* subsection after *General* — status chips colored by
  tone from the theme's chip pairs; the tones of vulnerability statuses (with Q5 and Q7) and severities; the severity
  bar's segments, legend and spoken distribution; tables (sentence-case head, hairline rows, cards below 960 px with
  the large radius); buttons and fields (not uppercase, 44 px, error and disabled buttons keep their look); the
  per-image rescan announced as `Rescan vulnerabilities` (also in *Actions*' rescan row). *Light and dark mode*: the
  clause "filled status chips and buttons of the dark theme draw their label in the dark page color" becomes "filled
  buttons and MudBlazor status chips of the dark theme draw their label in the dark page color; the shared status
  chips take theirs from the tone's chip pair". The scan status sentence of *General* stays (pages unchanged). Below
  `AREA_MAX_WORDS`.

## Documentation updates

Dev, after the code is green:

- `docs/areas/web-ui.md` as *Areas*; *Related decisions* gains 0079.
- `docs/ARCHITECTURE.md` section 9, the `Components\Common` bullet: it also holds the status chip, scan status
  indicator, severity bar, page header and section panel, which take their tone from `UI\StatusToneFormatter`
  ([decision 0079](decisions/0079-statuses-map-to-tones-in-one-mapping-beside-the-chip-colors-of-unconverted-pages.md)).
- No README, configuration or `.squad/` change; the sweep of `docs/areas/` and `ARCHITECTURE.md` for lists of
  components, chip colors and table rules found only these two places.

## Architecture check

Pages still depend only on `IApplicationViewService`; the new components read view-model values and compute no
findings. The guarantees of `.squad/project.md` are untouched; the theme stays token-driven
([0077](../../docs/decisions/0077-the-dark-theme-tokens-apply-to-the-whole-document-while-the-layout-is-dark.md),
[0078](../../docs/decisions/0078-mudblazor-elevation-shadows-are-switched-off-in-the-theme.md)).

## Security considerations

- [x] No limits: no parsed input.
- [x] Exceptions reaching a user: none new; the rescan keeps its fixed-reason message. Status texts are rendered
  HTML-encoded (AC3, E10); the inline `style` carries only an integer count.

## Decision records

- `docs/decisions/0079-statuses-map-to-tones-in-one-mapping-beside-the-chip-colors-of-unconverted-pages.md` (Proposed)

## Out of scope / follow-ups

The spec's *Out of scope*; the page sub-issues of #450 convert the pages, remove the private mappings and, with the
last page, the two old formatters (record 0079).

## Challenge notes

Devil's Advocate, plan mode: specs/feature-452-shared-components/

The plan is sound. I found three minor problems and no major one. Each is a CSS detail the Dev and Tester can fix without changing the plan.

**What I checked and found correct**
- **No collisions in the single dictionary.** `Failed` and `Unsupported` mean the same thing in every kind of status (`UI/ApplicationViewService.cs:214-223`, `UI/VulnerabilityViewMapper.cs:194-202`).
- **Fallback to `Low` for unknown severity.** `HighestSeverity` returns `"Unknown"` or `null` when no known severity is counted (`UI/VulnerabilitySeveritySummaryViewData.cs:43-70`), so going through `GetSeverityTone` gives `Low`.
- **Page tests are not affected (fact 13, AC12).**
  - `ScanStatusChipAssert` only searches page `.section-paper` cells and the "Latest scan" summary card. The assessment card's label is "Vulnerability assessment".
  - No page test selects `.mud-chip` or icon buttons inside the shared widgets.
  - `RuntimeContainersTests` clicks the page's own `MudButton`, which comes first (`RuntimeContainers.razor:12`).
- **Widget tests do not depend on `MudChip`.** The four widget tests use no `MudChip` markup; `VulnerabilityRescanControlTests` only uses `Find("button")`.
- **Uppercase is removed.** MudBlazor's `.mud-button` sets the transform at equal specificity and `app.css` loads later, so `.mud-button-root{text-transform:none}` wins.
- **Disabled colour stays (fact 9).** `.mud-button-root:disabled` sets its colour with `!important` in `MudBlazor.min.css`.
- **Contrast pairs.** Every text token the indicator uses is already in `_textTokens` (`AppStylesheetTests.cs:103-115`) except `--dug-chip-high-fg`, which the plan adds.
- **No CSP** blocks the inline `flex-grow` style. `Breakpoint.Md` matches the 959.98 px media rule.

**Objections**

1. (minor) The primary and secondary colour rules switch off MudBlazor's hover, active and focus feedback on every page.
   - `.mud-button-filled.mud-button-filled-primary:not(:disabled)` has specificity (0,3,0), the same as MudBlazor's `.mud-button-filled.mud-button-filled-primary:hover` and `:active`/`:focus-visible` (primary-darken). Because `app.css` loads later, the plan's `background` wins in every state.
   - The same happens to `.mud-button-outlined.mud-button-outlined-primary:hover` / `.mud-button-outlined:hover`, which the `--dug-surface` secondary background beats.
   - The theme palette already sets Primary to `#2563EB`/`#7AA7FF` (`MainLayout.razor.cs:112,133`), the same values as `--dug-primary` (`app.css:29,81`).
   - **Instruction (Dev):** do not let the §8 background rules override hover, active and focus-visible. Either add `:not(:hover):not(:active):not(:focus-visible)` to the background declaration, or add matching hover/active rules built from tokens.
   - **Instruction (Tester):** add a stylesheet assertion that a filled-primary and an outlined button still have a hover background different from their resting one.

2. (minor) The 20 px padding on first and last cells will leak into the mobile row cards.
   - A rule like `.section-table .mud-table-body .mud-table-cell:first-child` has specificity (0,4,0). That beats the card rule `.section-table .mud-table-body .mud-table-cell { padding: 0.4rem 0 }` (0,3,0, `app.css:784-791`) inside `@media (max-width: 959.98px)`.
   - Result: below 960 px, the first and last lines of each card get 20 px side padding.
   - **Instruction (Dev):** put the first/last-cell padding inside `@media (min-width: 960px)`, or reset it in the card media rule.
   - **Instruction (Tester):** have `AppStylesheetRowCardsBelowBreakpointAreFlatSurfaceCards` (or a new test) assert that no rule outside the card media context sets padding on `:first-child`/`:last-child` body cells.

3. (minor) The row icon button selector in *Approach* contradicts AC9's "none of them a disabled button".
   - *Approach* gives `.section-table .mud-table-body .mud-icon-button, .dug-icon-button` without `:not(:disabled)`. The rescan button is disabled while it runs (E7, E11).
   - The colour stays disabled through MudBlazor's `!important`, but the border and size rule still match. The plan's own test `AppStylesheetPrimaryAndSecondaryRulesMatchOnlyTheirColors` fails if the Tester counts the row icon rule as a §8 colour rule.
   - **Instruction (Dev):** add `:not(:disabled)` to both row icon selectors wherever they set colour or border.
   - **Instruction (Tester):** extend the `:disabled` exclusion check to the row icon rule.

Relevant files:
- /home/user/DockerUpdateGuard/specs/feature-452-shared-components/plan.md
- /home/user/DockerUpdateGuard/src/DockerUpdateGuard/wwwroot/app.css
- /home/user/DockerUpdateGuard/src/Tests/DockerUpdateGuard.Tests/AppStylesheetTests.cs
