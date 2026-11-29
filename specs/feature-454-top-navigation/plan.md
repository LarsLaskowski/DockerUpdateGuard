# Plan: App shell with a top navigation instead of the drawer

Source: Issue #454 | [spec.md](spec.md)
Tier: standard — a behavior change of the layout and the navigation that creates, changes or removes no security control.
Security areas touched: Logging and telemetry of external data (the `LoadNavigation` log call moves from `NavMenu` to `MainLayout`, the `LoadDashboardSummary` one goes); Secrets in configuration (`MainLayout` reads whether the Docker Hub PAT is set, as `NavMenu` does today; only the resulting flag is persisted)

## Problem / root cause

Feature: [spec.md](spec.md).

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | The layout is a responsive `MudDrawer` at `Breakpoint.Lg` holding `NavMenu`, a floating top bar and a `MudContainer` | `Components/Layout/MainLayout.razor:9-17,20-89` | confirmed |
| 2 | The drawer starts open | `MainLayout.razor.cs:178` (`_drawerOpen = true`) | confirmed |
| 3 | The layout loads the dashboard summary on init, on every navigation and on every refresh signal, and persists it under `MainLayout.DashboardSummary` | `MainLayout.razor.cs:23,272-283,397-412` | confirmed |
| 4 | `NavMenu` evaluates the My Images condition and calls `HasBaseImagesAsync` in `OnInitializedAsync` on both the prerender and the interactive render, nothing persisted | `NavMenu.razor.cs:150-155`; `Components/App.razor` (`Routes @rendermode="InteractiveServer"`) | confirmed |
| 5 | The version is resolved in `NavMenu.ResolveDisplayVersion` | `NavMenu.razor.cs:104-143` | confirmed |
| 6 | `GetDashboardSummaryAsync` and `DashboardSummaryViewData` are used only by `MainLayout`, `MainLayoutRenderTests`, `MainLayoutTests` and `ApplicationTelemetryTests:265` | `grep -rn "DashboardSummary" src` | confirmed |
| 7 | MudBlazor's stylesheet sets `*{box-sizing:border-box}`, so the mockup's content-box `max-width: 1280px; padding: 0 32px` becomes `max-width: 1344px` | `MudBlazor.min.css` 9.14.0; `mockups/dashboard.html:17,37` | confirmed |
| 8 | 1360 px is no MudBlazor breakpoint; `IBrowserViewportService.SubscribeAsync(Guid, Action<BrowserViewportEventArgs>, ResizeOptions?, bool)` reports the window width, with `ResizeOptions.NotifyOnBreakpointOnly` (default `true`) | `MudBlazor.xml` 9.14.0 | confirmed |
| 9 | A temporary `MudDrawer` draws an overlay and closes on a click on it (`OverlayAutoClose`, default `true`) | `MudBlazor.xml` 9.14.0, `MudDrawer.OverlayAutoClose` | confirmed |
| 10 | A temporary `MudDrawer` does not close on Escape by itself | to verify: the Tester's AC4 Escape test fails in step 5 before the layout's handler exists (`MudBlazor.xml` documents no Escape handling; the plan adds the handler either way) | unverified |
| 11 | The real viewport service raises the callback when the window crosses 1360 px with `NotifyOnBreakpointOnly = false` | to verify: manual (no browser in the session), the Dev in step 6 on a local run (Chrome, resize across 1360 px with the drawer open, then narrow again), result in `log.md` | unverified |
| 12 | The N1 widths (row wraps at 1280 px, fits at 1360 px) hold for the built layout | to verify: manual (spec N1 measured the mockup only), the Dev in step 6, viewport 1360 px with all eight entries and a classic scrollbar, plus N2's widths in both themes, result in `log.md` | unverified |
| 13 | Today's `.page-container` side padding is 24 px, 16 px at ≤ 960 px, 12 px below 600 px | `wwwroot/app.css:338-340,1105-1111,1198-1231` | confirmed |
| 14 | `favicon.svg` and `logo-dg-shield.svg` carry a gradient and the letters DG; the header uses `<img src="logo-dg-shield.svg">`, its only consumer | the two files; `MainLayout.razor:29`; `grep -rn logo-dg-shield src` | confirmed |
| 15 | The existing stylesheet tests pin `.mud-paper.app-topbar`, `.app-drawer .mud-drawer-content`, the `.mud-navmenu.app-nav-menu` link rules and `.app-brand__title` weight 600 | `AppStylesheetTests.cs:377,505,539-550` | confirmed |
| 16 | `web-ui.md` has 4899 words | count of whitespace-separated words | confirmed |

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `MainLayoutRendersHeaderWithBrandNavigationAndThemeToggle`; `AppStylesheetWideLayoutHidesMenuButtonAndDrawer`; `AppStylesheetHeaderRowIsOneNonWrappingLineOfContentWidth`; manual: Dev, local run, fact 12 | `MainLayoutRenderTests.cs`; `AppStylesheetTests.cs` |
| AC2 | `NavMenuRendersEntriesInOrderWithLabels` (DataRow per condition pair); `MainLayoutRendersSameEntriesInRowAndDrawer`; `MainLayoutCallsBaseImageCheckOnce`; `MainLayoutWithPersistedNavigationDoesNotCheckBaseImagesAgain`; `MainLayoutBaseImageCheckFailureHidesEntryAndLogs`; `NavMenuEntriesAreLinksWithoutInteractivity` | `NavMenuTests.cs`; `MainLayoutRenderTests.cs`; `MainLayoutPersistentStateTests.cs` |
| AC3 | `NavMenuIsActiveMatchesEntryRoute` (DataRows: `""`/`""`, `vulnerabilities`, `vulnerabilities?page=2`, `runtime-containers/a/b`, `observed-images/1`, `error`, `not-found`, `vulnerabilities-x`, `Vulnerabilities`); `NavMenuOnDashboardMarksOnlyDashboard`; `NavMenuOnHiddenEntryDetailMarksNoEntry` | `NavMenuTests.cs` |
| AC4 | `MainLayoutDrawerStartsClosed`; `MainLayoutMenuButtonOpensDrawerWithEntriesAndVersion`; `MainLayoutFollowingEntryClosesDrawer`; `MainLayoutEscapeClosesDrawer`; `MainLayoutWideViewportClosesOpenDrawer`; click outside: `OverlayAutoClose` stays at its default, asserted in `MainLayoutMenuButtonOpensDrawerWithEntriesAndVersion` | `MainLayoutRenderTests.cs` |
| AC5 | `MainLayoutRendersNoTopBarValues`; `MainLayoutNavigationAndRefreshSignalLoadNothing`; `ApplicationTelemetryRuntimeContainerGaugeEqualsDashboardCount` (adapted, see *Test files*) | `MainLayoutRenderTests.cs`; `ApplicationTelemetryTests.cs` |
| AC6 | `MainLayoutRendersVersionLineAfterBody` (DataRow configured `1.2.3` / unset → resolved, not `unknown` in a test host with an informational version) | `MainLayoutRenderTests.cs` |
| AC7 | `MainLayoutTogglingDarkModeButtonAppliesDarkLayoutClass` (kept); `MainLayoutThemeToggleShowsMoonInLightAndSunInDark` | `MainLayoutRenderTests.cs` |
| AC8 | `MainLayoutBrandMarkIsInlineShieldInPrimaryColor`; `AppBrandAssetsAreFlatOneColorShield` (DataRow per file) | `MainLayoutRenderTests.cs`; `AppBrandAssetsTests.cs` |
| AC9 | `AppStylesheetContentContainerHasContentWidthAndPadding`; `AppStylesheetHeaderControlsMeetTargetSizeAndFocusOutline`; `AppStylesheetNarrowestLayoutHidesProductName`; `AppStylesheetKeepsReducedMotionRule` (kept); `MainLayoutThemeStatusColorsReachMinimumContrast` (kept); manual: Dev, local run, N2 widths in both themes (fact 12) | `AppStylesheetTests.cs`; `MainLayoutRenderTests.cs` |
| AC10 | check: the Reviewer reads `docs/areas/web-ui.md` and `docs/ARCHITECTURE.md` §9 against the built layout (step 8) | — |

