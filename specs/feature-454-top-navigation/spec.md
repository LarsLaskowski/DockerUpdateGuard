# Spec: App shell with a top navigation instead of the drawer

Source: Issue #454 (part of #450; builds on #451 and #453)
Status: Approved by Lead

## Problem

Every page today sits in a layout with a navigation drawer of up to 360 px on the left and a floating top bar card
above the content (`Components/Layout/MainLayout.razor`, `NavMenu.razor`). On a desktop the drawer takes about a
quarter of the width for eight links, and the top bar repeats on every page two values that belong to the dashboard
(*Protected assets*, *Last activity*), reloading them on every navigation. Since #453 the dashboard's sub line shows
both values (`docs/areas/web-ui.md`, *Dashboard*). The target look is in the issue's mockups
(`docs/ui-concept/flat-refresh/preview-dashboard.png`, `preview-runtime-containers.png`); the sizes and colors are the
issue's sections 1–4, which this spec does not restate.

Two terms used below (N1): the **wide layout** applies from 1360 px viewport width on, the **narrow layout** below it.

## Scenarios

- S1: Given the wide layout, when any page opens, then one flat header runs across the top: the brand (a one-color
  flat shield and `DockerUpdateGuard`, a link to `/`) on the left, the navigation row beside it, the dark-mode toggle
  on the right. No drawer, no menu button, and neither *Protected assets* nor *Last activity* appear anywhere in the
  layout. The header stays at the top while the page scrolls.
- S2: Given the wide layout, the navigation row (`nav`, `aria-label="Main"`) lists, in this order, Dashboard,
  My Images, Observed Images, Runtime Containers, Docker Instances, Base Images, Vulnerabilities, Scan History, as text
  links without icons. *My Images* appears only when `DockerUpdateGuard:DockerHub:UserName` and
  `DockerUpdateGuard:DockerHub:Pat` are both set, *Base Images* only when at least one shared base image exists — the
  conditions of today's navigation, evaluated once when the session starts and shared by the row and the drawer. The
  entry today labelled *Shared Base Images* is labelled *Base Images*; its page keeps its title and route.
- S3: Given any layout, when the user is on `/`, then *Dashboard* is marked active (text in `--dug-text`, semibold, a
  2 px `--dug-primary` line at the bottom edge of the header in the row, `--dug-surface-subtle` in the drawer) and carries
  `aria-current="page"`; on a list route or a route below it (`/runtime-containers/{instanceId}/{containerId}`,
  `/observed-images/{id}`) its list entry is the one marked. Every other entry is muted and turns `--dug-link` on hover.
- S4: Given the narrow layout, when a page opens, then the navigation row is hidden and a menu button
  (`aria-label="Toggle navigation"`) stands left of the brand. Pressing it opens a flat drawer from the left over the
  content, with an overlay, holding the same entries one below the other and the version line at its bottom. Following
  an entry, pressing Escape or clicking outside the drawer closes it.
- S5: Given any page, when the user scrolls to its end, then the last line inside the content container reads
  `DockerUpdateGuard {version}` in 13 px muted text, the version resolved as today (`DockerUpdateGuard:DisplayVersion`,
  else the version of the running build, else `unknown`).
- S6: Given any layout, when the user presses the dark-mode toggle (moon in the light theme, sun in the dark theme,
  `aria-label="Toggle dark mode"`), then the theme switches and the choice is remembered as today
  (`docs/areas/web-ui.md`, *Light and dark mode*); the header, the shield mark and the drawer follow the theme.
- S7: Given the browser shows the favicon, then it is the same flat one-color shield as the header mark, without
  gradient and letters (Q1).

## Errors and edge cases

- E1: The check for shared base images fails: *Base Images* is hidden in the row and in the drawer, the failure is
  logged as today (`LoadNavigation`), and nothing is shown to the user.
- E2: On `/error`, `/not-found` or an unknown route (rendered by the not-found page inside the layout) no entry is
  marked active; these pages show the header and the version line like every other page.
- E3: On a detail route of a hidden entry (`/my-images/{id}` without Docker Hub credentials) no entry is marked active;
  the page stays reachable by its route.
- E4: A query string does not change the active entry (`/vulnerabilities?page=2` marks *Vulnerabilities*).
- E5: The window is widened to the wide layout while the drawer is open: the drawer and its overlay disappear and the
  row is shown.
- E6: Before the page is interactive (server-rendered first paint) the entries are plain links that navigate; the menu
  button and the toggle act once the page is interactive, as today.
