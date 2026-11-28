# Spec: Flat refresh 1/9 — design tokens, typography and MudBlazor theme

Source: Issue #451 (part of #450)
Status: Draft

## Problem

The look of the web UI is defined twice: the `--dug-*` custom properties in `src/DockerUpdateGuard/wwwroot/app.css`
and the inline `MudTheme` in `src/DockerUpdateGuard/Components/Layout/MainLayout.razor.cs`. Both describe a glass look
(translucent surfaces, `backdrop-filter: blur`, gradients on the page, the hero panel and the metric cards, 45 px
shadows, 24 px and 16 px radii, a navy gradient drawer, cards that lift on hover). MudBlazor components do not use the
application's font at all: the theme sets no typography, so they fall back to MudBlazor's Roboto stack (checked
against MudBlazor 9.14.0). The flat refresh (#450) needs one flat token set for both themes, a second font for
headlines and figures, and a MudBlazor theme that matches the tokens, so that the later sub-issues can rebuild the
pages on it. After this feature every page keeps its current structure and renders flat.

The target values are the tables of issue #451 (*Scope*, sections 1–4) and the concept document
`docs/ui-concept/flat-refresh/README.md`; this spec refers to them instead of repeating them.

## Scenarios

- S1: Given the light theme, when a user opens any page, then the page ground is the plain page color (no gradient),
  every panel (hero panel, metric cards, section panels, empty-state panels, summary cards, top bar) is an opaque
  surface with a 1 px hairline border and an 8 px radius, and nothing on the page is blurred, shadowed or drawn with
  a gradient.
- S2: Given the dark theme (toggled, stored, or taken from the system preference), when a user opens any page, then
  the page looks like S1 in the dark token values; no part of the page keeps a light or translucent surface.
- S3: Given any page, when it renders, then its title (the large heading of the page header, the dashboard's hero
  panel and the error and not-found panels), the figures of the metric cards and the product name in the top bar are
  in Space Grotesk, and all other text is in Inter, including text inside MudBlazor components (buttons, chips,
  inputs, tables, alerts, menus). Page titles are 28 px, semibold, letter spacing −0.02 em; section titles are 15 px
  semibold Inter; body text is 14 px with a line height of 1.45.
- S4: Given either theme, when MudBlazor components render (buttons, chips, alerts, inputs, table lines, dividers,
  the drawer), then they take the theme colors of issue #451 section 4 and a 6 px default radius.
- S5: Given a clickable metric or summary card, when the user hovers it, then only its border changes to the control
  border color — it neither lifts, nor gains a shadow, nor scales when pressed; when it receives keyboard focus it
  shows a 2 px outline in the primary color 2 px away from it.
- S6: Given the navigation drawer, when it is shown, then it is a surface-colored panel with a hairline on its right,
  its links and product name in the text color, its section label in the muted text color; the active link is
  semibold on the subtle surface, and a hovered link gets the subtle surface.
- S7: Given a table with links or the resource sparklines of Runtime Containers, when it renders, then links use the
  link color and the CPU, memory, received and sent sparklines use the four chart line colors.
- S8: Given the dashboard's warning and danger metric cards, when they render, then they look like every other metric
  card except that their figure is in the attention or the danger color.

## Errors and edge cases

- E1: Space Grotesk cannot be loaded or loads slowly: the text first shows in the fallback of the stack (Inter, then
  system fonts) and swaps when the font arrives; the page is usable throughout.
- E2: Page titles are MudBlazor headings of the `h3` level today (all 14 of them), and section titles of the `h5`
  level; the selectors the issue names (`.page-header h1`, `.section-header h2`) match no element. The required look
  of S3 holds for the headings as they are rendered, not for those selectors.
- E3: Filled MudBlazor chips and buttons in a status color (Primary, Info, Success, Warning, Error) — used today for
  severities, update states and run states on every page that is not yet rebuilt — draw their label in the
  palette's contrast text, which MudBlazor 9.14.0 defaults to white in both palettes. On the light-colored status
  colors of the dark theme in issue #451 white reaches only 1.8:1 to 2.4:1; in the dark theme these labels use the page ground color
  `#0F1216` instead (issue #451 names it for Primary only), which gives 7.8:1 or more.
- E4: MudBlazor draws its own elevation shadow on surfaces that set no elevation of zero: every table, the dashboard's
  hero panel, the drawer and filled buttons. These show no drop shadow either. Menus, popovers, dialogs and snackbars,
  which float over the content, stay visibly separated from it (by a border or their shadow).
- E5: Below 960 px table rows keep their card layout; each card is flat (surface, hairline border, control radius,
  no shadow), and a row with a severity keeps its 3 px colored rail on the left.
- E6: The drawer is light in the light theme now: none of its texts (product name, section label, links, version
  label and value) keeps a near-white color that would vanish on the white surface.
- E7: A user who asks for reduced motion still gets practically no transitions or animations.

## Non-functional requirements

- N1: No request leaves the application for a font or a style: `App.razor` and `app.css` contain no `http://` or
  `https://` address, today or after the change.
- N2: Space Grotesk is the variable latin subset (weights 300–700, about 22 kB `woff2`) of
  `docs/ui-concept/flat-refresh/mockups/fonts/`, shipped with its SIL Open Font License 1.1 text next to it.
- N3: Every text color and every chip of the token tables of issue #451, and every MudBlazor status color with its
  contrast text, has a contrast of at least 4.5:1 against its background in both themes. (The Lead computed the
  issue's values with the WCAG formula: the lowest are 4.82:1 for the light primary on the page ground and 5.81:1 for
  the light Info chip.)
- N4: Compatibility: no route, action, text, computed value, CSS class name, breakpoint, storage key or render mode
  changes; the server-rendered first paint stays light.

## Acceptance criteria

- AC1: `app.css` contains no `backdrop-filter`, no `linear-gradient`/`radial-gradient`, no `box-shadow` other than an
  `inset` line or `none`, none of the removed tokens (`--dug-secondary`, `--dug-primary-strong`, `--dug-warning`,
  `--dug-shadow-card`, `--dug-shadow-hover`, `--dug-blur`, `--dug-bg-gradient`), and no `.dug-dark` rule except the
  token block; outside the `:root` and `.dug-dark` blocks every color is a token reference (or `inherit`,
  `transparent`, `currentColor`, or a `color-mix` of a token) (S1, S2, E6).
- AC2: Every token of the tables of issue #451 section 1 exists in `:root` with its light value and, where the table
  gives one, in `.dug-dark` with its dark value; `--dug-transition` stays (S1, S2).
- AC3: Space Grotesk and its license text are in `wwwroot/fonts`, the font is declared with `@font-face` and
  `font-display: swap` next to Inter and preloaded in `App.razor` through `@Assets[...]` like `InterVariable.woff2`,
  and the preload points at an existing asset (N1, N2, E1).
- AC4: The MudBlazor theme's default font family is the Inter stack and `h1`–`h4` use the Space Grotesk stack; page
  titles (the `h3` headings of S3) render at 28 px, semibold, −0.02 em, section titles (the `h5` headings in section
  headers) at 15 px semibold in Inter, figures (`.metric-value`) and the product name in Space Grotesk, body text at
  14 px / 1.45 in Inter (S3, E2).
- AC5: The theme the layout hands to MudBlazor carries, in light and in dark mode, the default radius `6px` and the
  palette values of issue #451 section 4 (Secondary = the muted text color of each theme), and in dark mode the
  contrast text `#0F1216` for Primary, Info, Success, Warning and Error (S4, E3).
- AC6: Each pair named in N3 reaches 4.5:1 in both themes, including the dark values the issue lets the implementer
  adjust (N3, E3).
- AC7: Panels, hover, focus, drawer, links, sparklines and the warning and danger cards look as S1, S5, S6, S7 and S8
  say, and below 960 px the row cards as E5 says; reduced motion still switches transitions off (S1, S5–S8, E5, E7).
- AC8: Tables, the hero panel, the drawer and filled buttons show no MudBlazor elevation shadow, while menus,
  popovers, dialogs and snackbars stay visibly separated from the content (E4).
- AC9: The dark-mode toggle, its storage key `dug-dark-mode`, the fallback to the system preference, the light first
  paint and the class `dug-dark` on the layout behave as before, and the existing tests of the layout pass unchanged
  (S2, N4).
- AC10: `docs/ARCHITECTURE.md` section 9 describes the token layer, the two fonts and the theme as built, and the Web
  UI area document states the rules of *Area documents* below (N1, N3).

## Out of scope

- Markup changes of pages and layout, new components, removal of the hero panel or the metric cards (sub-issues
  2–9), renaming CSS classes.
- The series colors of the three resource charts on the Runtime Container detail page: `app.css` has no rule that
  colors them, MudBlazor takes them from the chart's options in the page's markup, so they follow the chart tokens
  with the rebuild of that page (#456).
- Column heads in sentence case, chip sizes, the 44 px control height and the content width of the concept document:
  they come with the components and pages of the later sub-issues.
- Removal of `--dug-surface-solid` (#459).

## Open questions

- Should the removed tokens stay as aliases until 9/9 to keep this diff small, or be replaced at their use sites now?
  Answered: replaced now, no aliases. Every use site is in `app.css` itself — no Razor, C# or script file references
  a `--dug-*` property — and there are only five rules besides the ones this feature deletes anyway: the received
  sparkline (`--dug-secondary` → `--dug-chart-net-rx`), `.table-link` and the hover of the runtime container name
  icon (`--dug-primary-strong` → `--dug-link`), the warning metric card icon and `.summary-remediation--warning`
  (`--dug-warning` → `--dug-attention`). Aliases would save about five lines, give old names new meanings and leave a
  removal to 9/9 that this feature can do at no extra cost; the shadow, blur and gradient tokens leave with the rules
  that use them, which the flat look removes in any case.
- Do the page-title and section-title selectors of the issue apply? Answered: no (from the code, see E2); the criteria
  name the headings by what renders.
- Which contrast text do the dark status colors get? Answered: the page ground color
  `#0F1216`, from the contrast computation (see E3).

## Area documents

- `docs/areas/web-ui.md`, *Light and dark mode*: both themes are flat and come from one set of design values with a
  light and a dark variant; text and status labels keep at least 4.5:1 against their background in both; the UI's
  fonts (Inter for text, Space Grotesk for titles and figures) and styles are served by the application itself, and
  the browser loads nothing from another host for them.
- `docs/ARCHITECTURE.md`, section 9 *UI layer*: the token layer in `app.css`, the MudBlazor theme in the layout that
  mirrors it, and the two self-hosted fonts.
