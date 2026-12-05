# Plan: Status, chart and severity colors differ only in hue, not in lightness

Source: Issue #631
Tier: standard — changes the visible palette and the markup of three shared UI elements (behavior a user sees), and touches no security control.
Security areas touched: none

## Problem / root cause

The severity, scan and network chart tokens were taken verbatim from #451 (`src/DockerUpdateGuard/wwwroot/app.css:35-41,
58-59` light, `:86-92, 109-110` dark) without checking them against the rule of #450 that colors told apart also differ
in lightness, and the three places that use them carry the meaning by color alone: the scan strip segments
(`Components/Pages/Dashboard.razor:34-38`, status only in the color and a `title`), the network lines
(`Components/Common/ResourceHistoryChart.razor:9-15`, `Components/Pages/RuntimeContainers.razor:94-99`, no dash, no
legend) and the severity legend (`Components/Common/SeverityBar.razor:10-15`, no swatch). No test computes the contrast
of graphic tokens; `AppStylesheetTests.AppStylesheetTokenPairsReachMinimumContrast` covers text pairs only.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | The issue's pair ratios (1.00, 1.13, 1.01, 1.10, 1.23, 1.36) and surface ratios (2.15, 1.58, 2.31, 1.58, 2.16) | WCAG formula over the token values on `main` (same formula as `Tests/Helper/ContrastRatio.cs`) | confirmed |
| 2 | Two more graphics miss 3:1, not named in the issue: dark severity low `#4A5361` 2.22:1 and the dark pending segment (`--dug-border-control` `#3A424E`) 1.70:1 on `#171B21` | same computation; a related defect, fixed here | confirmed |
| 3 | Scan strip: which run has which status is shown only by color and `title`; the strip is named by the counts (`role="img"`, `FormatStripLabel`) and a visible count line follows | `Dashboard.razor:34-55`, `UI/DashboardScanStripFormatter.cs:60-63`; per run color-only, the counts already text | confirmed |
| 4 | Network chart and the list's network sparkline have no dash, legend or label per line | `ResourceHistoryChart.razor:9-15`, `RuntimeContainers.razor:96-99`, `app.css:1026-1036, 1213-1219` | confirmed |
| 5 | The severity legend has no swatch | `SeverityBar.razor:10-15` | confirmed |
| 6 | "The dark severity order is the reverse of light" | luminance: light critical darkest, dark critical lightest; deliberate per `docs/ui-concept/flat-refresh/README.md:96-97` (the most severe stands out in both), so the plan orders by contrast against the surface (AC3) | confirmed |
| 7 | `docs/ARCHITECTURE.md` §9 holds token tables | `docs/ARCHITECTURE.md:390-460` names the token layer but no values; no ARCHITECTURE change | refuted |
| 8 | The light values come verbatim from #451 | `AppStylesheetTests.cs:46-48` ("Tokens of issue #451 section 1") | confirmed |
| 9 | Pending draws with `--dug-border-control`, which also borders the fields; running draws with `--dug-primary` | `app.css:1582-1588`, `:790, 823, 936`; pending gets its own token | confirmed |
| 10 | No rule may draw a gradient (no stripes); an `inset` box-shadow is allowed | `AppStylesheetTests.AppStylesheetContainsNoBlurGradientOrElevationShadow`, `FindElevationShadows` (`:1070-1078`) | confirmed |
| 11 | `StylesheetReader.GetDeclarations` finds a selector inside a selector list | `Tests/Helper/StylesheetReader.cs:200-215` | confirmed |
| 12 | With `--dug-primary` fixed ((L+0.05) 0.203), a light palette keeping running 1.5:1 from the three result colors exists (succeeded 0.305–0.35, partial ≤ 0.135, failed ≤ 0.090), but with partial sharing medium's value it pushes critical to ≤ 0.060 and moves every approved light value; the approved palette gives running/succeeded/partial/failed 1.63/1.04/2.39 (today 2.40/2.40/2.03), dark 1.49/1.57 (today 1.07/1.06) | arithmetic on (L+0.05) over the approved values; the earlier "no such palette" was wrong (challenge 1) | confirmed |
| 13 | The severity bar and the scan strip sit on `--dug-surface` panels, not on hovered table rows | `Dashboard.razor:157`, `Vulnerabilities.razor:36`, `SectionPanel` | confirmed |
| 14 | `stroke-dasharray: 4 3` stays visible as a dash on a path with `vector-effect: non-scaling-stroke` in a stretched `viewBox` (chart ≈300 px, sparkline 96 px) | to verify: Dev, step 6, headless Chrome screenshot of a static HTML copy of both SVGs with `app.css`, light and dark, path in the report; AC5 rests on the declaration only | unverified |