## Approach

**Navigation state, once per page load.** `MainLayout` owns a `NavigationViewData` (*Signatures*): in
`OnInitializedAsync` it takes it from persistent state under `MainLayout.Navigation` (replacing
`MainLayout.DashboardSummary`); otherwise it builds it — `ShowMyImages` from `IsDockerHubAccountConfigured`,
`DisplayVersion` from `ResolveDisplayVersion` (both moved unchanged from `NavMenu` as private members of `MainLayout`),
`ShowBaseImages` from `HasBaseImagesAsync` through `PageLoader.LoadAsync(…, Logger, "LoadNavigation", …)`, a failure
leaving it `false`. `RegisterOnPersisting` persists it; only the two flags and the version are persisted, never an
option value. The summary load, `OnLocationChanged`, `OnDashboardRefreshRequested`, the `NavigationManager` and
`DashboardRefreshState` injections, `GetProtectedAssetCount` and `GetLatestScanLabel` are removed.

**NavMenu becomes presentational**, rendered twice by `MainLayout` (row and drawer) from the same
`NavigationViewData`: `<nav aria-label="Main" class="app-nav">` with plain `<a>` elements (no `MudNavLink`, no icons),
order and labels of S2, *Base Images* for `base-images`. Each link gets `class="app-nav__link"` plus
`app-nav__link--active` and `aria-current="page"` (null otherwise) when `IsActive(href, relativePath)` holds for
`NavigationManager.ToBaseRelativePath(NavigationManager.Uri)`. `IsActive`: cut the path at the first `?` or `#`, trim
one trailing `/`; `""` is active only on `""`; another href when the path equals it or starts with `href + "/"`,
both `OrdinalIgnoreCase`. A plain `NavLink` lost (*Options considered*). `NavMenu` subscribes to `LocationChanged`
only to re-render (no load) and unsubscribes in `Dispose`. Each link's `@onclick` invokes `OnEntrySelected` without
preventing the default, so it navigates before interactivity (E6).