- E7: Below 400 px the product name next to the shield is hidden; the shield stays a link to `/`.
- E8: With all eight entries the row stays one line of the header's 60 px height at the narrowest wide-layout width
  (N1), also with a classic 15 px scrollbar; it never wraps into a second header row.
- E10: The drawer is closed whenever a page loads in the narrow layout, and when the window is narrowed again after it
  was widened (E5).
- E11: Between the server-rendered first paint and the interactive page the base-image check runs once per page load,
  not again (`docs/areas/web-ui.md`: data of the first render is reused).
- E9: A dashboard refresh signal or a navigation no longer makes the layout load anything; the dashboard still reloads
  on the signal as today.

## Non-functional requirements

- N1: The header's inner row and the content container are centered, each with at most 1280 px of content width plus
  its side padding (1344 px in all at 32 px), as in the mockup (`mockups/dashboard.html`). The wide layout starts at the
  narrowest width at which the eight entries fit one row of that content width with the issue's values (10 px link
  padding, the mockup's 28 px gaps). Measured on the mockup in Chrome with the shipped Inter: at 1280 px the row wraps
  into two lines (header 121 px instead of 61 px), at 1360 px it fits with about 30 px to spare. Hence 1360 px (Q3);
  from there on the row has the full 1280 px.
- N2: No horizontal overflow at 390, 768, 1280, 1359 and 1360 px viewport width, in both themes.
- N3: Every control in the header and the drawer is a real `a` or `button`, at least 44 px high (entries in the row:
  60 px), and shows the 2 px focus outline of #451 when focused by keyboard. Text contrast stays at least 4.5:1 in both
  themes; `prefers-reduced-motion` switches off the drawer's transition.
- N4: No new configuration, route, logged action or user-visible error text. The layout makes no database query of
  its own beyond the navigation's base-image check (the dashboard summary query of today's top bar goes away).
- N5: The content container is centered with the content width of N1 and the padding of the issue's section 4: 36 px
  top, 48 px bottom, 32 px at the sides (today 24 px), shrinking as today to 16 px at 960 px and below and 12 px below
  600 px.

## Acceptance criteria

- AC1: In the wide layout the header shows the brand, the navigation row and the dark-mode toggle, and no drawer or menu
  button is rendered visibly (S1, E5, E8, N1).
- AC2: The entries, their labels (*Base Images*), their order and the conditions of *My Images* and *Base Images* are
  those of S2, the same in row and drawer; the conditions are evaluated once per layout, the base-image check called
  once per page load, the interactive render included, and its failure hides *Base Images*; the entries are links that
  navigate before the page is interactive (S2, E1, E6, E11).
- AC3: On `/` only *Dashboard* carries `aria-current="page"`; on a list route, a route below it and with a query string
  exactly its entry does; on `/error`, `/not-found` and a detail route of a hidden entry none does (S3, E2, E3, E4).
- AC4: In the narrow layout the drawer starts closed; the menu button opens it with the entries and the version line;
  following an entry, Escape and a click outside close it (S4, E10).
- AC5: The layout shows neither *Protected assets* nor *Last activity*, requests no dashboard summary, and loads nothing
  on navigation or on the dashboard refresh signal; `GetDashboardSummaryAsync` and `DashboardSummaryViewData` are
  removed, and the `dockerupdateguard.runtime_containers` gauge still equals the dashboard's container count (S1, E9,
  N4).
- AC6: Every page, the error and not-found pages included, ends with the line `DockerUpdateGuard {version}`, with a
  configured and with a resolved version (S5, E2).
- AC7: The dark-mode toggle switches the theme, shows a moon in the light and a sun in the dark theme, and keeps
  `aria-label="Toggle dark mode"`, the class `app-topbar__theme-toggle`, the storage under `dug-dark-mode`, the system
  fallback and `dug-dark` on the layout (S6).
- AC8: The header mark, `logo-dg-shield.svg` and `favicon.svg` are the flat one-color shield without gradient and
  letters; the header mark is in `--dug-primary` of the active theme and has the accessible name
  `DockerUpdateGuard logo` (S1, S6, S7).
- AC9: No horizontal overflow at the widths of N2; controls meet N3; the content container meets N5 (N2, N3, N5, E7).
- AC10: `docs/areas/web-ui.md` describes the header, the navigation in both layouts, the active entry, the version line
  and the refresh without the top bar, and `docs/ARCHITECTURE.md` section 9 the layout (all).

## Out of scope

- Page content, page titles (the *Shared Base Images* page keeps its title) and the other sub-issues of #450.
- Focus trapping inside the open drawer and moving focus back to the menu button after it closes, beyond what the
  drawer component does by default.