## Acceptance criteria

- AC1: In both themes (the `:root` block; the dark block over it) each pair reaches at least 1.5:1 WCAG contrast:
  `--dug-sev-critical`/`-high`, `-high`/`-medium`, `-medium`/`-low`; `--dug-scan-succeeded`/`-partial`,
  `-partial`/`-failed`, `-succeeded`/`-failed`; `--dug-chart-net-rx`/`-tx`.
- AC2: In both themes each of `--dug-sev-critical`, `-high`, `-medium`, `-low`, `--dug-scan-succeeded`, `-partial`,
  `-failed`, `-pending`, `--dug-chart-net-rx`, `-tx` reaches at least 3:1 against `--dug-surface`.
- AC3: In both themes the contrast against `--dug-surface` falls strictly from critical over high and medium to low.
- AC4: The two token blocks hold exactly the palette of *Approach* (approved by the Product Manager); every other
  token keeps its value.
- AC5: The rules of `.dug-history-chart__line--network-tx` and `.runtime-containers-table
  .runtime-containers-table__sparkline-line--network-tx` declare `stroke-dasharray: 4 3`; neither received rule
  declares a dash.
- AC6: A network `ResourceHistoryChart` renders, after the range line, `span.dug-history-chart__legend` with two
  `span.dug-history-chart__legend-item` in the order `↓ received`, `↑ sent` (text content), each starting with an
  empty `span.dug-history-chart__swatch.dug-history-chart__swatch--network-rx` / `--network-tx` with
  `aria-hidden="true"`; a CPU or memory chart renders no legend. The rx swatch rule draws `border-top: 2px solid
  var(--dug-chart-net-rx)`, the tx swatch `border-top: 2px dashed var(--dug-chart-net-tx)`.
- AC7: Each `SeverityBar` legend entry is a `span.dug-severity__legend-item` whose text stays `{count} {name}` and
  whose first child is an empty `span.dug-severity__swatch.dug-severity__swatch--{name}` with `aria-hidden="true"`;
  the swatch rule of each severity sets `background: var(--dug-sev-{name})`.
- AC8: The dashboard strip renders as `ol.dug-scan-strip` with `aria-label` = `FormatStripLabel` of the counts and no
  `role`; one `li` per run, newest first, with the segment classes and `title` as today, holding a
  `span.dug-visually-hidden` whose text is `FormatSegmentTitle(scan)`. The `.dug-scan-strip` rule sets `margin: 0`,
  `padding: 0`, `list-style: none`; the pending segment rule sets `background: transparent` and `box-shadow: inset 0 0
  0 2px var(--dug-scan-pending)`.
- AC9: The running segment rule keeps `background: var(--dug-primary)` and sets `box-shadow: inset 0 0 0 2px
  var(--dug-surface)`, so a running run is told apart from the result colors by shape as well as hue.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `AppStylesheetColorSeparationNeighborPairsDifferInContrast` (DynamicData: theme × pair) | `AppStylesheetColorSeparationTests.cs` |
