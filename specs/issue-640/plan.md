# Plan: Fonts are downloaded twice and theme values are not tied to the tokens

Source: Issue #640
Tier: standard — the preload fix changes what the browser downloads on every page load (behavior), and the stylesheet gains two tokens and changes six declarations; no security control is involved.
Security areas touched: none

## Problem / root cause

1. `Components/App.razor:8-9` preloads `@Assets["fonts/InterVariable.woff2"]` and
   `@Assets["fonts/SpaceGrotesk-Variable-latin.woff2"]`, which resolve to the fingerprinted endpoints
   (`fonts/InterVariable.jdjq86kn40.woff2`), while `wwwroot/app.css:3` and `:11` load the plain
   `url("fonts/….woff2")`. A preload serves only a request of the same URL, so each font is fetched twice.
2. `MainLayout.razor.cs` repeats token values as literals in `_theme`, `_textFonts` and `_displayFonts`; the theme tests
   (`MainLayoutRenderTests.cs:1026-1099`) compare it with a third copy of literals, never with `app.css`.
3. `docs/ARCHITECTURE.md:407` says every rule outside the token blocks "uses tokens only"; only colors are tested
   (`AppStylesheetRulesOutsideTokenBlocksUseOnlyTokenColors`). Literals: radius `4px` (`app.css:623`, `.dug-severity__bar`),
   `3px` (`:1840` `.dug-meter`, `:1846` `.dug-meter__fill`), `2px` (`:669` `.dug-severity__swatch`, a related literal
   the issue misses), the monospace stack (`:1165` `.dug-mono`, `:1773` `.docker-instances-table__endpoint`), and font
   sizes everywhere (`28px` at `:710` and `:2059`).
4. `--dug-text-faint` (`app.css:26`, `:81`) equals `--dug-text-muted` in both themes; used at `:393` and `:1440`.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | `@Assets[…]` of a font resolves to a fingerprinted route | Release build in a scratch worktree: `DockerUpdateGuard.staticwebassets.endpoints.json` has `fonts/InterVariable.jdjq86kn40.woff2` with `label` `fonts/InterVariable.woff2` (same for Space Grotesk); `@Assets` maps a label to its fingerprinted route | confirmed |
| 2 | The build does not rewrite `url()` in `app.css` | the compressed build copy `obj/Release/net11.0/compressed/…-2ax9ctibbq.gz` still holds `url("fonts/InterVariable.woff2")` | confirmed |
| 3 | A relative preload `fonts/x.woff2` and the stylesheet's `url("fonts/x.woff2")` resolve to the same URL | `App.razor:6` `<base href="/" />`; `app.css` is in the `wwwroot` root (`@Assets["app.css"]` → `/app.2ax9ctibbq.css`), so both resolve to `/fonts/x.woff2` | confirmed |
| 4 | The plain font endpoint answers `Cache-Control: max-age=3600, must-revalidate`, the fingerprinted one `max-age=31536000, immutable` | endpoints manifest of fact 1 | confirmed |
| 5 | Every palette slot `MainLayout` sets equals a token of the same theme (mapping in *Approach*), the dark contrast texts equal dark `--dug-bg-page`, the stacks equal `--dug-font-text`/`--dug-font-display`, the radius `--dug-radius-md` | `MainLayout.razor.cs:55-175` against `app.css:17-121` | confirmed |
| 6 | `AppPreloadsShippedSpaceGroteskFont` checks line form, order and file existence, not URL equality | `AppTests.cs:44-66` | confirmed |
| 7 | No test checks that a referenced `var(--dug-*)` is declared | grep of the test project | confirmed |
| 8 | A `6px` high bar and its fill render identically with radius `3px` and `4px` | headless Chrome screenshots (scale 4, fills 5 px and 70 px wide) byte-identical; a `1px` control differs. CSS clamps radii that exceed the box | confirmed |
| 9 | No razor or C# file references a `--dug-*` token; no other `*radius`/`font-family` literal exists outside the token blocks and `@font-face` (`0`, `50%`, `font: inherit` excepted) | grep of `src/DockerUpdateGuard` and `app.css` | confirmed |
| 10 | Several tokens share values in both themes by role (`--dug-scan-partial`/`--dug-sev-medium`, `--dug-chart-cpu`/`--dug-primary`, `--dug-chip-info-fg`/`--dug-info`) | `app.css:17-121` | confirmed |
| 11 | Each font is requested once on a cold load after the fix, with no "preloaded but not used" warning | to verify: AC5, orchestrator, step 7 | unverified |

