# Plan: Flat refresh 1/9 — design tokens, typography and MudBlazor theme

Source: Issue #451 | [spec.md](spec.md)
Tier: standard — a visible behavior change of the UI (stylesheet, theme, a shipped font) that creates, changes or removes no security control
Security areas touched: none

## Problem / root cause

See [spec.md](spec.md), *Problem*.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | No file but `app.css` references a `--dug-*` property | `grep -rn "dug-…"` over `*.razor`, `*.cs`, `*.css`, `*.js` of the host: only `app.css` (the `dug-rail-*` hits are class names) | confirmed |
| 2 | Removed tokens are used by five rules besides the ones that go: received sparkline, `.table-link`, name-icon-link hover, warning card icon, `.summary-remediation--warning` | `app.css` lines 426–427, 557, 609, 710, 746 | confirmed |
| 3 | Page titles are `MudText Typo.h3` (14), entity names `Typo.h4` in a section header (5 pages), section titles `Typo.h5`; `.page-header h1` and `.section-header h2` match nothing | grep of `Typo.h[1-6]` under `Components/` | confirmed |
| 4 | MudBlazor 9.14.0 defaults: Roboto stack, every contrast text white in both palettes, `Default` .875rem/1.43, `Body1` 1rem/1.5, `H4` 2.125rem | scratch probe of `new MudTheme()`, `PaletteLight`, `PaletteDark` | confirmed |
| 5 | A typography without a font family takes `Default`'s; families with spaces are quoted; `Shadows.Elevation` (26 entries) feeds `--mud-elevation-N` | scratch probe of `MudThemeProvider.BuildTheme()` | confirmed |
| 6 | Filled buttons' shadows are literals in `MudBlazor.min.css` (`.mud-button-filled`, `:hover`, `:active`), not elevation variables | `MudBlazor.min.css` 9.14.0 | confirmed |
| 7 | The popover, dialog and snackbar providers sit beside `MudLayout` | `MainLayout.razor` lines 3–8 | confirmed |
| 8 | Every token-table text and chip pair of #451 passes 4.5:1; white on the dark Info, Success, Warning, Error, Primary reads 1.8–2.4:1, `#0F1216` 7.9–10.2:1 | WCAG formula over the issue's values (Lead, scratch script) | confirmed |
| 9 | The font and its OFL text are in `docs/ui-concept/flat-refresh/mockups/fonts/` (22,288 bytes) | `ls -la` | confirmed |
| 10 | `.dockerignore` keeps `wwwroot/fonts/*` and a `.txt` | `.dockerignore`: `*.md` at the root, `docs/` | confirmed |
| 11 | `HostProjectDirectory.GetPath()` resolves `src/DockerUpdateGuard` from the test output | `Helper/HostProjectDirectory.cs` | confirmed |
| 12 | No Content-Security-Policy header limits fonts | grep `Content-Security-Policy` in `src` | confirmed |
| 13 | An unsupported `:has()` inside `:is()` drops only that branch | Selectors Level 4, *forgiving selector list* | confirmed |

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `AppStylesheetContainsNoBlurGradientOrElevationShadow`, `AppStylesheetContainsNoRemovedToken`, `AppStylesheetHasNoDarkRuleBesideTokenBlock`, `AppStylesheetRulesOutsideTokenBlocksUseOnlyTokenColors` | `AppStylesheetTests.cs` |
| AC2 | `AppStylesheetRootBlockHoldsEveryLightToken`, `AppStylesheetDarkBlockHoldsEveryDarkToken`, `AppStylesheetDarkBlockAppliesToDocumentWhileLayoutIsDark`; manual: compact menu muted text in dark mode (below) | `AppStylesheetTests.cs` |
| AC3 | `AppStylesheetDeclaresSpaceGroteskFontFace`; `AppPreloadsShippedSpaceGroteskFont`, `AppAndStylesheetReferenceNoExternalAddress` | `AppStylesheetTests.cs`; `AppTests.cs` |
| AC4 | `MainLayoutThemeUsesInterAndSpaceGroteskTypography`; `AppStylesheetSetsTextAndDisplayFonts`; manual: rendered fonts | `MainLayoutRenderTests.cs`; `AppStylesheetTests.cs` |
| AC5 | `MainLayoutThemeCarriesLightPaletteAndRadius`, `MainLayoutThemeInDarkModeCarriesDarkPaletteAndContrastTexts` | `MainLayoutRenderTests.cs` |
| AC6 | `AppStylesheetTokenPairsReachMinimumContrast` (one row per pair and theme), `MainLayoutThemeStatusColorsReachMinimumContrast`; `ContrastRatioCalculateBlackOnWhiteReturnsTwentyOne`, `ContrastRatioCalculateSameColorReturnsOne` for the helper | `AppStylesheetTests.cs`, `MainLayoutRenderTests.cs`, `ContrastRatioTests.cs` |
| AC7 | `AppStylesheetInteractionRulesNeitherMoveNorScale`, `AppStylesheetKeepsReducedMotionRule`; manual: screenshots (below) | `AppStylesheetTests.cs` |
| AC8 | `MainLayoutThemeSwitchesOffElevationShadows`; `AppStylesheetFlattensFilledButtonsAndBordersFloatingLayers`; manual: screenshots | `MainLayoutRenderTests.cs`; `AppStylesheetTests.cs` |
| AC9 | the existing `MainLayoutRenderTests` and `MainLayoutTests`, unchanged | — |
| AC10 | check: the Reviewer reads ARCHITECTURE §9 and `web-ui.md` against the code in step 8 | — |