| AC2 | `AppStylesheetColorSeparationGraphicTokensReachContrastOnSurface` (theme × token) | `AppStylesheetColorSeparationTests.cs` |
| AC3 | `AppStylesheetColorSeparationSeverityContrastFallsFromCriticalToLow` (DataRow light, dark) | `AppStylesheetColorSeparationTests.cs` |
| AC4 | `AppStylesheetRootBlockHoldsEveryLightToken`, `AppStylesheetDarkBlockHoldsEveryDarkToken` (rows adapted, `[TestCategory("AC4")]` added) | `AppStylesheetTests.cs` |
| AC5 | `AppStylesheetRuntimeContainerDetailSentLineIsDashed`; `AppStylesheetRuntimeContainersSentSparklineIsDashed` | `AppStylesheetRuntimeContainerDetailTests.cs`; `AppStylesheetRuntimeContainersTests.cs` |
| AC6 | `ResourceHistoryChartNetworkRendersLegendWithSwatches`, `ResourceHistoryChartCpuAndMemoryRenderNoLegend`; `AppStylesheetRuntimeContainerDetailLegendSwatchesUseLineTokens` | `ResourceHistoryChartTests.cs`; `AppStylesheetRuntimeContainerDetailTests.cs` |
| AC7 | `SeverityBarLegendEntriesStartWithSwatch`; `AppStylesheetSharedComponentsSeveritySwatchesUseSeverityTokens` | `SeverityBarTests.cs`; `AppStylesheetSharedComponentsTests.cs` |
| AC8 | `DashboardScanPanelRendersRunsAsListWithStatusText`; `AppStylesheetDashboardScanStripResetsListStyle`, `AppStylesheetDashboardPendingSegmentIsOutlined` | `DashboardRenderTests.cs`; `AppStylesheetDashboardTests.cs` |
| AC9 | `AppStylesheetDashboardRunningSegmentIsRinged` | `AppStylesheetDashboardTests.cs` |

Thresholds as named constants in the new class: 1.5 (neighbors), 3.0 (graphics). An assert message names the theme,
both tokens and the computed ratio, as `AppStylesheetTokenPairsReachMinimumContrast` does.

## Approach

Early draft PR: no

**Palette** (approved by the Product Manager as proposed, option A with the 1.5:1 threshold, 2026-12-05). Computed: light neighbors
1.59 / 1.56 / 1.58, scan 1.57 / 2.47 / 3.89, network 1.59; dark 1.53 / 1.52 / 1.55, scan 1.56 / 2.33 / 3.63, network
1.61; lowest against the surface 3.16 (light low), 3.13 (dark succeeded).

| Token | Light now → new | Dark now → new |
| ----- | --------------- | -------------- |
| `--dug-sev-critical` | `#7A1C12` → `#66180F` | `#FF7B72` → `#FFC3BE` |
| `--dug-sev-high` | `#D9480F` → `#94310A` | `#E0762B` → `#E8975E` |
| `--dug-sev-medium` | `#E8A33D` → `#9A6412` | `#A67C1F` → `#AC8120` |
| `--dug-sev-low` | `#C9CED6` → `#8692A3` | `#4A5361` → `#5E6A7B` |
| `--dug-scan-succeeded` | `#9FB3C8` → `#7B93AD` | `#46566B` → `#576A84` |
| `--dug-scan-partial` | `#E8A33D` → `#9A6412` | `#E0A23D` → `#AC8120` |
| `--dug-scan-failed` | `#7A1C12` → `#66180F` | `#FF7B72` → `#FFC3BE` |
| `--dug-scan-pending` (new) | `#5B6471` | `#9BA5B3` |
| `--dug-chart-net-rx` | `#0F766E` → `#0B554F` | `#4FD1C5` (kept) |
| `--dug-chart-net-tx` | `#B54708` (kept) | `#F2A54A` → `#DB7E10` |

Partial keeps sharing medium's value and failed critical's, as today. Chip tokens and `--dug-attention` stay. The new
token sits after `--dug-scan-failed` in both blocks.

**Scope of the lightness rule.** Running (`--dug-primary`) stays out of AC1 (fact 12): in the light theme it shares
partial's lightness, so it gets a shape cue instead, a 2px inner ring of `--dug-surface` around its fill (AC9; an
`inset` box-shadow is allowed, fact 10; the ring reaches 5.17:1 light and 7.24:1 dark against the fill). Pending is a
hollow outline (AC8). The 3:1 is against `--dug-surface` (fact 13).

