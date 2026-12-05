# Plan: Navigation drawer loses focus and lacks aria-expanded

Source: Issue #635
Tier: standard — a UI behavior change (focus, ARIA state, render, CSS) that creates, changes or removes no security control
Security areas touched: none

## Problem / root cause

- Focus: `MainLayout.OnShellKeyDown` (`MainLayout.razor.cs:403-409`) only sets `_drawerOpen = false`; nothing in the
  layout holds a reference to the menu button or the drawer entries, so no focus is ever requested. `<main>`
  (`MainLayout.razor:47`) and `<header>` (`:10`) carry nothing while the drawer is open, so Tab reaches the page and
  the header controls that the drawer and its overlay cover (fact 17).
- The menu button (`MainLayout.razor:12-16`) passes only `aria-label`; the drawer (`:35-41`) has no `id`.
- `app.css` sets no `scroll-padding-top`; `.app-header` is sticky (`:142-148`).
- `OnViewportChanged` (`MainLayout.razor.cs:415-427`) calls `CloseDrawer(); StateHasChanged();` for every report at
  or above 1360 px, whatever `_drawerOpen` is.
- The brand SVG (`MainLayout.razor:19`) has `role="img" aria-label="DockerUpdateGuard logo"` beside the visible
  text, so the link's name is computed from both.

## Verified facts