## Acceptance criteria

- AC1: `App.razor` preloads each font of an `@font-face` rule of `app.css` exactly once, with an `href` equal to that
  rule's `url()` text (no `@Assets`), keeping `as="font" type="font/woff2" crossorigin`; it keeps `<base href="/" />`
  and links `@Assets["app.css"]`; every preloaded file exists in `wwwroot`.
- AC2: A test fails when a value of the MainLayout theme and its token differ: each palette slot of the mapping, in
  both palettes, equals its token in that theme (dark: `:root` overridden by the dark block); Default and Body1 font
  families equal `--dug-font-text`, H1–H4 `--dug-font-display`; `DefaultBorderRadius` equals `--dug-radius-md`. The
  theme tests hold no color or font-stack literals.
- AC3: Outside `:root`, the dark block and `@font-face`, every `*radius` declaration of `app.css` is a
  `var(--dug-radius-*)` reference, `0` or `50%`, and every `font-family`/`font` declaration a `var(--dug-font-*)`
  reference or `inherit`. `:root` gains `--dug-radius-xs: 2px` and `--dug-font-mono: ui-monospace, SFMono-Regular,
  Menlo, Consolas, monospace`. `docs/ARCHITECTURE.md` §9 states exactly the three enforced kinds (colors, radii, font
  families) and that sizes and spacing are literal.
- AC4: `--dug-text-faint` is neither declared nor referenced; its two uses take `--dug-text-muted`. Every
  `var(--dug-*)` referenced in `app.css` is declared in `:root`, every token of the dark block is declared in
  `:root`, and every `:root` token whose value is a hex color is declared in the dark block too.
- AC5: On a cold load in a browser, each `.woff2` is requested once and the console shows no "preloaded but not used"
  warning.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `AppPreloadsEveryFontUnderItsFontFaceUrl` (new); `AppPreloadsShippedSpaceGroteskFont` (adapted) | `src/Tests/DockerUpdateGuard.Tests/AppTests.cs` |
| AC2 | `MainLayoutThemePaletteAndRadiusMatchTokens` (new, `[DataRow(false)]`, `[DataRow(true)]`); `MainLayoutThemeUsesInterAndSpaceGroteskTypography` (adapted) | `src/Tests/DockerUpdateGuard.Tests/MainLayoutRenderTests.cs` |
| AC3 | `AppStylesheetRulesOutsideTokenBlocksUseOnlyTokenRadii`, `AppStylesheetRulesOutsideTokenBlocksUseOnlyTokenFonts` (new); `AppStylesheetRootBlockHoldsEveryLightToken` (adapted) | `src/Tests/DockerUpdateGuard.Tests/AppStylesheetTests.cs` |
| AC4 | `AppStylesheetContainsNoRemovedToken` (adapted), `AppStylesheetEveryReferencedTokenIsDeclaredForBothThemes` (new) | `src/Tests/DockerUpdateGuard.Tests/AppStylesheetTests.cs` |
| AC5 | manual: the orchestrator, headless Chrome of the session over the DevTools protocol (network and console log, cache disabled) against a Release run of the stamped head (`dotnet run -c Release --project src/DockerUpdateGuard` with a local PostgreSQL), loading `/`; where the application cannot start in the session, the Product Manager in the browser dev tools on a local build of the same head | — |

New tests carry this plan's ids; adapted ones keep theirs and add this plan's. AC2's tests and
`AppStylesheetEveryReferencedTokenIsDeclaredForBothThemes` are guards that pass on the current code: deferred to step
6 (`.squad/routing.md`, step 5). The others fail on the current code once written or adapted.