`StylesheetReaderTests` covers the helper, its line-ending normalizer with CRLF input first (`docs/UNIT_TESTS.md`,
*Tests that read repository documents*): `app.css` and `App.razor` are checked out with CRLF.

Manual (AC2, AC4, AC7, AC8, AC9): the orchestrator runs the branch head locally (`dotnet run` of the host against a
development database) and takes the pull request's before and after screenshots — Dashboard, Runtime Containers and
a detail page, light and dark, at 1360 px and 400 px wide, plus the top bar's compact menu open in dark mode and a
keyboard-focused metric card — on the stamped head before step 8; the Reviewer checks them against S1–S8, E4, E5,
E8 in round 1.

## Approach

Layout: no new output; every value comes from the issue's tables, the spec and this section.

**Font.** Copy `SpaceGrotesk-Variable-latin.woff2` and `SpaceGrotesk-OFL.txt` from
`docs/ui-concept/flat-refresh/mockups/fonts/` to `src/DockerUpdateGuard/wwwroot/fonts/` unchanged. `@font-face`
`"Space Grotesk"`, `url("fonts/SpaceGrotesk-Variable-latin.woff2") format("woff2")`, weight `300 700`, normal,
`font-display: swap`, after Inter's. `App.razor`: a second preload line after Inter's, same form,
`@Assets["fonts/SpaceGrotesk-Variable-latin.woff2"]`.

**Tokens.** `:root` holds every light value of #451 section 1 (also radii and font stacks) plus `--dug-transition`;
the dark block, selector `:is(.dug-dark, :root:has(.dug-dark))` (E8, [0077](../../docs/decisions/0077-the-dark-theme-tokens-apply-to-the-whole-document-while-the-layout-is-dark.md)),
holds the dark values. Hex values in upper case as in the issue (tests compare case-insensitively). The seven
removed tokens and every `.dug-dark …` rule go; replacements of the use sites as the spec's *Open questions* say.

**Rules** (`app.css`, outside the token blocks only `var(--dug-…)`, `inherit`, `transparent`, `currentColor`,
`color-mix` of a token; `box-shadow` only `inset` or `none`):
- `body`: `--dug-font-text`, `0.875rem`, line height `1.45`. `.app-layout`: `--dug-bg-page`.
- Panels (`.hero-panel`, `.metric-card`, `.section-paper`, `.empty-state-panel`, `.summary-card`, `.mud-paper.app-topbar`):
  `--dug-surface`, `1px solid --dug-border`, `--dug-radius-lg`, no shadow, no blur. The `::before` stripes, the
  tinted backgrounds of hero, accent, warning and danger cards go; `.metric-card--warning .metric-value` /
  `--danger .metric-value` take `--dug-attention` / `--dug-danger`, their icons too. Top-bar meta cards:
  `--dug-surface-subtle`.
