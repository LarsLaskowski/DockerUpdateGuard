# Plan: Top bar values differ from the flat refresh issue and mockup

Source: Issue #636
Tier: standard — the change alters what the header renders (four style values and an inline SVG size) and removes a served static file (`/logo-dg-shield.svg` answers 404 afterwards), without touching control flow or a security control.
Security areas touched: none

## Problem / root cause

PR #599 (#454) built the header with values that differ from #454 section 1–2 and the mockup
(`docs/ui-concept/flat-refresh/mockups/dashboard.html` lines 17–33), and #591 (#451) set the brand title size it kept:

- `.app-topbar__theme-toggle` (`src/DockerUpdateGuard/wwwroot/app.css:235-243`) sets size, margin and color only: no
  border, no radius. MudBlazor's icon button is frameless and round, so the toggle shows no frame.
- `.app-brand__mark` (`app.css:186-191`) and the inline SVG (`Components/Layout/MainLayout.razor:20`, `width="28"
  height="28"`) are 28 px instead of 26 px.
- `.app-brand__title` (`app.css:193-202`) is `font-size: 1.125rem` (18 px) and `letter-spacing: -0.02em` instead of
  16 px and −0.01 em.
- `.app-nav` (`app.css:204-210`) declares no gap; the mockup has `column-gap: 4px`.
- `wwwroot/logo-dg-shield.svg` was kept flat by #599 but nothing in the application references it.

Related defect found on the way, not fixed here: the mockup's toggle glyph is an 18 px hand-drawn SVG, the built toggle
shows MudBlazor's 24 px Material icon; #454 names no glyph size (*Out of scope*).

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | The toggle has no border or radius and does not carry `dug-icon-button` | `app.css:235-243`; `MainLayout.razor:28-32` `Class="app-topbar__theme-toggle"` | confirmed |
| 2 | `.dug-icon-button` has the 44 px frame with radius `--dug-radius-md`, and its `:not(:disabled)` rule also sets `color: var(--dug-icon)` | `app.css:841-852` | confirmed |
| 3 | #454 and the mockup ask for a 26 px shield, a 16 px bold title with −0.01 em, a 44 × 44 toggle with a 1 px `--dug-border` and radius `--dug-radius-md` (6 px), and the mockup's toggle color is `#16191D` (`--dug-text`) | #454 body section 1; mockup lines 19–20, 22, 32; `app.css:24,62` | confirmed |
| 4 | Shield 28 px, title 18 px / −0.02 em, no nav gap in the code | `MainLayout.razor:20`; `app.css:186-202, 204-210` | confirmed |
| 5 | `app.css` loads after MudBlazor's stylesheet, so a class rule of equal specificity wins over MudBlazor's icon button rules | `Components/App.razor:10-11` | confirmed |
| 6 | Title width in the shipped Space Grotesk: 169.3 px at 18 px/−0.02 em, 153.3 px at 16 px/−0.01 em | headless Chrome probe of the shipped woff2 (Lead, scratch copy) | confirmed |
| 7 | Today the brand and the toggle do not overlap at 400 px: the brand ends at 281.3 px, the toggle starts at 344 px (329 px with a 15 px classic scrollbar); after the fix the brand ends at 263.3 px. #451's check ran on the header before #454 rebuilt it (#591 merged before #599) | probe with `app.css` and the header markup, nav hidden as below 1360 px, padding 12 px below 600 px; the real build is AC5 | confirmed |
| 8 | At a 1360 px window the row still fits after the fix: the last link ends 32.7 px before the toggle's 28 px gap (42.6 px today); a 15 px scrollbar leaves the 1280 px content width unchanged (`max-width: 1344px` incl. padding) | same probe, 1360 and 1345 px; the real build is AC5 | confirmed |
| 9 | `column-gap` on a column flex container does not space its items, so the drawer's `.app-drawer .app-nav` (`flex-direction: column`, `app.css:263-266`) keeps its spacing; `gap` would add 4 px between drawer entries | CSS Box Alignment: `column-gap` applies between columns, `row-gap` between items of a column flexbox | confirmed |
| 10 | `logo-dg-shield.svg` is referenced only by `AppBrandAssetsTests.cs:8,47` | `git grep -n logo-dg-shield -- . ':!specs'`; no hit in `README.md`, `docs/`, `INSTALL.md`, `DOCKER.md` | confirmed |
| 11 | Decision 0081 is unreleased | added in 3568610, not an ancestor of v1.3.9, v1.3.10, v1.3.11 (`git ls-remote --tags origin`, `git merge-base --is-ancestor`) | confirmed |
| 12 | After the fix every header value of #454 sections 1–3 holds in the code except the breakpoint, which 0081 records; so 0081's "every value of the issue kept" becomes true without an edit | #454 body against `app.css:146-278` | confirmed |