| # | Claim | Evidence | Status |
| - | ----- | -------- | ------ |
| 1 | Escape handler only closes; handler attached only while open | `MainLayout.razor.cs:387-409` | confirmed |
| 2 | Closed drawer is `visibility: hidden` | `app.css:255-257` | confirmed |
| 3 | Header height is 61 px at every width: `.app-header__inner` `min-height: 60px`, `flex-wrap: nowrap`, children at most 60 px (nav links `min-height: 60px`, buttons and brand 44 px), plus `.app-header` `border-bottom: 1px` | `app.css:142-167,170-178,209-217` | confirmed |
| 4 | No `scroll-padding` anywhere in `app.css` | grep | confirmed |
| 5 | Wide resize re-renders with the drawer closed | `MainLayout.razor.cs:415-427`; subscription `NotifyOnBreakpointOnly = false` `:525-531` | confirmed |
| 6 | Brand link name doubled | `MainLayout.razor:18-23` | confirmed |
| 7 | `MudDrawer` 9.14.0 spreads `UserAttributes` on its `<aside>` (an `id` reaches the element) and has no focus handling (members: Anchor … Variant, no focus member) | MudBlazor v9.14.0 source `Components/Drawer/MudDrawer.razor`; `MudBlazor.xml` | confirmed |
| 8 | `MudBaseButton.FocusAsync()` is `_elementReference.FocusAsync()`, i.e. the framework's `Blazor._internal.domWrapper.focus` call, which bUnit 2.15.2 records (`JSInterop.VerifyFocusAsyncInvoke`) | v9.14.0 `Base/MudBaseButton.cs:209`; `bunit.xml` | confirmed |
| 9 | The drawer overlay is a `MudOverlay` with class `mud-drawer-overlay`; its click calls `CloseOverlayAsync` → `OnClosed` → the drawer's close when `AutoClose` (= `OverlayAutoClose`, default true) | v9.14.0 `MudDrawer.razor`, `MudDrawer.razor.cs:90-100,204`, `MudOverlay.razor(.cs):280-294` | confirmed |
| 10 | The overlay element is in the bUnit markup of `MainLayout` (rendered outside the section or through `MudPopoverProvider`'s outlet, both in the layout) | to verify: the Tester, step 5; if absent, the test invokes the overlay component's click through `component.FindComponent<MudOverlay>()` and says so | unverified |
| 11 | `GetEntries()` always yields Dashboard first | `NavMenu.razor.cs:94-114` | confirmed |
| 12 | `StylesheetReader.GetDeclarations(css, "html")` matches a selector inside a list such as `html, body` | `Helper/StylesheetReader.cs:200-215` | confirmed |
| 13 | Chromium and Firefox honor `scroll-padding-top` on the root when a Tab focus scrolls an element into view, and the root is the scroll container of the page | to verify: AC9, Product Manager | unverified |
| 14 | A focus request in the render after `mud-drawer--closed` leaves the drawer lands on the now visible link (no `visibility` transition keeps it hidden) | to verify: AC9, Product Manager | unverified |
| 15 | Decision 0081 is unreleased (added 2026-11-29, latest tag v1.3.9 of 2026-11-17, not an ancestor) | `git ls-remote --tags origin`; `git merge-base --is-ancestor` | confirmed |
| 16 | `docs/areas/web-ui.md` has 4983 words (`AREA_MAX_WORDS` 5000) | `split()` count as `decision-check.py` does | confirmed |
| 17 | The open drawer and its overlay cover the header: header `z-index: 1100`; MudBlazor's temporary drawer `calc(--mud-zindex-appbar + 2)` and drawer overlay `+ 1`, appbar 1300 by default (the theme sets no `ZIndex`); `ClipMode.Never` puts the fixed drawer at the top, over the menu button and brand; the overlay is full-screen over the theme toggle | `MudBlazor.min.css` 9.14.0; `ZIndex.AppBar`/`Drawer` docs (1300/1100); `app.css:142-146`; `MainLayout.razor.cs:62-168` | confirmed |
| 18 | A focus request issued inside an event handler before its first `await` reaches the browser before the render batch of that event, so it would run while the header is still `inert` | ASP.NET Core `ComponentBase` event handling: `StateHasChanged` runs when the handler's task yields or completes, after the interop call was sent | confirmed |

## Acceptance criteria

- AC1: The menu button carries `aria-controls="app-drawer"` and `aria-expanded="false"` while the drawer is closed,
  `"true"` while it is open; the drawer's element carries `id="app-drawer"`.
- AC2: Escape on the open drawer closes it and requests focus once, on the menu button's element, after the render
  in which the drawer is closed and `<header>` no longer carries `inert`.
- AC3: Opening the drawer with the menu button requests focus once, on the drawer's Dashboard link (not the header
  row's), after the render in which the drawer no longer carries `mud-drawer--closed`.
- AC4: `<header>` and `<main>` carry `inert` while the drawer is open and not while it is closed: on load, and after
  closing by Escape, an entry and a window of 1360 px.
- AC5: A width report of 1360 px or more while the drawer is closed renders the layout no further time; while it is
  open it still closes it (existing `MainLayoutWideViewportClosesOpenDrawer`).
- AC6: The brand link's accessible name has one source: the link carries `aria-label="DockerUpdateGuard"`, the SVG
  carries `aria-hidden="true"` and no `role`, no `aria-label` and no title element; the visible text stays.
- AC7: The stylesheet's top-level `html` rule declares `scroll-padding-top: 61px`, the header's height (fact 3).
- AC8: A click on the drawer's overlay closes the open drawer and removes `inert` from `<header>` and `<main>`.
- AC9: In a real browser the focus behavior holds (facts 13, 14), and every element that receives focus while the
  drawer is open is fully visible. A failure here goes back to the Lead as a plan change.

## Tests per criterion

| AC | Test(s) | Test file |
| -- | ------- | --------- |
| AC1 | `MainLayoutMenuButtonReportsDrawerStateAndControlsDrawer` | `src/Tests/DockerUpdateGuard.Tests/MainLayoutRenderTests.cs` |
| AC2 | `MainLayoutEscapeMovesFocusToMenuButton` — after opening and `recorder.Clear()`, Escape records one request whose id equals the one a direct `FocusAsync()` on the header's menu `MudIconButton` instance records; at the request `header` has no `inert` | `src/Tests/DockerUpdateGuard.Tests/MainLayoutRenderTests.cs` |
| AC3 | `MainLayoutOpeningDrawerMovesFocusToFirstDrawerEntry` (the one request's id equals the one `FocusFirstEntryAsync()` of the drawer's `NavMenu` instance records and differs from the header row's; at the request the drawer carries `mud-drawer--open` and not `mud-drawer--closed`); `NavMenuFocusFirstEntryFocusesDashboardLink` (a standalone `NavMenu`: the id equals `a[href=""]`'s `blazor:elementReference`) | `src/Tests/DockerUpdateGuard.Tests/MainLayoutRenderTests.cs`, `src/Tests/DockerUpdateGuard.Tests/NavMenuTests.cs` |
| AC4 | `MainLayoutContentIsInertOnlyWhileDrawerIsOpen` (data rows per close path) | `src/Tests/DockerUpdateGuard.Tests/MainLayoutRenderTests.cs` |
| AC5 | `MainLayoutWideViewportWithClosedDrawerDoesNotRender` (`RenderCount` unchanged after a 1920 px report, taken after the subscription) | `src/Tests/DockerUpdateGuard.Tests/MainLayoutRenderTests.cs` |
| AC6 | `MainLayoutBrandLinkHasOneAccessibleName` | `src/Tests/DockerUpdateGuard.Tests/MainLayoutRenderTests.cs` |
| AC7 | `AppStylesheetRootScrollPaddingClearsStickyHeader` | `src/Tests/DockerUpdateGuard.Tests/AppStylesheetTests.cs` |
| AC8 | `MainLayoutOverlayClickClosesDrawer` | `src/Tests/DockerUpdateGuard.Tests/MainLayoutRenderTests.cs` |
| AC9 | manual: Product Manager, on a local build of the branch head run as `docs/CONTRIBUTING.md` describes, Chrome and Firefox at a 1000 px window: keyboard-open moves focus to Dashboard; Tab and Shift+Tab cycle through the drawer's entries only, never the header or page content, each focused entry fully visible; Escape focuses the menu button with its focus ring; after scrolling down, Shift+Tab to a control under the header scrolls it fully below the header | — |

## Approach

1. **ARIA.** `MainLayout` gets a constant `DrawerId = "app-drawer"`; the drawer gets `id="@DrawerId"`, the menu button
   `aria-controls="@DrawerId"` and `aria-expanded="@(_drawerOpen ? "true" : "false")"` (a string, so `false` is
   rendered, not dropped).
2. **Focus after the render.** Both focus requests run in `OnAfterRenderAsync`, before its `firstRender` return,
   never inside the event handler (fact 18): two private flags, `_focusMenuButton` and `_focusDrawerEntry`; the one
   set is reset and its request awaited. The rendered markup then already shows the drawer open or closed and the
   header without `inert`.
   - Escape: `@ref="_menuButton"` (`MudIconButton`) on the menu button; `OnShellKeyDown` stays synchronous and on
     Escape calls `CloseDrawer()` and sets `_focusMenuButton`; the request is `_menuButton.FocusAsync()`.
3. **Opening.** `ToggleDrawer` sets `_focusDrawerEntry = _drawerOpen` after toggling. The drawer's `NavMenu` gets
   `@ref="_drawerNavigation"`; the request is `_drawerNavigation.FocusFirstEntryAsync()`. `NavMenu` captures
   its links in a private `Dictionary<string, ElementReference> _entryReferences` keyed by `Href`
   (`@ref="_entryReferences[entry.Href]"`); `FocusFirstEntryAsync` focuses the reference of `GetEntries().First()`.
   The header row's `NavMenu` captures too and is never asked.
4. **Inert header and content.** `<header class="app-header" inert="@_drawerOpen">` and
   `<main class="page-container" inert="@_drawerOpen">`: Blazor renders a `true` boolean as the bare attribute and
   drops `false`. Every close path sets `_drawerOpen` (bind, `CloseDrawer`), so all remove it. While open, Escape, an
   entry and the overlay close the drawer; the covered menu button is unreachable (decision 0090).
5. **Wide resize.** Inside the `InvokeAsync` of `OnViewportChanged`: return when `_drawerOpen == false`, otherwise
   `CloseDrawer(); StateHasChanged();`. Reading the flag on the dispatcher keeps it off the observer's thread.
6. **Brand.** SVG: drop `role` and `aria-label`, add `aria-hidden="true"` and `focusable="false"`; the `<a>` gets
   `aria-label="DockerUpdateGuard"`. The 400 px rule hiding `.app-brand__title` stays.
7. **Sticky header.** A new top-level rule `html { scroll-padding-top: 61px; }` beside the `html, body` rule.

No new user-visible text.

Early draft PR: no

## Options considered

- Focus trap (MudBlazor's `MudFocusTrap`), an own script module, `inert` on `<main>` only, a close button in the
  drawer, and a drawer clipped below a header raised over the overlay: lost, reasons in decision 0090.
- Brand name from the visible text only (no `aria-label`, the title hidden visually instead of `display: none` below
  400 px): equal for screen readers, but changes the stylesheet rule and its test of #454 for no gain; the issue's
  `aria-label` is the smaller change.
- `scroll-padding-top` as a custom property shared with the header's height: the height is two declarations, not one
  value; a test pins the sum instead.

## Affected projects and types

| Project | Type / file | Change |
| ------- | ----------- | ------ |
| DockerUpdateGuard | `Components/Layout/MainLayout.razor`, `.razor.cs` | Approach 1-6 |
| DockerUpdateGuard | `Components/Layout/NavMenu.razor`, `.razor.cs` | reference capture, `FocusFirstEntryAsync` |
| DockerUpdateGuard | `wwwroot/app.css` | `html` rule |

## Signatures (for the Dev's skeleton)

- `NavMenu`: `internal ValueTask FocusFirstEntryAsync()` — "Move the keyboard focus to the first entry", in
  `#region Methods`.

Everything else is private (Approach). The skeleton holds nothing real yet.

## Test files

`src/Tests/DockerUpdateGuard.Tests/MainLayoutRenderTests.cs`, `src/Tests/DockerUpdateGuard.Tests/AppStylesheetTests.cs`.

Existing tests: `MainLayoutBrandMarkIsInlineShieldInPrimaryColor` asserts `role="img"` and the logo label on the
SVG, which AC6 removes — the Tester adapts it to `aria-hidden` (AC6). `MainLayoutEscapeClosesDrawer`,
`MainLayoutAttachesKeyDownHandlerOnlyWhileDrawerIsOpen`, `MainLayoutWideViewportClosesOpenDrawer` and
`MainLayoutMenuButtonOpensDrawerWithEntriesAndVersion` keep their inputs and outcomes (loose JS interop absorbs
the focus calls): unchanged. `NavMenuTests` gains the AC3 test of `FocusFirstEntryAsync`, its other tests unchanged.
A layout re-render empties the `blazor:elementReference` attribute of retained elements in bUnit's markup while the
captured reference stays valid (Lead decision, step 6), so the layout tests compare reference ids, never that
attribute.

Files no unit test can cover: none.

## Areas

Web UI (4983 words, fact 16) would pass `AREA_MAX_WORDS` with the focus text, so it is split now (Lead decision): new area **Layout and navigation**, `docs/areas/layout-navigation.md`, scope "The frame every page shares:
sticky header, brand link, navigation row and drawer with their keyboard focus and accessible names, and the version
line"; *Not here*: themes and page contents (Web UI), page layouts (List pages, Detail pages).

- `docs/areas/web-ui.md (-200 words)`: the *General* bullets on the shared layout (lines 19-24), the navigation
  (25-30) and the version line (36-37) move out; one bullet links Layout and navigation; the 0081 line moves; *Not
  here* gains a line.
- `docs/areas/layout-navigation.md (+520 words)`: the moved bullets; the brand link named "DockerUpdateGuard" at
  every width; the menu button reporting the drawer's state; opening focuses the drawer's first entry, Escape the menu
  button, other closes move no focus; the header and page content unreachable while the drawer is open (Escape, an entry or a click outside close it);
  a focused element scrolled clear of the 61 px header; related decisions 0081 and 0090.

## Documentation updates

All the Dev's, after the code is green:

- the two area documents above, from `docs/areas/_template.md`;
- `docs/areas/README.md`: index row of Layout and navigation; the Web UI row's *Scope* loses nothing it still owns,
  its *Not here* gains "shared layout and navigation (Layout and navigation)";
- `docs/ARCHITECTURE.md`: the UI introduction (lines 395-397) names Layout and navigation beside List and Detail
  pages; the *Layout* bullet (421-427) adds that the layout moves focus into the drawer and back on Escape and makes
  the header and content inert while it is open, linking decision 0090.

Sweep: `README.md:108` (version line in the drawer) stays true; `.squad/project.md` names no layout behavior;
`detail-pages.md` and decisions 0058/0060 link `web-ui.md#general` for content that stays there. Decision 0081's
*Area* and link were changed to the new area by the Lead.

## Architecture check

Layering unchanged (all in the host's `Components/Layout`); no new JS, service or dependency. No guarantee of
`.squad/project.md` is touched.

## Security considerations

- [x] No limits.
- [x] Exceptions reaching a user: none — focus requests go through the framework; a disconnected circuit ends the
  handler as any other event of the page.

## Decision records

- `docs/decisions/0090-the-open-drawer-makes-the-page-content-inert-and-moves-focus-in-and-out-itself.md` (Proposed)
- `docs/decisions/0081-…` (unreleased, edited in place: *Area* and the link to the new area)

## Challenge

- **Major — header controls left reachable are covered by the drawer and overlay.** Accepted. Checked against
  MudBlazor 9.14.0's CSS and `app.css` (fact 17): the temporary drawer (`ClipMode.Never`, top 0) covers the menu
  button and brand, the full-screen overlay the theme toggle. `<header>` is now `inert` too (AC4, AC8, Approach 4);
  AC9 checks that every focused element is fully visible. Option 4 of decision 0090 flipped: the chosen option makes
  both inert; `<main>` only, a close button in the drawer and a clipped drawer under a raised header are listed as
  lost. AC1 stays: the state is announced whenever the button is reachable. AC3's "closing with the menu button" case
  was dropped (the button is unreachable while open). Rechecking the Escape path for the inert header found that a
  focus request inside the handler reaches the browser before the render that removes `inert` (fact 18), so both
  requests now run in `OnAfterRenderAsync` (Approach 2) and AC2 checks the markup like AC3.
- **Minor — a single `ElementReference` for the first entry instead of a dictionary.** Rejected: the links are
  rendered in one loop, and an `@ref` inside it assigns every iteration to the same field, leaving the last entry; a
  single field needs the Dashboard link written out a second time beside the loop (duplicated markup the quality gate
  counts). The dictionary keyed by `Href` keeps one link template.
- **Minor — AC3 must observe the request after the render that opens the drawer; a failed AC9 is a plan change.**
  Accepted: AC3's test checks the drawer markup when `VerifyFocusAsyncInvoke` is first satisfied (AC2's likewise
  checks `header` without `inert`), and AC9 says a failure returns to the Lead as a plan change.

## Out of scope / follow-ups

- Focus after the other closes (overlay click, an entry, widening to 1360 px while focus is in the drawer) is left
  where the browser puts it (decision 0090, *Consequences*).