## Approach

Early draft PR: no

**Fonts (Dev, `App.razor`).** Lines 8-9 become `<link rel="preload" href="fonts/InterVariable.woff2" as="font"
type="font/woff2" crossorigin />` and the same for `fonts/SpaceGrotesk-Variable-latin.woff2`; nothing else in the file
changes. The AC1 test reads the `@font-face` `src` values through `StylesheetReader.GetRules`, extracts each `url("…")`
target, extracts the `href` of every `<link rel="preload" … as="font"` line of `App.razor`, and compares both lists as
multisets; it also asserts `<base href="/" />` and the `@Assets["app.css"]` link, which make the equal text an equal
URL (fact 3). The adapted existing test takes the new line form in its two constants and its path pattern.

**Stylesheet (Dev, `app.css`).** In `:root`, after `--dug-radius-sm`, add `--dug-radius-xs: 2px;`; after
`--dug-font-display`, add `--dug-font-mono: ui-monospace, SFMono-Regular, Menlo, Consolas, monospace;`. Then
`.dug-severity__bar`, `.dug-meter`, `.dug-meter__fill` take `border-radius: var(--dug-radius-sm)` (identical rendering,
fact 8), `.dug-severity__swatch` `var(--dug-radius-xs)`, `.dug-mono` and `.docker-instances-table__endpoint`
`font-family: var(--dug-font-mono)`. Delete `--dug-text-faint` from both blocks; lines 393 and 1440 use
`var(--dug-text-muted)` (same values: no visible change).

