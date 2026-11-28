# Spec: Flat refresh 2/9 — shared components for status, severity, page header, panel and tables

Source: Issue #452 (part of #450, after #451)
Status: Approved by Lead

## Problem

The pages color statuses with MudBlazor chip colors from several mappings: `ScanStatusDisplayFormatter` for scan
statuses (one shared mapping since #548, which fixed #274 — the issue's "seven copies" and uncolored
`Succeeded`/`Partial` are no longer the case), two private copies of the update-state mapping (`RuntimeContainers`,
`RuntimeContainerDetail`), four page wrappers of `VulnerabilityDisplayFormatter`, and a fixed info chip for every
runtime status. Chip colors therefore come from MudBlazor's palette, not from the flat-refresh tokens of #451. Page
headers, sections and tables are built by hand on each page in two or more shapes, and the table head is uppercase with
a nested border. The page sub-issues of #450 (3 and 5–9) need one set of building blocks to convert the pages to; the
issue's *Target* mockups show them.

## Scenarios

- S1: Given a status text a view model carries (scan status, update state, vulnerability status, runtime status or
  severity), when a component asks for its tone, then it gets the tone of the issue's mapping table (§1), with the
  answers of *Open questions* for the values the table does not name.
- S2: Given a text and a tone, when a `StatusChip` renders, then the user sees the text in the chip color pair of that
  tone (issue §2), in both themes.
- S3: Given a scan status, when a `ScanStatusIndicator` renders, then the user sees a dot and the status text with the
  dot color, weight and text color of its tone (issue §3); the text alone carries the meaning.
- S4: Given a severity summary with findings, when a `SeverityBar` renders, then the user sees one segment per
  severity with findings, widths in proportion to the counts, a legend `2 critical, 9 high, …` of the non-zero counts,
  and a screen reader reads `Severity distribution: 2 critical, 9 high, 14 medium, 6 low`.
- S5: Given a title and optional description, actions, breadcrumb and title content, when a `PageHeader` renders,
  then the user sees one page heading with those parts as issue §5 lays them out; while a page loads, its header
  skeleton has the same shape.
- S6: Given a title and content, when a `SectionPanel` renders, then the user sees a bordered flat panel with one
  section heading, the optional meta text or header content on the right, and the content, edge to edge when flush;
  a table skeleton has the same shape.
- S7: Given any page with a table, then its head reads in sentence case without letter spacing, rows are separated by
  hairlines, and below 960 px each row is a flat card (issue §7).
- S8: Given any page, then no button label is uppercase; filled primary buttons, icon buttons in table body rows,
  text fields and selects are at least 44 px high with the flat token colors of issue §8; pager buttons, top bar
  buttons and buttons of another color keep their look apart from the case.