- Hover/press: `.metric-card-link:hover .metric-card` only `border-color: --dug-border-control`;
  `.metric-card-link:focus-visible .metric-card` the 2 px `--dug-primary` outline at 2 px, `.metric-card-link:focus-visible`
  no own outline; no `transform` in any hover or `:active` rule (cards, nav links, `.mud-button-root`); transitions
  only of `border-color` and `background-color`; `.mud-button-root:focus-visible` keeps its outline. The rule
  `.metric-card:focus-visible, .summary-card:focus-visible` drops those two selectors.
- Filled buttons and floating layers ([0078](../../docs/decisions/0078-mudblazor-elevation-shadows-are-switched-off-in-the-theme.md)):
  `.mud-button-filled` with `:hover`, `:active`, `:focus-visible` → `box-shadow: none`; `.mud-popover`, `.mud-dialog`
  → `border: 1px solid var(--dug-border)`.
- Drawer (`.app-drawer .mud-drawer-content`): `--dug-surface`, `border-right: 1px solid --dug-border`, no shadow;
  brand title, nav links, version value in `--dug-text`; `.nav-section-label`, version label `--dug-text-muted`;
  `.mud-nav-link.active` weight 600, color `--dug-text`, background `--dug-surface-subtle`, no border or shadow;
  hover background `--dug-surface-subtle`. `.app-brand__logo` loses its shadow.
- Typography in CSS: `.metric-value` and `.app-brand__title` `--dug-font-display`, weight 600; the dead rules
  `.page-header h1, …` and `.section-header h2` are deleted (the theme sizes the headings).
- Tables: `.section-table .mud-table-container` `--dug-surface`, `--dug-border`; head cells' bottom border
  `--dug-border`; `.table-link` and `:hover` `--dug-link` (hover underlined); below 960 px row cards `--dug-surface`,
  `--dug-border`, `--dug-radius-md`, rails as `inset` alone.
- Sparklines: `--dug-chart-cpu`, `-memory`, `-net-rx`, `-net-tx`.
- `prefers-reduced-motion` block unchanged.

**Theme** (`MainLayout.razor.cs`, field `_theme`, still private):
- `LayoutProperties.DefaultBorderRadius = "6px"`; `Shadows = new Shadow { Elevation = 26 × "none" }`.
- `Typography`: Inter stack `["Inter", "Segoe UI", "Arial", "Helvetica", "sans-serif"]`, Space Grotesk stack
  `["Space Grotesk", "Inter", "Segoe UI", "Arial", "sans-serif"]`. `Default` and `Body1`: Inter, `.875rem`, `1.45`,
  `400`. `H1`, `H2`: Space Grotesk (sizes default). `H3`: Space Grotesk, `1.75rem`, `600`, `-0.02em`, line height
  `1.2`. `H4`: Space Grotesk, `1.25rem`, `600`, `0`, `1.3`. `H5`: `.9375rem`, `600`, `0`, `1.4` (Inter by default).
- `PaletteLight`: the #451 values; `Secondary` `#5B6471`; `Divider`, `LinesDefault` `#E3E6EB`; `TableLines`
  `#EEF0F3`; `LinesInputs` `#C9CED6`; `TableHover` `#FAFBFC`; contrast texts stay white.
- `PaletteDark`: the #451 values; `Secondary` `#9BA5B3`; `Divider`, `LinesDefault` `#272D36`; `TableLines`
  `#20262E`; `LinesInputs` `#3A424E`; `TableHover` `#1B2027`; `PrimaryContrastText`, `SecondaryContrastText`,
  `InfoContrastText`, `SuccessContrastText`, `WarningContrastText`, `ErrorContrastText` `#0F1216`.
The two stacks are private constants or static readonly arrays of `MainLayout` (one definition each); the CSS stacks
are the same text.

**Test helpers** (Tester, `Helper/`): `StylesheetReader` reads a host file through `HostProjectDirectory`, normalizes
`\r\n`, finds a rule by its exact selector text and reads its custom properties; `ContrastRatio` computes the WCAG
ratio of two `#RRGGBB` colors. `AppStylesheetTests` keeps the expected token table of #451 (both themes) as data
rows; the pairs of N3 are: `--dug-text`, `-text-muted`, `-text-faint`, `-icon`, `-primary`, `-link`, `-attention`,
`-danger`, `-success`, `-info` each on `--dug-bg-page`, `-surface`, `-surface-subtle`; `--dug-on-primary` on
`--dug-primary`; each chip `-fg` on its `-bg`. The theme test pairs each status color (Primary, Secondary, Info,
Success, Warning, Error) with its contrast text in both palettes. A dark-mode render uses the existing toggle path of
`MainLayoutRenderTests` (`CreateContext`, the `.app-topbar__theme-toggle` click) and reads `MudThemeProvider`'s
`Theme` and `IsDarkMode`.