- A favicon in more formats or sizes (PNG, `apple-touch-icon`) or one that follows the browser's color scheme.
- Keeping the row of a wider layout when only seven or six entries are shown: the breakpoint is fixed (N1).

## Open questions

- Q1: Should the favicon and the logo asset become the flat one-color shield as well, or only the header mark?
  Answered: both (Lead decision), as the issue proposes, so the brand looks the same in the tab and in the header.
  The favicon and `logo-dg-shield.svg` use the light accent `#2563EB` (a file cannot follow the theme); the header
  mark follows `--dug-primary`. `logo-dg-shield.svg` stays as the brand asset even when the header no longer loads
  it. A shape-only change, no new asset format (Out of scope).
- Q2: Version line on every page, or only in the narrow-screen drawer and on one page? Answered: on every page and in
  the narrow-screen drawer (Lead decision), as the issue's section 5 and its proposal say; it is the only place the
  version is visible in the wide layout once the drawer is gone.
- Q3: At 1280 px the issue's values do not fit the eight entries into one row (N1 measurement). Escalated to the
  Product Manager: (a) wide layout from 1360 px, all values as in the issue; (b) keep 1280 px and tighten the row to
  8 px link padding and 16 px header gaps; (c) keep 1280 px and the values and let the row wrap. Answered: (a)
  (Product Manager): the navigation row from 1360 px, the drawer below it, every value of the issue kept.

## Area documents

- `docs/areas/web-ui.md`, *General*: the layout is a sticky header (brand, navigation, dark-mode toggle) above the
  content of at most 1280 px; the navigation's entries, labels, conditions and active entry; the narrow layout's menu
  button and drawer; the version line at the end of every page and in the drawer; the bullet on the top bar values goes.
  *Refresh without reload*: only dashboards reload, the top bar no longer exists. *Light and dark mode*: the toggle is in
  the header. *Limits and errors*: the `LoadDashboardSummary` layout load goes, `LoadNavigation` stays (the *Base
  Images* entry).
- `docs/ARCHITECTURE.md` section 9: the layout (`MainLayout`, the navigation shared by row and drawer) without the
  summary load.
- Outside `docs/areas/`: `README.md`, the `DockerUpdateGuard:DisplayVersion` row (shown at the end of every page and in
  the narrow-screen drawer); `docs/ui-concept/flat-refresh/README.md`, *What the mockups do not show*: the navigation
  collapses below 1360 px.

## Challenge

- M1 (header and content width under `border-box`): accepted. Checked: the mockup's header box and `main` are
  `max-width: 1280px` with 32 px padding and content-box sizing, and `MudBlazor.min.css` is loaded (`App.razor`). N1
  now gives both the 1280 px content width plus padding (1344 px), and from 1360 px the row's full 1280 px; E8 rests
  on it.
- m1 (side padding today): accepted. Today's `.page-container` has 24 px; N5 now marks 32 px as new and keeps 16 px and
  12 px as today.
- m2 (header mark and theme): accepted. AC8 adds the accessible name; Q1 keeps `logo-dg-shield.svg` as the brand
  asset (the issue's *Affected files* names it). How the mark takes the token (an inline shape, not an `img`) is for
  the plan.
- m3 (drawer start state): accepted as E10 and in AC4. That 1360 px is no MudBlazor breakpoint is noted for the plan.
- m4 (viewport criteria): accepted for the plan, no spec change. AC1, AC9 and E8 stay behavioral; the plan checks them
  against the stylesheet (the media-query pair, `nowrap`, the content width) and records the N1 measurement by hand in
  the work folder.
- m5 (base-image check on prerendering): accepted. Checked: `NavMenu.razor.cs` calls `HasBaseImagesAsync` in
  `OnInitializedAsync` without persisted state, and `docs/areas/web-ui.md` promises reuse. E11 and AC2 now require one
  check per page load; how it is persisted is for the plan.
- m6 (telemetry test on the removed method): accepted. AC5 keeps the gauge equal to the dashboard's count; moving the
  test from `GetDashboardSummaryAsync` to the dashboard's count is the plan's.
- m7 (documents outside the areas): accepted. Checked `README.md:108` and the concept README's "Below 1280 px";
  both are under *Area documents* now. `README.md:24` keeps *Shared Base Images* as the feature name.
- Q2 (unverified by the Devil's Advocate): checked against the issue. Its section 5 puts the version line at the end of
  every page and at the bottom of the narrow-screen drawer, and its open question proposes "on every page". Q2 stands.