**Markup and rules (Dev).**
- `SeverityBar.razor`: each legend entry becomes `<span class="dug-severity__legend-item"><span class="dug-severity__swatch dug-severity__swatch--@segment.Name" aria-hidden="true"></span>@segment.Count @segment.Name</span>`.
  CSS: the four `.dug-severity__segment--{name}` rules become selector lists with `.dug-severity__swatch--{name}` (one
  rule per severity, no copy); `.dug-severity__legend-item` `display: inline-flex; align-items: center; gap: 6px`;
  `.dug-severity__swatch` `width: 8px; height: 8px; border-radius: 2px; flex: none`.
- `ResourceHistoryChart.razor`: under `@if (Kind == ResourceHistoryChartKind.Network)`, after the range span, the
  legend of AC6 (rx item first). CSS: `.dug-history-chart__legend` `display: flex; gap: 12px; color:
  var(--dug-text-muted); font-size: 12px`; `.dug-history-chart__legend-item` `display: inline-flex; align-items:
  center; gap: 6px`; `.dug-history-chart__swatch` `display: inline-block; width: 16px; height: 0`, and the two
  modifier rules of AC6. `stroke-dasharray: 4 3` added to both tx line rules (AC5).
- `Dashboard.razor`: the strip of AC8; `FormatStripLabel` now names the list. CSS of AC8 and AC9;
  `.dug-scan-strip__segment` keeps its rule.

Layout of the new output: the chart legend is one muted line under the range line, received before sent; the severity
swatch stands before each legend text. Nothing else moves.

## Options considered

1. Threshold 1.5:1 (taken; approved by the Product Manager) against 1.4:1 (closer to #451, harder to tell apart) and 3:1 (unreachable for four
   severities, record 0087).
2. Severity order by contrast against the surface (taken, keeps README:96-97) against one luminance direction in both
   themes (the dark low segment would stand out most).
3. Scan strip cue: a list with each run's text and an outlined pending segment (taken) against stripes (gradients are
   banned, fact 10) and a glyph per problem segment (its own contrast against every fill in a 24 px segment).