- S9: Given a list row with the per-image rescan, then the user sees a 44 px icon button announced as `Rescan
  vulnerabilities`, the tooltip `Rescan for vulnerabilities now`, and next to it `Checked <time>` or `Never scanned`;
  the action behaves as before ([Web UI](../../docs/areas/web-ui.md#actions)).
- S10: Given the vulnerability widgets shared by the pages (severity chips, findings table, assessment card), then
  they show the same texts as today in `StatusChip`s of the tones in *Open questions* Q6.

## Errors and edge cases

- E1: A status value of another case (`succeeded`, `UP TO DATE`), an empty or missing value, or one the mapping does
  not know (`NotSet`, `NotScanned`, `No tag data`, `Not evaluated`) — case is ignored; unknown and empty status values
  are `Neutral`; the text is shown as delivered. A severity value is mapped on its own: any value outside the four
  (empty, missing, `Unknown`) is `Low`, never `Neutral`.
- E2: `Findings detected` with a summary whose findings all have another severity, or with no summary or no counted
  finding — the tone is `Low` (Q5).
- E3: A vulnerability status other than `Findings detected` together with a summary that has findings (a `Failed`
  check with earlier findings) — the status decides (`Danger`), not the severities (Q7).
- E4: A severity summary with a total of 0, or none at all — the `SeverityBar` renders nothing, no empty bar and no
  label.
- E5: Findings of another severity only — the bar shows one low segment and the legend `N low`.
- E6: A very unequal summary (1 critical, 500 low) — every non-zero severity keeps a visible segment: each segment's
  share is weighted by its count, and a minimum width keeps the smallest one visible.
- E7: A rescan that is running or fails — the button is disabled while it runs; a failure shows the fixed message
  next to the button as today; the button can be pressed again afterwards.
- E8: Buttons in the error color keep it: the outlined Stop and Restart on Runtime Container detail and the filled
  Stop/Restart confirm button of the confirmation dialog ([Web UI](../../docs/areas/web-ui.md#container-actions-section))
  (Q8).
- E9: Long titles, meta texts and actions on a narrow screen wrap below the text; nothing overflows the panel.
- E10: Status texts with markup characters are shown as text, never as markup.
- E11: A disabled button (an action that is running) keeps MudBlazor's disabled look; the §8 color rules do not make it
  look enabled ([Web UI](../../docs/areas/web-ui.md#actions)).

## Non-functional requirements

- N1: Colors, radii and fonts come only from the `--dug-*` tokens of #451, so the dark theme needs no rule of its own
  ([0077](../../docs/decisions/0077-the-dark-theme-tokens-apply-to-the-whole-document-while-the-layout-is-dark.md));
  no shadow ([0078](../../docs/decisions/0078-mudblazor-elevation-shadows-are-switched-off-in-the-theme.md)).
- N2: Every text the components draw keeps a contrast of at least 4.5:1 against its background in both themes,
  including the `ScanStatusIndicator` texts on the panel surface.
- N3: Accessibility: the dot of `ScanStatusIndicator` and the bar segments are not announced on their own; the bar
  has `role="img"` and its `aria-label`; the rescan button has its `aria-label`; interactive targets are at least
  44 × 44 px.
- N4: No page's own markup changes, and the pages' existing chip mappings stay; the global table, button and input
  styles of issue §7–§8 and the changed shared components are the only changes the pages show now.
- N5: No new configuration, logging, metric or dependency (*Out of scope*).

## Acceptance criteria

- AC1: The status mapping yields, for every status value of the issue's table (§1) and the values Q4 adds, its tone,
  ignoring case, and `Neutral` for unknown, empty and missing values; the runtime tones are those of Q2. A separate
  severity mapping yields `Critical`, `High`, `Medium` or `Low` for those four (any case) and `Low` for every other
  value, empty, missing and `Unknown` included (S1, E1).
- AC2: `Findings detected` yields the tone of the highest severity with a count above 0, and `Low` when the summary
  counts only other severities, is empty or missing; any other vulnerability status yields its own tone whatever the
  summary holds (E2, E3).
- AC3: `StatusChip` renders `<span class="dug-chip dug-chip--{tone}">` with the text, one class per tone, and
  `app.css` colors each class from the chip token pair issue §2 assigns it (S2, N1, N2, E10).
- AC4: `ScanStatusIndicator` renders a dot hidden from assistive technology and the status text for every scan status
  and an unknown one, with the tone class that gives `Succeeded` the success and `Partial` the warning styling of
  issue §3 (S3, N2, N3).
- AC5: `SeverityBar` renders, for a summary with findings, one segment per non-zero severity whose flex weight equals its
  count (other severities counted as low) and which has a minimum width that keeps it visible (tests assert the
  weights, not pixel widths), the legend of the non-zero counts in order critical, high, medium,
  low, and `role="img"` with the `aria-label` `Severity distribution: <legend joined by ", ">`; for a total of 0 or no
  summary it renders nothing (S4, E4, E5, E6).
- AC6: `PageHeader` renders one `h1` with the title, no eyebrow label, and its description, actions, breadcrumb and
  title content only when given; `PageHeaderSkeleton` no longer renders `hero-panel` and has the header's shape (S5,
  E9).
- AC7: `SectionPanel` renders one `h2` with the title, the meta text or the header content (the header content when
  both are given), its content, and a flush variant; `TableSkeleton` no longer renders `section-paper` and has the
  panel's shape (S6, E9).
- AC8: `app.css` styles `.section-table` as issue §7 says: sentence-case head of 13 px weight 500 without letter
  spacing, hairline rule above and below the head, `--dug-border-inner` between rows, the cell padding of §7,
  tabular figures, no container border, radius or background inside a flush panel, and below 960 px flat cards on
  `--dug-surface` with a 1 px `--dug-border` and radius `--dug-radius-lg` (today `--dug-radius-md`), whose label in
  front of a value is 12 px, sentence case, without letter spacing, in `--dug-text-faint` (S7).
- AC9: `app.css` styles buttons as issue §8 says: no button is uppercase; the primary background and text rule
  matches filled buttons of the primary color only, the secondary rule outlined buttons of the default and primary
  color only, the row icon button rule icon buttons in `.section-table` body rows only (not the table pager or the top
  bar), none of them a disabled button; text fields and selects at least 44 px high, outlined fields with a 1 px
  `--dug-border-control` border and radius `--dug-radius-md`, labels 13 px weight 500, and the findings table's search
  field outlined. A stylesheet test asserts that no color rule of §8 matches a filled or outlined
  button of the error color (S8, E8, E11, N3).
- AC10: The rescan control is an icon button with `aria-label="Rescan vulnerabilities"` inside the tooltip `Rescan
  for vulnerabilities now`, disabled while the rescan runs, with `Checked <time>` / `Never scanned` and the error
  message as today (S9, E7).
- AC11: `VulnerabilitySeverityChips`, `VulnerabilityFindingsTable` and `VulnerabilityAssessmentCard` render their
  chips as `StatusChip`s with today's texts in the tones of Q6, the findings table in the table style of AC8 (S10).
- AC12: The page tests pass without changes to their assertions on page markup or chip colors (N4).

## Out of scope

- N5: nothing new to configure, log, measure or depend on.
- Converting any page, the dashboard or the app shell, and removing the pages' private mappings,
  `ScanStatusDisplayFormatter` or the page uses of `VulnerabilityDisplayFormatter` — the page sub-issues of #450.
- Coloring a status by anything other than the mapping; a progress spinner on the rescan button (it has none today).
- Moving the label of a text field or select above the field: MudBlazor draws it inside the field, and only the
  page's markup can change that (the page sub-issues of #450 that convert the forms).
- The `aria-label` of icon buttons in page markup (the Vulnerabilities expand button gets the row style now, its
  label with its page sub-issue).

## Open questions

- Q1: Should the tone mapping live in `VulnerabilityDisplayFormatter` (renamed) or in a new formatter next to it? Answered: (Lead) a new shared mapping next to it, with its own tone type. `VulnerabilityDisplayFormatter` and
  `ScanStatusDisplayFormatter` return MudBlazor colors the unconverted pages still bind to; renaming or extending them
  would edit those pages, which issue §*Behavior that must not change* rules out. They stay unchanged and are removed
  when the last page stops using them.
- Q2: Runtime status tones? Answered: (Lead, adopting the issue's proposal) `Running` `Info`, `Paused` and
  `Restarting` `Warning`, `Exited`, `Dead`, `NotSet` and any other `Neutral`. `Running` keeps today's blue; a paused or
  restarting container is one a user may need to look at; a stopped container is often intended, and the status is
  that of the last runtime scan, not live. No page shows these tones in this issue.
- Q3: `Pending` is `Neutral` in the issue's mapping, orange today ([Web UI](../../docs/areas/web-ui.md#general))? Answered:
  (code) the application never stores `Pending`
  (`ScanRunStatus.Pending` is assigned nowhere), so no user sees the difference; the issue's table holds, and the
  area document's sentence changes with the first page that adopts the indicator.
- Q4: Values the table does not name? Answered: (code and issue) scan statuses `NotSet` and `NotScanned`, update
  states `No tag data` and `Not evaluated` (from `ApplicationViewService`) are `Neutral` ("any other"); today the
  update-state copies show the latter two in blue.
- Q5: `Findings detected` without a counted known severity? Answered: (Lead) `Low`, the severity mapping's default for
  "anything else"; today such a chip is orange.
- Q6: Tones of the shared widgets' other chips? Answered: (Lead, today's meaning kept) severity chips by severity,
  `N Unknown` `Low`, `+N more` `Neutral`; findings table severity by severity, `New` `Danger`, active `Warning`,
  inactive `Neutral`; assessment card status by the mapping, `+N since last scan` `Danger`, `−N fixed since last
  scan` `Success`.
- Q7: Status or severities first? Answered: (issue table) the status; only `Findings detected` looks at the
  severities. Today any summary with findings decides the color whatever the status.
- Q8: Issue §8 gives every outlined button the neutral secondary look, which would take the error color from Stop and
  Restart ([Web UI](../../docs/areas/web-ui.md#container-actions-section)). Answered: (Lead) the secondary look applies
  to outlined buttons of the default and primary color, and the primary look to filled buttons of the primary color;
  error buttons, outlined or filled (the dialog's Stop/Restart confirm button), keep their color.

## Area documents

- `docs/areas/web-ui.md`, *Light and dark mode* (or a new *Shared display* subsection): tables in sentence case with
  hairline rows and flat cards below 960 px; buttons and fields not uppercase and at least 44 px high; status chips
  colored by tone from the theme's chip pairs; the tone of vulnerability statuses and severities (the scan, update and
  runtime rows join with the page sub-issues that show them, replacing the scan status chip sentence); in *Light and
  dark mode* the contrast sentence's clause "filled status chips and buttons of the dark theme draw their label in the
  dark page color" is reworded: the shared components' chips take their label from the tone's chip token pair; the per-image
  rescan announced as `Rescan vulnerabilities`; the severity bar's legend and spoken distribution. About +250 words on
  3870, below `AREA_MAX_WORDS`.
- `docs/ARCHITECTURE.md` section 9: `Components\Common` also holds the status, severity, header and panel building
  blocks, and `UI\` the one tone mapping they share.

## Challenge

- 1 (major) Filled error buttons unprotected: accepted. E8, AC9 and Q8 now keep the error color for filled buttons
  too (the confirmation dialog's Stop/Restart button), limit the primary rule to filled primary-color buttons, and
  AC9 requires a stylesheet test that no §8 color rule matches an error button.
- 2 (minor) S8 wider than §8: accepted. S8 and AC9 follow §8: no uppercase for all buttons; 44 px for filled primary
  buttons, icon buttons in `.section-table` body rows, text fields and selects; pager and top bar buttons keep their
  look.
- 3 (minor) Row card radius: accepted, decided `--dug-radius-lg` as issue §7 says (cards then match the panels'
  radius). AC8 states it with the card label (12 px, sentence case, no letter spacing, `--dug-text-faint`, replacing
  the uppercase label). `AppStylesheetTests.AppStylesheetRowCardsBelowBreakpointAreFlatSurfaceCards` asserts
  `--dug-radius-md` today and must follow; the plan names it.
- 4 (minor) Dark-theme contrast sentence: accepted. *Area documents* lists the rewording of that clause of
  `docs/areas/web-ui.md`, *Light and dark mode*.
- 5 (minor) Severity default vs status default: accepted. E1 and AC1 now name two mappings: status values default to
  `Neutral`, severity values (empty, missing, `Unknown` included) to `Low`.
- 6 (minor) AC5 vs E6: accepted. A segment's flex weight equals its count and a minimum width keeps it visible; tests
  assert the weights, not pixel widths (AC5, E6).