**Tests (Tester).** The AC3 tests take the rules of `StylesheetReader.GetRules` minus `:root`, the dark selector and
`@font-face` (the filter of the color test, shared as one private helper of `AppStylesheetTests`), and report each
declaration whose name ends in `radius` with another value than `0`, `50%` or a `var(--dug-radius-` reference, and each
`font-family` or `font` declaration that is neither `inherit` nor holds a `var(--dug-font-` reference. The AC4 guard
collects `var\(\s*(--dug-[\w-]+)` over the whole stylesheet without comments and checks the three rules of AC4 with
`ThemeTokenReader.ReadLightTokens` and `ReadDarkBlockTokens`. The AC2 test maps each slot to its token, for both
palettes: Primary `--dug-primary`; Secondary, TextSecondary `--dug-text-muted`; Info `--dug-info`; Success
`--dug-success`; Warning `--dug-attention`; Error `--dug-danger`; Background `--dug-bg-page`; Surface,
AppbarBackground, DrawerBackground `--dug-surface`; DrawerText, TextPrimary `--dug-text`; Divider, LinesDefault
`--dug-border`; TableLines `--dug-border-inner`; LinesInputs `--dug-border-control`; TableHover `--dug-surface-subtle`;
dark only, the six status `*ContrastText` slots `--dug-bg-page`. Tokens come from `ThemeTokenReader.ReadLightTokens` or
`ReadDarkTokens`; colors compare through the existing `ToHex`. A font stack token is split with
`StylesheetReader.SplitTopLevel(value, ',')` and its quotes removed, in a new helper
`internal static string[] GetFontStack(Dictionary<string, string> tokens, string name)` of `ThemeTokenReader`; the
typography test takes its stacks from it and the fields `_interStack` and `_spaceGroteskStack` go. The two literal
palette tests are deleted; the light contrast texts they pinned (MudBlazor's defaults, which the theme does not set)
stay covered by `MainLayoutThemeStatusColorsReachMinimumContrast`.

`MainLayout.razor.cs` keeps its literals unchanged.

## Options considered

- Fonts: plain-address preload (chosen); `@font-face` inline in `App.razor` with `@Assets` URLs; a separate
  fingerprinted font stylesheet; no preload — why each lost: [0095](../../docs/decisions/0095-fonts-are-preloaded-under-the-plain-address-the-stylesheet-loads-them-from.md).
- Statement of §9: tokenize radii and fonts and state the three kinds (chosen); reword to colors only (the issue's
  alternative); tokens for sizes and spacing — [0096](../../docs/decisions/0096-outside-the-token-blocks-colors-radii-and-font-families-are-token-references.md).
- Swatch radius: new `--dug-radius-xs` (chosen) over `--dug-radius-sm`, which turns the 8 px swatch into a circle, a
  visible change the issue does not ask for.
- Theme: a test tying the literals to the tokens (chosen); palette values as `var(--dug-*)` strings lost because the
  slots are `MudColor` values computed on the server, where a CSS variable has no value; reading `app.css` at startup
  to build the theme lost for coupling startup to a stylesheet parser for a check a test does.
- Alias guard: a general test that no two tokens share their values in both themes lost: role tokens share values on
  purpose (fact 10); `--dug-text-faint` joins the removed-token list instead.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `Components/App.razor` | preload `href`s |
| DockerUpdateGuard | `wwwroot/app.css` | two tokens added, one removed, six declarations |
| DockerUpdateGuard.Tests | the test files below, `Helper/ThemeTokenReader.cs` | tests, helper |

## Signatures (for the Dev's skeleton)

None: no production API changes; step 4 is skipped. The test helper `GetFontStack` of *Approach* is the Tester's.

## Test files

`src/Tests/DockerUpdateGuard.Tests/AppTests.cs`, `MainLayoutRenderTests.cs`, `AppStylesheetTests.cs`,
`Helper/ThemeTokenReader.cs`.

Existing tests whose input this change alters, adapted by the Tester in step 5:
- `AppStylesheetTests`: `_tokens` loses the `--dug-text-faint` row and gains `("--dug-radius-xs", "2px", null)` and the
  `--dug-font-mono` row; `_textTokens` loses `--dug-text-faint`; `_removedTokens` gains it.
- `AppStylesheetSharedComponentsTests`: `AppStylesheetSeverityBarSegmentsHaveMinimumWidth` expects
  `var(--dug-radius-sm)` for the bar radius (exact, not as a length); `AppStylesheetSharedComponentsSeveritySwatchesUseSeverityTokens`
  `var(--dug-radius-xs)`; `AppStylesheetRowCardLabelIsSentenceCaseFaint` becomes
  `AppStylesheetRowCardLabelIsSentenceCaseMuted` expecting `var(--dug-text-muted)`.
- `AppStylesheetListPagesTests`: `AppStylesheetListPagesEndpointIsMonospaceSmall` expects `var(--dug-font-mono)` (its
  `Contains("monospace")` would fail on the reference); `AppStylesheetListPagesMemoryMeterUsesTokensAndSize` adds
  `border-radius: var(--dug-radius-sm)` for track and fill.
- `MainLayoutRenderTests`: `MainLayoutThemeCarriesLightPaletteAndRadius` and
  `MainLayoutThemeInDarkModeCarriesDarkPaletteAndContrastTexts` are deleted (replaced by the AC2 test).

Files no unit test can cover: none. If the *Coverage gate* counts the changed `App.razor` lines as coverable and
uncovered (the document root is not rendered by a test today), the Tester's coverage pass renders it or the line goes
to the Lead (*Loop limits*, Coverage gate fails).

## Areas

- `docs/areas/web-ui.md (+22 words)`, 4935 words now, below `AREA_MAX_WORDS` after the change: *Light and dark
  mode*, the font bullet says the browser requests each font file once per page load (+7); *Related decisions* gains
  0095 (+15).

## Documentation updates

Dev, once the code is green:
- `docs/ARCHITECTURE.md` §9, *Design tokens*: the sentence "Every rule outside the two token blocks uses tokens only"
  becomes the rule of AC3 (colors, radii other than `0`/`50%`, font families other than `inherit` are token
  references; sizes and spacing are literal), linking 0096; the token list gains the monospace stack. *Fonts*: "`App.razor`
  preloads both files" gains "under the address the stylesheet loads them from, so each is requested once", linking
  0095. *MudBlazor theme*: "it mirrors the tokens" becomes "it repeats the token values, and a test compares each
  palette color, font stack and the radius with its token".
- `docs/areas/web-ui.md` as *Areas* says.
- No `README.md`, changelog or `.squad/` change.

The Dev runs the *Image build check* (`App.razor` and `app.css` are content and static web assets,
`.squad/stack.md`).

## Architecture check

§9's token layer and the theme stay as they are; the change makes §9's claims true and tested. No guarantee of
`.squad/project.md` is touched; the page still loads nothing from another host (the preload stays relative).

## Security considerations

- [x] No limits.
- [x] No exception reaches a user-visible message.

## Decision records

- `docs/decisions/0095-fonts-are-preloaded-under-the-plain-address-the-stylesheet-loads-them-from.md` (Proposed)
- `docs/decisions/0096-outside-the-token-blocks-colors-radii-and-font-families-are-token-references.md` (Proposed)

## Out of scope / follow-ups

- Tokens for font sizes and spacing (0096, option 3): no follow-up issue unless the Product Manager wants a size scale.
- Deriving the MudBlazor theme from the stylesheet at build time.

## Challenge notes

I checked the plan against the code and found one minor objection and no major ones.

**What the code confirms**
- **Fonts.** `App.razor:6` has `<base href="/" />`, and lines 8-9 preload through `@Assets[...]`. `app.css:3` and `:11` load plain `url("fonts/…")` paths. With the fix, both resolve to `/fonts/x.woff2` and both are fetched anonymous CORS, so the preload will be reused.
- **Stylesheet literals.** The list matches a grep of `app.css`: radius `4px` at :623, `2px` at :669, `3px` at :1840 and :1846, the mono stack at :1165 and :1773, and `font: inherit` at :983. `0` (:468) and `50%` (:565) are the only other radius literals.
- **Removed token.** `--dug-text-faint` is declared at :26 and :81 and used at :393 and :1440. It equals `--dug-text-muted` in both themes.
- **Fact 8 holds by arithmetic.** On a 6 px high box, a 4 px radius is scaled to at most 3 px, so `var(--dug-radius-sm)` renders the same as `3px` at any width.
- **Theme mapping.** The *Approach* mapping matches every slot in `MainLayout.razor.cs:55-175` against `app.css:17-121`, including the dark contrast texts equal to dark `--dug-bg-page`.
- **AC4 rule on hex tokens.** Every hex token in `:root` also appears in the dark block today, so the AC4 guard passes on the current code as the plan claims.
- **Parser.** `StylesheetReader.GetRules` returns `@font-face` as its own selector and recurses into `@media`. The `:root`/dark/`@font-face` filter already exists at `AppStylesheetTests.cs:397`.
- **Tests to adapt.** The plan names all of them: `AppTests.cs:23,28,37` (constants and path regex), `AppStylesheetSharedComponentsTests.cs:193,237,544-554`, `AppStylesheetListPagesTests.cs:188`, and `AppStylesheetTests.cs:57,82,106`. The two literal palette tests at `MainLayoutRenderTests.cs:1026-1099` are the only ones holding palette literals. The contrast test at :1110 has none, so AC2's "no literals" clause can be met.
- **Scope.** The host project has no scoped `.razor.css` files and no inline `style=` with radius or font, so `app.css` is the whole stylesheet.

**Objection**

1. minor. The §9 rewrite must keep the "no blur, gradient or drop shadow" clause. Why: AC3 and *Documentation updates* say §9 should state "exactly the three enforced kinds (colors, radii, font families)". Read literally, that drops the second half of the sentence at `docs/ARCHITECTURE.md:407-408`, which is already enforced by the test at `src/Tests/DockerUpdateGuard.Tests/AppStylesheetTests.cs:246` (no blur, no gradient, no box shadow other than `none` or an inset line). Instruction for the Dev: when replacing "uses tokens only", keep "with no blur, gradient or drop shadow" next to the colors/radii/font-families rule and the note that sizes and spacing are literal.