## Acceptance criteria

- AC1: `.app-topbar__theme-toggle` declares `border: 1px solid var(--dug-border)` and `border-radius:
  var(--dug-radius-md)`, keeps `color: var(--dug-text)` and its 44 px size; the toggle keeps its class and does not
  get `dug-icon-button`.
- AC2: The brand shield is 26 px: `.app-brand__mark` declares `width: 26px` and `height: 26px`, and the inline SVG
  carries `width="26" height="26"`.
- AC3: `.app-brand__title` declares a font size of 16 px (`16px` or `1rem`), `letter-spacing: -0.01em` and keeps
  `font-weight: 700`.
- AC4: `.app-nav` declares `column-gap: 4px` and neither `gap` nor `row-gap`.
- AC5: On a local build of the branch head, light and dark: at a 1360 px window the header is one 60 px row with all
  eight entries and the framed toggle; at 400, 440 and 480 px the brand and the toggle do not overlap (at least the
  28 px gap between them). Screenshots before (`origin/main`) and after at 400, 440 and 1360 px, light and dark.
- AC6: `wwwroot/logo-dg-shield.svg` is deleted with its data row in `AppBrandAssetsTests`; no file outside `specs/`
  names it, and the image build's publish output still holds `favicon.svg` and no `logo-dg-shield.svg`.