Early draft PR: no

## Options considered

- E8: the selector on the document root (chosen), a wrapper element around providers and layout, or the class on
  `<html>` by script — see [0077](../../docs/decisions/0077-the-dark-theme-tokens-apply-to-the-whole-document-while-the-layout-is-dark.md).
- E4: theme-wide `none` elevations (chosen), per-surface CSS overrides, `Elevation="0"` in the markup — see
  [0078](../../docs/decisions/0078-mudblazor-elevation-shadows-are-switched-off-in-the-theme.md).
- Removed tokens as aliases until 9/9: lost, see spec *Open questions*.
- Theme in its own type (`ApplicationTheme.Create()`): lost — one consumer, the render test reaches it through
  `MudThemeProvider`, and a new type adds API for nothing.
- A test reading `app.css` linked into the test output by the test `.csproj`: lost — `HostProjectDirectory` already
  serves the shipped files without a build change.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `wwwroot/app.css` | tokens and rules as *Approach* |
| DockerUpdateGuard | `wwwroot/fonts/SpaceGrotesk-Variable-latin.woff2`, `SpaceGrotesk-OFL.txt` | new, copied |
| DockerUpdateGuard | `Components/App.razor` | preload line |
| DockerUpdateGuard | `Components/Layout/MainLayout.razor.cs` | `_theme` initializer, two font-stack constants |
| DockerUpdateGuard.Tests | `AppStylesheetTests`, `AppTests`, `StylesheetReaderTests`, `ContrastRatioTests`, `Helper/StylesheetReader`, `Helper/ContrastRatio`; `MainLayoutRenderTests` | new; new tests added |

## Signatures (for the Dev's skeleton)

None: the production change adds no member another type calls (the theme stays the private field `_theme`). The test
helpers are the Tester's (step 5), internal static classes without nested types: `StylesheetReader.ReadHostFile`,
`NormalizeLineEndings`, `GetRuleBody`, `GetCustomProperties`; `ContrastRatio.Calculate` (two `#RRGGBB` strings,
returns `double`).

## Test files

`src/Tests/DockerUpdateGuard.Tests/AppStylesheetTests.cs`, `AppTests.cs`, `StylesheetReaderTests.cs`,
`ContrastRatioTests.cs`, `Helper/StylesheetReader.cs`, `Helper/ContrastRatio.cs` (new);
`MainLayoutRenderTests.cs` (new tests, existing ones unchanged).

Existing test code that calls a changed signature: none.

Files of the change no unit test can cover: none in the coverage scope. `app.css` and the font are no coverage
pathspecs; the `App.razor` preload line is one changed `.razor` line no test renders (`App` needs the full host),
which the covered `_theme` lines outweigh in the new-code figure.

## Areas

- `docs/areas/web-ui.md` (3638 words, +110 words): *Light and dark mode* gains the rules of the spec's *Area
  documents* (flat themes from one set of design values, 4.5:1, self-hosted fonts and styles, dark values on menus
  and dialogs too, no shadows, floating layers bordered); *Related decisions* lists 0077 and 0078.

## Documentation updates

Written by the Dev once the code is green, against that code:
- `docs/areas/web-ui.md`: as *Areas*.
- `docs/ARCHITECTURE.md`, section 9: the design-system sentence becomes the token layer in `app.css` (light in
  `:root`, dark block reaching the whole document, linked to 0077), the MudBlazor theme in `MainLayout` mirroring it
  with elevations off (0078), and the two self-hosted fonts (Inter for text, Space Grotesk for titles and figures).
- The sweep found no other enumeration: no `README.md`, `INSTALL.md` or `DOCKER.md` text names fonts, colors or the
  theme; `docs/ui-concept/flat-refresh/README.md` stays the concept. No changelog file (release notes come from the
  PR label, `enhancement`). No edit of `.squad/project.md` or *Test doubles* (the helpers are no doubles).