**Markup of the layout** (layout fixed here):

- wrapper `<div class="app-shell" @onkeydown="OnShellKeyDown">` around `MudLayout` (class `app-layout` / `dug-dark`
  as today); Escape closes an open drawer;
- `<header class="app-header">` (sticky, `top: 0`, `--dug-surface`, bottom hairline) with
  `<div class="app-header__inner">`: menu button (`MudIconButton`, `app-header__menu-button`,
  `aria-label="Toggle navigation"`), brand `<a href="" class="app-brand">` holding an inline
  `<svg class="app-brand__mark" viewBox="0 0 128 128" role="img" aria-label="DockerUpdateGuard logo">` with the outer
  shield path filled `currentColor` (CSS `color: var(--dug-primary)`) and `<span class="app-brand__title">`, then
  `NavMenu`, then the toggle (`MudIconButton`, `app-topbar__theme-toggle`, `DarkMode` icon in light, `LightMode` in
  dark — today's mapping);
- `MudDrawer` `Variant="DrawerVariant.Temporary"`, `Anchor="Anchor.Start"`, `Elevation="0"`, `Class="app-drawer"`,
  `@bind-Open="_drawerOpen"` (starts `false`), holding `NavMenu` with `OnEntrySelected="CloseDrawer"` and at its
  bottom `<p class="app-version">DockerUpdateGuard {version}</p>`;
- `<main class="page-container">` with `@Body` and, last, the same `app-version` paragraph (replaces `MudContainer`).

**Breakpoint** (decision 0081): `@media (min-width: 1360px)` hides `.app-header__menu-button`, `.app-drawer` and
`.mud-drawer-overlay`; `@media (max-width: 1359.98px)` hides `.app-header .app-nav`. The row: `display: flex;
flex-wrap: nowrap`, links 60 px high, `padding: 0 10px`, 14 px; active `--dug-text`, 600, `box-shadow: inset 0 -2px 0
var(--dug-primary)`; inactive `--dug-text-muted`, hover `--dug-link`. Drawer links one per line, `min-height: 44px`,
active on `--dug-surface-subtle`. `.app-header__inner` and `.page-container`: `max-width: 1344px` (border-box,
fact 7), `margin-inline: auto`, `padding-inline: 32px`, gap 28 px; `.page-container` `padding-block: 36px 48px`; the
existing 960 px and 599.98 px rules keep 16 px and 12 px and also apply to `.app-header__inner`. Below 400 px
`.app-brand__title` is hidden (renamed from `.app-topbar__title`). `.app-version` 13 px `--dug-text-muted`. Focus:
`.app-nav__link:focus-visible` and `.app-brand:focus-visible` get the 2 px `--dug-primary` outline of #451. Every
`.app-topbar*` rule except `.app-topbar__theme-toggle`, and every `.app-nav-shell`, `.app-nav-menu`, `.app-drawer-content`
and `.app-version__*` rule is deleted.

**Drawer closing on widening (E5, E10).** In `OnAfterRenderAsync(firstRender)` the layout subscribes with
`BrowserViewportService.SubscribeAsync(_viewportObserverId, OnViewportChanged, new ResizeOptions { NotifyOnBreakpointOnly = false }, fireImmediately: false)`;
`OnViewportChanged` closes an open drawer (`InvokeAsync` + `StateHasChanged`) when `BrowserWindowSize.Width >= 1360`
(constant `WideLayoutMinWidth`). `DisposeAsync` unsubscribes and disposes the persisting subscription. The test seam
is the injected `IBrowserViewportService`: the Tester substitutes it and calls the captured callback.

**Assets.** `favicon.svg` and `logo-dg-shield.svg` become the single outer shield path filled `#2563EB`, no
`linearGradient`, no `text`; `logo-dg-shield.svg` keeps its `title` (`desc` reworded to "Shield icon").

**Service.** `GetDashboardSummaryAsync` and `DashboardSummaryViewData` are deleted.

Early draft PR: no

## Options considered

- **Breakpoint**: 1360 px vs 1280 px tightened vs 1280 px wrapping — decided by the Product Manager (spec Q3,
  decision 0081).
- **Closing the drawer on widening**: CSS only lost — the hidden drawer keeps `_drawerOpen = true` and reappears open
  when the window narrows (E10); `MudDrawer Variant="Responsive"` lost — its breakpoints stop at `Lg` 1280 px (fact 8);
  changing MudBlazor's global `ResizeOptions.BreakpointDefinitions` lost — it moves every MudBlazor breakpoint the app
  uses.
- **Active entry**: Blazor `NavLink`/`MudNavLink` lost — its `aria-current` and its prefix rule with a query string are
  the framework's, not checkable here without a browser, while `IsActive` is one static method the tests pin.
- **Where the navigation is evaluated**: in each `NavMenu` lost — two instances would call `HasBaseImagesAsync` twice
  (AC2).
- **Persisting the navigation state**: "once per render" with the gap out of scope lost — `web-ui.md` *General*
  promises reuse of first-render data, and the layout already persists state today.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `Components/Layout/MainLayout.razor(.cs)` | header, drawer, content, navigation state, viewport subscription; summary removed |
| DockerUpdateGuard | `Components/Layout/NavMenu.razor(.cs)` | presentational row/drawer list with active entry |
| DockerUpdateGuard | `Components/Layout/NavigationViewData.cs` | new |
| DockerUpdateGuard | `UI/IApplicationViewService.cs`, `UI/ApplicationViewService.cs`, `UI/DashboardSummaryViewData.cs` | summary method and type deleted |
| DockerUpdateGuard | `wwwroot/app.css`, `wwwroot/favicon.svg`, `wwwroot/logo-dg-shield.svg` | as *Approach* |

## Signatures (for the Dev's skeleton)

- New sealed class in DockerUpdateGuard.Components.Layout: `public class NavigationViewData`, with the init-only
  properties `ShowMyImages { get; init; }` (bool), `ShowBaseImages { get; init; }` (bool) and
  `DisplayVersion { get; init; } = "unknown";` (string).
- NavMenu: the required parameter (Parameter, EditorRequired) `Navigation { get; set; } = null!;` of type
  NavigationViewData; the parameter `OnEntrySelected { get; set; }` of type EventCallback; the injected
  `NavigationManager { get; set; } = null!;`; `internal static bool IsActive(string href, string relativePath)`;
  NavMenu implements IDisposable with `public void Dispose()`. Its Configuration, AppOptions, ViewService and Logger
  properties are removed.
- MainLayout: the injected `Configuration { get; set; } = null!;` (IConfiguration), `AppOptions { get; set; } = null!;`
  (IOptions of DockerUpdateGuardOptions) and `BrowserViewportService { get; set; } = null!;` (IBrowserViewportService);
  it implements IAsyncDisposable instead of IDisposable with `public async ValueTask DisposeAsync()`. Its
  NavigationManager and DashboardRefreshState properties are removed; ViewService, PersistentState, BrowserStorage and
  Logger stay.
- Deleted: IApplicationViewService.GetDashboardSummaryAsync and its implementation.
- Deleted: the class DashboardSummaryViewData.

No registration changes: AddMudServices already registers IBrowserViewportService (Program.cs, line 24).

## Test files

`src/Tests/DockerUpdateGuard.Tests/`: `MainLayoutRenderTests.cs`, `MainLayoutPersistentStateTests.cs` (new),
`NavMenuTests.cs`, `AppStylesheetTests.cs`, `AppBrandAssetsTests.cs` (new), `ApplicationTelemetryTests.cs`.

Existing test code a changed signature affects, all adapted by the Tester:

- `MainLayoutRenderTests`: the top-bar tests (meta cards, pill, popover, skeleton, `UTC` last activity, summary load
  failure, reload on navigation) are deleted; `CreateContext` drops the summary, registers `IOptions` and
  `IConfiguration` (already), and an `IBrowserViewportService` substitute; theme tests kept.
- `MainLayoutTests` (`GetProtectedAssetCount`): deleted with the method.
- `NavMenuTests`: the four `IsDockerHubAccountConfigured` reflection tests move to `MainLayoutTests` (the method is now
  `MainLayout`'s, private static, same signature); the render tests pass `Navigation` as a parameter instead of
  substituting the view service; `NavMenuBaseImagesCheckFailureHidesEntryAndLogs` moves to `MainLayoutRenderTests`
  (logger `ILogger<MainLayout>`); the *Shared Base Images* label assertions read *Base Images*.
- `AppStylesheetTests`: the rules of fact 15 are replaced by `.app-header`, `.app-drawer .mud-drawer-content`,
  `.app-nav__link--active` and `.app-brand__title` (weight 700, issue §1).
- `ApplicationTelemetryTests:265`: `GetDashboardSummaryAsync` becomes `GetDashboardAsync`, the assertion reads
  `DashboardViewData.RuntimeContainerCount`; the test name and message stay.

Files no unit test can cover: none.

## Areas

- `docs/areas/web-ui.md (+40 words)`: *General* — the layout bullet, the top-bar bullet and the drawer-version
  bullet become: sticky header (brand, navigation, dark-mode toggle) above content of 1280 px plus padding; the row from
  1360 px, menu button and drawer below; the active entry rule; the version line at the end of every page and in the
  drawer; the navigation bullet says *Base Images* and "once per page load". *Refresh without reload*: the top bar
  goes. *Light and dark mode*: toggle in the header. *Limits and errors*: `LoadDashboardSummary` goes. The net growth
  stays at or under 40 words (4899 now, limit 5000): the removed top-bar bullet (about 75 words) pays for the new text.

## Documentation updates

All by the Dev, after the code is green:

- `docs/areas/web-ui.md` as *Areas*, linking decision 0081.
- `docs/ARCHITECTURE.md` §9: one bullet on the layout — `MainLayout` owns the header, the temporary drawer and the
  navigation state (evaluated once per page load, persisted), `NavMenu` renders it in row and drawer; link 0081.
- `README.md:108`: `DisplayVersion` "shown at the end of every page and in the narrow-screen drawer".
- `docs/ui-concept/flat-refresh/README.md:173`: "Below 1360 px the navigation collapses …".
- No changelog: the repository has none and `.github/pull_request_template.md` asks for none.

## Architecture check

No guarantee of `.squad/project.md` is touched. Persisting layout state follows the prerender-reuse rule of
`web-ui.md`; the view-service facade loses one method, no page queries the database directly.

## Security considerations

- [x] No limits: no parsed input.
- [x] Exceptions reaching the user: none — the base-image check's failure is logged through `PageLoader` as today and
  shows no text (E1); the persisted state holds two booleans and the version string, no option value.

## Decision records

- `docs/decisions/0081-the-navigation-row-shows-from-1360-px-and-a-drawer-below.md` (Proposed)

## Out of scope / follow-ups

The spec's *Out of scope*.

## Challenge notes

Plan challenge (mode `plan`), feature #454, work folder /home/user/DockerUpdateGuard/specs/feature-454-top-navigation

I checked these claims against the code and found them true:
- Facts 1–6 hold: `MainLayout.razor:9-17`, `MainLayout.razor.cs:178`, `:399-411`, `NavMenu.razor.cs:174-180`, `:129-168`.
- `GetDashboardSummaryAsync` / `DashboardSummaryViewData` are used only by `MainLayout`, `MainLayoutRenderTests`, `MainLayoutTests` and `ApplicationTelemetryTests.cs:265`. `GetDashboardAsync` and `DashboardViewData.RuntimeContainerCount` exist (`IApplicationViewService.cs:15`, `DashboardViewData.cs:28`).
- `DashboardRefreshState` stays in use by the pages (`Dashboard.razor.cs:175`, `ObservedImages.razor.cs:179`, and others), so removing it from the layout breaks nothing.
- Fact 8 holds: the `SubscribeAsync(Guid, Action<BrowserViewportEventArgs>, ResizeOptions, bool fireImmediately)` overload is in `MudBlazor.xml` 9.14.0 at line 35625.
- Fact 9 holds: a temporary drawer gets the classes `mud-drawer-overlay mud-overlay-drawer` (from `MudBlazor.dll`), and `.mud-drawer-overlay--open.mud-drawer-overlay-temporary{display:block}` is in `MudBlazor.min.css`. So hiding `.mud-drawer-overlay` at 1360 px and up is correct.
- Error and not-found pages use `MainLayout`: `Routes.razor` sets `DefaultLayout=MainLayout` and `NotFoundPage=NotFound`.
- The list and detail routes match the `IsActive` rule (`@page` lines in `Components/Pages/*.razor`).

The need for the change, the scope and the tier hold. A no-change outcome does not apply.

Objections:

1. minor. The Escape handler on the root wrapper sends every keydown of the whole app to the server. Plan *Markup of the layout* puts `<div class="app-shell" @onkeydown="OnShellKeyDown">` around `MudLayout`. In Blazor Server, every keystroke in every input on every page (search and filter fields) would then go to the server, and the handler triggers a `StateHasChanged` re-render of `MainLayout` and both `NavMenu` instances, even with the drawer closed.
   Instruction for the Dev: attach the keydown handler only while `_drawerOpen` is true. For example, use a splatted attribute dictionary that holds the `EventCallback` only when open, or put the handler on an element rendered only while open. Instruction for the Tester: `MainLayoutEscapeClosesDrawer` keeps passing, and a check asserts that no keydown handler is attached while the drawer is closed.

2. minor. The width rule `.app-drawer { width: min(360px, 92vw) }` (`app.css:138-140`) may leave the closed drawer partly on screen. MudBlazor moves a closed temporary drawer off by `left: calc(-1*var(--mud-drawer-width, var(--mud-drawer-width-left)))` (`MudBlazor.min.css`, `.mud-drawer-temporary.mud-drawer-pos-left.mud-drawer--closed`). `--mud-drawer-width` is only emitted when the `MudDrawer` `Width` parameter is set, and the theme sets no drawer width (`MainLayout.razor.cs:52-58`). The CSS width does not move that offset. If `--mud-drawer-width-left` stays at MudBlazor's default 240 px, about 120 px of the closed drawer would cover the content at 390 px, and the drawer now starts closed on every narrow load (E10).
   Instruction for the Dev: set the drawer width through `MudDrawer Width="..."` (or `--mud-drawer-width` on `.app-drawer`) rather than `width` alone. In the step 7 manual check, confirm the closed drawer is fully off screen at 390 and 1359 px.

3. minor. The closed drawer's links stay focusable off screen. A closed temporary drawer is only moved by `left` (same CSS rule as above). In the narrow layout, keyboard users tab through eight invisible links, and their focus outline (N3) is never visible.
   Instruction for the Dev: hide the closed drawer from focus and from assistive technology, e.g. `.app-drawer.mud-drawer--closed { visibility: hidden; }`, applied after the slide-out transition (and none under `prefers-reduced-motion`). Instruction for the Tester: add a stylesheet assertion for that rule to the AC9 stylesheet tests. This also avoids a second, hidden `nav aria-label="Main"` landmark being exposed in the narrow layout.

4. minor. Stacking order of the sticky header and the temporary drawer. The plan gives `.app-header` `position: sticky` but no `z-index`. Today's `.app-topbar` uses `z-index: 1100` (`app.css:264`). MudBlazor puts the temporary drawer at `calc(var(--mud-zindex-appbar) + 2)` and its overlay at `+ 1` (`MudBlazor.min.css`).
   Instruction for the Dev: give `.app-header` a `z-index` below `var(--mud-zindex-appbar) + 1`, for example keep 1100. S4's "drawer over the content, with an overlay" then also covers the header. Check this in step 7.

5. minor. Simpler option: `NavMenu`'s `LocationChanged` subscription is redundant. On every navigation the router passes a new `Body` to `MainLayout`, so `MainLayout` re-renders. That re-renders both `NavMenu` instances, because their `Navigation` parameter is a non-primitive type and Blazor always treats it as changed.
   Instruction for the Dev: you may drop the subscription and `NavMenu`'s `IDisposable` (and drop them from *Signatures* and the skeleton step). Instruction for the Tester: a test that navigates with bUnit's `NavigationManager.NavigateTo` and asserts the moved `aria-current` must render `NavMenu` inside `MainLayout`, not alone. If the subscription is kept, keep its unsubscribe test.

6. minor. Small inconsistencies in the plan.
   - *Signatures* says "New sealed class" but gives `public class NavigationViewData`. The Dev writes `public sealed class`.
   - Facts 11 and 12 assign the manual check to "the Dev in step 6", but `tasks.md` has it as step 7. Record the result under step 7.
   - The markup list does not say whether `MudMainContent` stays. If it is removed, delete the `.app-main-content` rule at `app.css:250-252`. If it stays, keep the rule and leave `<main class="page-container">` inside it.

The plan holds up apart from these six minor points; none needs a plan change before the Tester starts. All six go into the plan's *Challenge notes*.