- AC7: Decision 0081 claims no value the code does not have (no edit expected, fact 12).

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `AppStylesheetThemeToggleHasHairlineFrame` | `src/Tests/DockerUpdateGuard.Tests/AppStylesheetTests.cs` |
| AC2 | `AppStylesheetBrandMarkIs26PixelsSquare`; `MainLayoutBrandMarkIs26PixelsSquare` | `src/Tests/DockerUpdateGuard.Tests/AppStylesheetTests.cs`; `src/Tests/DockerUpdateGuard.Tests/MainLayoutRenderTests.cs` |
| AC3 | `AppStylesheetBrandTitleHasMockupSizeAndSpacing` | `src/Tests/DockerUpdateGuard.Tests/AppStylesheetTests.cs` |
| AC4 | `AppStylesheetNavigationRowSpacesLinksFourPixelsApart` | `src/Tests/DockerUpdateGuard.Tests/AppStylesheetTests.cs` |
| AC5 | manual: Reviewer, round 1 — runs the stamped head locally (`dotnet run` against the session's PostgreSQL) and `origin/main` in a scratch worktree, measures with Playwright in Chromium (brand right edge vs. toggle left edge at 400/440/480 px; header height 60 px and eight visible links at 1360 px; light and dark via the toggle) and saves the twelve screenshots outside the repository | — |
| AC6 | check: Reviewer — `git grep -n logo-dg-shield -- . ':!specs'` is empty and `AppBrandAssetsAreFlatOneColorShield` runs for `favicon.svg` only; Dev — *Image build check* (`.squad/stack.md`) publish lists `wwwroot/favicon.svg` and no `wwwroot/logo-dg-shield.svg` | — |
| AC7 | check: Reviewer — #454 sections 1–3 against `app.css` and `MainLayout.razor`; only the 1360 px breakpoint differs, and 0081 records it | — |

## Approach

1. `app.css`, `.app-topbar__theme-toggle`: add `border: 1px solid var(--dug-border);` and `border-radius:
   var(--dug-radius-md);`; color, size and `margin-inline-start: auto` stay. No change to `MainLayout.razor`'s toggle.
2. `.app-brand__mark`: `width: 26px; height: 26px;`. `MainLayout.razor:20`: `width="26" height="26"` (the size before
   the stylesheet applies).
3. `.app-brand__title`: `font-size: 1rem;` (16 px, the stylesheet's rem spelling) and `letter-spacing: -0.01em;`; the
   rest stays, the 399.98 px rule hiding the title stays.
4. `.app-nav`: `column-gap: 4px;` — never `gap` (fact 9).
5. Delete `src/DockerUpdateGuard/wwwroot/logo-dg-shield.svg`.

The 400 px overlap needs no rule of its own (facts 7–8); if AC5 shows one on the real build, the Reviewer reports it as
blocking and the Lead decides. Attaching the screenshots: the orchestrator adds them to the PR in step 10; if the
session cannot upload images, it hands the files to the Product Manager with the PR link.

Early draft PR: no

## Options considered

- **Toggle frame by adding `dug-icon-button` to the toggle** (the issue names it): lost — its `:not(:disabled)` rule
  turns the glyph from `--dug-text` to `--dug-icon` (fact 2), away from the mockup's `#16191D`, and #454 fixes the
  class `app-topbar__theme-toggle`.
- **Use `logo-dg-shield.svg`** (in the header as `<img>`, or as the favicon): lost — an `<img>` cannot take the dark
  theme's primary color through `currentColor`, and `MainLayoutBrandMarkIsInlineShieldInPrimaryColor` requires the
  inline mark; `favicon.svg` is already the same flat shield.
- **Keep the 18 px title and −0.02 em and record the deviation in 0081**: lost — the issue asks for the issue's
  values, the row fits at 1360 px with them (fact 8), and no reason for the deviation exists.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `wwwroot/app.css` | four rules (Approach 1–4) |
| DockerUpdateGuard | `Components/Layout/MainLayout.razor` | SVG size attributes |
| DockerUpdateGuard | `wwwroot/logo-dg-shield.svg` | deleted |
| DockerUpdateGuard.Tests | `AppStylesheetTests.cs`, `MainLayoutRenderTests.cs`, `AppBrandAssetsTests.cs` | new tests; data row removed |

## Signatures (for the Dev's skeleton)

None: the change adds or changes no API, so step 4 is skipped. The new test methods are `public void` (stylesheet)
and `public async Task` (render test) without parameters.

## Test files

- `src/Tests/DockerUpdateGuard.Tests/AppStylesheetTests.cs` — four new methods using its private helpers
  (`FindDeclarationMismatches`, `ReadPixels`, `AssertNoMismatches`); font size accepted as `16px` or `1rem`, like
  `_linkFontSizes`.
- `src/Tests/DockerUpdateGuard.Tests/MainLayoutRenderTests.cs` — one new method, rendered like
  `MainLayoutBrandMarkIsInlineShieldInPrimaryColor`.

Existing test code: `AppBrandAssetsTests.cs` — the Tester removes the `logo-dg-shield.svg` `DataRow` (line 47) and the
file name from the class summary (line 8) in step 5, with the deletion. `AppStylesheetHeaderRowIsOneNonWrappingLineOfContentWidth`,
`AppStylesheetSetsTextAndDisplayFonts` and `MainLayoutBrandMarkIsInlineShieldInPrimaryColor` read no value this change
alters and stay unchanged.

Files of the change no unit test can cover: none.

## Areas

- `docs/areas/layout-navigation.md (+45 words)`: under *Layout*, after the brand-link item, one item: the header shows
  the 26 px shield and the product name at 16 px, the navigation links 4 px apart and the dark-mode toggle as a 44 px
  square button with a hairline frame; below 400 px the product name is hidden and the shield stays.

## Documentation updates

- `docs/areas/layout-navigation.md` — as *Areas*, Dev, written against the built CSS.
- `docs/areas/web-ui.md`, `docs/ARCHITECTURE.md`, `README.md`: none (sweep: no brand size, gap, toggle frame or
  `logo-dg-shield` in them; no value is kept different, so no deviation to record).
- PR description: before/after screenshots (AC5), as `docs/CONTRIBUTING.md` asks for UI changes.

## Architecture check

No guarantee of `.squad/project.md` or `docs/ARCHITECTURE.md` is touched: styling and a static asset only; the UI
layer's token model (`ARCHITECTURE.md`, *Design tokens*) is used as is.

## Security considerations

- [x] No limits.
- [x] None: no exception path changes.

## Decision records

- none: the fix restores the values #454 and 0081 already state; removing an unused asset is routine.

## Out of scope / follow-ups

- The toggle glyph size (18 px in the mockup, 24 px Material icon built): #454 names no glyph size; no follow-up
  proposed unless the Product Manager asks for it.

## Challenge notes

Devil's Advocate, plan mode, for specs/issue-636/plan.md: the plan holds up. I have one minor objection.

**What I checked:**
- **Code values:** the plan's numbers match the code.
  - `/home/user/DockerUpdateGuard/src/DockerUpdateGuard/wwwroot/app.css`:
    - lines 186-191: `.app-brand__mark` is 28 px.
    - lines 193-202: `.app-brand__title` is 1.125rem with -0.02em.
    - lines 204-210: `.app-nav` has no gap.
    - lines 235-243: the toggle has no border or radius.
    - lines 841-852: `.dug-icon-button:not(:disabled)` sets `color: var(--dug-icon)`. That supports the plan's reason for not adding the class.
  - `/home/user/DockerUpdateGuard/src/DockerUpdateGuard/Components/Layout/MainLayout.razor` line 20: the SVG is `width="28" height="28"`.
- **Mockup:** `/home/user/DockerUpdateGuard/docs/ui-concept/flat-refresh/mockups/dashboard.html` lines 19-33 confirm 26 px, 16 px / -0.01em, `column-gap: 4px`, and a toggle with a 1px #E3E6EB border, 6px radius and #16191D color.
- **The toggle rules will apply:**
  - `/home/user/DockerUpdateGuard/src/DockerUpdateGuard/Components/App.razor` lines 10-11 load MudBlazor.min.css before app.css.
  - In MudBlazor 9.14.0, `.mud-icon-button` sets `border-radius:50%` and `.mud-button-root` sets `border:0`. Both are single-class rules, so the new rules in app.css win.
  - MudBlazor sets `*{box-sizing:border-box}`, so the 1 px border keeps the toggle at 44 px.
- **Drawer spacing (fact 9):** `.app-drawer .app-nav` (app.css:263-266) is a column flexbox, so `column-gap` leaves the drawer's spacing unchanged.
- **Unused asset (fact 10):** `git grep logo-dg-shield` outside `specs/` finds only `AppBrandAssetsTests.cs` lines 8 and 47.
- **Other rules for these classes:** the only other one is the 399.98 px rule that hides `.app-brand__title` (app.css:1489-1493). No other media query sets the brand or nav sizes.
- **Existing tests:** none pins 28 px, 1.125rem or -0.02em for the brand. `AppStylesheetSetsTextAndDisplayFonts` (AppStylesheetTests.cs:477-479) checks only font-family and weight 700, so it stays green.
- **Decision 0081** (`/home/user/DockerUpdateGuard/docs/decisions/0081-the-navigation-row-shows-from-1360-px-and-a-drawer-below.md`): it names only the breakpoint as a deviation. After the fix its claim "every value of the issue kept" is true without an edit.
- **Area document:** the issue says to record deviations in `docs/areas/web-ui.md`. The plan keeps no deviation, and 0081 points to `docs/areas/layout-navigation.md`, so writing there is right.

**Objection:**
- `minor`: AC4's "neither `gap` nor `row-gap`" cannot be checked through `ReadGap`. That helper (AppStylesheetTests.cs:1104-1115) maps `column-gap` to a `gap` key, so a test built on it cannot tell `column-gap: 4px` from `gap: 4px`. Instruction for the Tester: in `AppStylesheetNavigationRowSpacesLinksFourPixelsApart`, check the raw `StylesheetReader.GetDeclarations(css, ".app-nav")`. Assert that `column-gap` is `4px` and that neither a `gap` nor a `row-gap` key is present. Do not use `ReadGap` for this test. Why minor: the Tester can follow this without any change to the plan.