4. Network: dash in CSS plus a legend in the chart (taken) against a `stroke-dasharray` attribute in two razor files
   (the colors already live in CSS rules per class) and a legend only (the list's sparklines would keep no cue).
5. Running separated by lightness: rejected. Changing `--dug-primary` would change links and buttons; a palette that
   places the light result colors around running exists (fact 12) but moves every approved light value again and
   darkens critical to near black, so it would need a new Product Manager approval for a cue a shape gives as well.
   Taken: the inner ring of AC9.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `wwwroot/app.css` | token values, new token, swatch/legend/strip rules, dashes |
| DockerUpdateGuard | `Components/Common/SeverityBar.razor` | legend items with swatches |
| DockerUpdateGuard | `Components/Common/ResourceHistoryChart.razor` | network legend |
| DockerUpdateGuard | `Components/Pages/Dashboard.razor` | strip as list |

## Signatures (for the Dev's skeleton)

None: markup and stylesheet only; no member is added, changed or deleted. Step 4 does not apply.

## Test files

`src/Tests/DockerUpdateGuard.Tests/AppStylesheetColorSeparationTests.cs` (new), and in the same folder
`AppStylesheetTests.cs`, `AppStylesheetRuntimeContainerDetailTests.cs`, `AppStylesheetRuntimeContainersTests.cs`,
`AppStylesheetSharedComponentsTests.cs`, `AppStylesheetDashboardTests.cs`, `ResourceHistoryChartTests.cs`,
`SeverityBarTests.cs`, `DashboardRenderTests.cs`.

Shared helper (Tester): the token reading of `AppStylesheetTests` (`GetRootTokens`, `GetDarkBlockTokens`,
`GetEffectiveDarkTokens`, `GetColor`) moves to `Tests/Helper/ThemeTokenReader.cs` (internal static; `ReadLightTokens()`,
`ReadDarkTokens()` returning the effective dark set, `GetColor(tokens, name)`), used by both classes, so no second copy
exists; `StylesheetReaderTests`-style tests for it are not needed beyond its use.

Existing tests whose input a criterion changes (all Tester, step 5, no signature change):
- `AppStylesheetTests._tokens`: the rows of the ten changed tokens adapted and a new row `("--dug-scan-pending",
  "#5B6471", "#9BA5B3")` added — the two block tests reject no extra token, so only a row makes AC4 cover all eleven
  (AC4).
- `AppStylesheetDashboardTests.AppStylesheetDashboardScanSegmentsUseStatusTokens`: the `pending` row moves to AC8's
  outline test.
- `DashboardRenderTests.DashboardScanPanelRendersStripCountsProblemLineAndLink` (`div.dug-scan-strip`, `span`
  segments, `role="img"`) and `DashboardScanPanelWithoutRunsRendersEmptyText` (its `div.dug-scan-strip` null check
  would pass vacuously: `.dug-scan-strip`).
- `SeverityBarTests` and `VulnerabilitiesRenderTests.cs:736`: `.dug-severity__legend span` now matches the swatches
  too; read `.dug-severity__legend-item`.
- `ResourceHistoryChartTests`, `RuntimeContainerDetailRenderTests`: unchanged (selectors still unique).

Files no unit test can cover: none.

## Areas

- `docs/areas/web-ui.md` (4743 words, +120 words): *Light and dark mode* gains the separation rule (1.5:1 between
  colors told apart, 3:1 for segments and lines against the panel surface, severity contrast falling from critical);
  the severity bar bullet adds the swatch per legend entry; *Last 10 scans* replaces "announced as an image named by
  the counts" by the list named by the counts whose runs carry the tooltip text, the pending run drawn as an
  outline and the running run with an inner ring; *Related decisions* lists 0087.
- `docs/areas/detail-pages.md` (2143 words, +40 words): *Resource history charts*: the sent line is dashed in the
  charts and the list's sparklines; under a network chart's range line the legend `↓ received` / `↑ sent` with a solid
  and a dashed swatch.

## Documentation updates

All Dev, after the code is green:
- the two area documents above;
- `docs/ui-concept/flat-refresh/README.md`: the *Severity bar and scan strip* and *Charts* tables take the new values
  (a `Scan pending` row added, dark network values added), the sentence at :96-97 says severities and scan statuses
  differ by at least 1.5:1 and reach 3:1 against the surface, linking record 0087; one sentence that the mockups keep
  the earlier values;
- `docs/ARCHITECTURE.md`: none (fact 7). `README.md`, `.squad/project.md`, `docs/UNIT_TESTS.md`: none.

*Criteria verified only in CI*: the change edits `.razor` files and a static web asset, so the Dev runs the *Image
build check* of `.squad/stack.md` before step 8.

## Architecture check

No guarantee of `.squad/project.md` is touched; the token layer keeps its two blocks (decision 0077) and tones keep
their one mapping (0079).

## Security considerations

- [x] No limits.
- [x] No exception reaches a user-visible message: none.

## Decision records

- `docs/decisions/0087-colors-told-apart-differ-in-contrast-and-never-carry-the-meaning-alone.md` (Proposed)

## Challenge

1. Major — fact 12 was wrong and the approved palette brings running and partial to equal lightness in the light
   theme, with no non-color cue for running. Accepted: fact 12 corrected with the measured ratios, option 5 and
   record 0087 (options 6, *Decision*, *Consequences*) rewritten; running gets the inner ring of AC9 with its
   stylesheet test. The approved palette stays, so no new Product Manager approval is needed: a palette around
   running would move every light value again (option 5).
2. Minor — the block tests reject no extra token, so `--dug-scan-pending` needs its own `_tokens` row. Accepted: named
   for the Tester under *Test files*.

## Out of scope / follow-ups

- The chip colors and `--dug-attention` (text pairs, already covered by AC6 of the refresh tests).
- The static mockups under `docs/ui-concept/flat-refresh/mockups/` keep the earlier values.