## Architecture check

No guarantee of `.squad/project.md` is touched: no I/O, data, integration or layering change; wiring stays in the
host. Theme state stays in `MainLayout` (`dug-dark` on the layout, storage key unchanged). ARCHITECTURE §9 is updated
as above.

## Security considerations

- [x] No limits: the change parses no input.
- [x] No exception reaches a user-visible message: none.
- The font is a passive static asset under the SIL OFL 1.1, served from the application; no external host, no script,
  no package.

## Decision records

- `docs/decisions/0077-the-dark-theme-tokens-apply-to-the-whole-document-while-the-layout-is-dark.md` (Proposed)
- `docs/decisions/0078-mudblazor-elevation-shadows-are-switched-off-in-the-theme.md` (Proposed)

## Out of scope / follow-ups

As the spec's *Out of scope*; the detail page's chart series colors go with #456.

Image build check (Dev, before step 8): the change adds static web assets and edits a `.razor` file, so the Dev runs
the *Image build check* of `.squad/stack.md` and lists `publish/wwwroot/fonts/` with the Space Grotesk file and its
license.

## Challenge notes

Devil's Advocate, plan mode, specs/feature-451-flat-refresh-tokens/

The plan holds up. I checked these claims myself and they are true:
- **Five use sites (fact 2).** The removed tokens are used by exactly five rules outside the ones that get deleted: `/home/user/DockerUpdateGuard/src/DockerUpdateGuard/wwwroot/app.css` lines 426–427, 557, 609, 710 and 746. Line 392 is the accent stripe, which is removed anyway. No `.razor`, `.cs` or `.js` file references a `--dug-*` property.
- **Headings (fact 3).** The code has 14 `Typo.h3` (including Error and NotFound), 5 `Typo.h4` (the entity names), 31 `Typo.h5` and no h1 or h2. Every h5 is a section-header title except the top-bar brand title, and `.app-brand__title` sets its own font-size (app.css line 141), so the theme's new H5 does not resize it. `.page-header h1` (line 346) and `.section-header h2` (line 523) match no element.
- **Button shadows (fact 6).** In `MudBlazor.min.css` 9.14.0 the shadows of `.mud-button-filled` and its `:hover`, `:focus-visible` and `:active` states are literal values. No color variant (`-primary` and so on) sets its own shadow. `app.css` is linked after `MudBlazor.min.css` (`App.razor` lines 9–10), so a `box-shadow: none` with the same specificity wins.
- **Providers (fact 7).** The popover, dialog and snackbar providers sit beside `MudLayout` (`MainLayout.razor` lines 3–8). The drawer is the only `Elevation="1"` in the markup. `ContainerActionConfirmation` is a `MudDialog`, which keeps MudBlazor's literal dialog shadow and gains the border, so E4 holds.
- **Contrast.** I recomputed the theme pairs: white on the light Primary, Secondary, Info, Success, Warning and Error is 5.17 to 6.70:1. `#0F1216` on the dark status colors is 7.87 to 10.19:1.
- **Files (facts 9, 10, 12).** The font file is 22,288 bytes and its license text is next to it. `.dockerignore` excludes only `*.md`, `docs/` and secrets, not `wwwroot/fonts`. No Content-Security-Policy exists in `src`.
- **No-change outcome.** None applies: the feature does not exist yet and no accepted record covers it.

Objections:

1. **minor:** Scope the floating-layer border rule to `.mud-popover:not(.mud-tooltip), .mud-dialog`, not bare `.mud-popover`. Why: MudBlazor renders `MudTooltip` as a popover carrying the `mud-tooltip` class, and this app uses tooltips (`RuntimeContainerDetail.razor` lines 44, 390, 442; `ObservedImageDetail.razor` line 197; `MyImageDetail.razor` line 181). They are dark-grey (`.mud-tooltip-default` uses `--mud-palette-gray-darker`), so bare `.mud-popover` would put a hairline around them and their arrow that no criterion asks for. My evidence for the tooltip markup is indirect: the CSS gives `.mud-tooltip` its own z-index, which only makes sense on the popover element, and the class names appear in the 9.14.0 DLL. The Dev should confirm it with the rendered markup while doing the screenshots: hover a digest on the Runtime Container detail page in both themes.
