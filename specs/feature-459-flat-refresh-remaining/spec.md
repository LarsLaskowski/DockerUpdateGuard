# Spec: Flat refresh 9/9 — remaining detail pages, error pages and removal of the old styles

Source: Issue #459 (part of #450)
Status: Approved by Lead

## Problem

After the sub-issues #451–#458, the My Image, Observed Image and Docker Instance detail pages and the error and
not-found pages still have the old structure: a generic page title with an eyebrow label, section descriptions, a grid
of summary cards and MudBlazor chip colors. Unlike the refreshed Runtime Container detail page, they bury the subject's name
in the second block and spread the facts over cards. `app.css` still carries
rules that no markup uses (hero panel, metric cards, `--dug-surface-solid`), and the old color helpers
`ScanStatusDisplayFormatter` and `VulnerabilityDisplayFormatter` are left for these pages only
([decision 0079](../../docs/decisions/0079-statuses-map-to-tones-in-one-mapping-beside-the-chip-colors-of-unconverted-pages.md)).
The refresh is finished when every page follows one pattern and nothing unused is left.

Checked against the code (base `3cd5dab`), the issue differs: `MetricGridSkeleton`, `.section-paper--accent`, `.nav-section-label` and the
old top-bar rules are already gone; a test that reads the stylesheet already exists (`AppStylesheetTests`); the image
detail pages show no latest-scan time, no rescan and no `Checked` line today; the Docker Instance detail page shows
no usage of the instance itself (removed in `64f8ffc`) and no connection kind; the issues #40, #36, #274 and #278 are
closed — detail pages already show a not-found note
([0059](../../docs/decisions/0059-a-detail-page-shows-a-missing-record-or-a-failed-load-inline.md)), timestamps are
UTC ([0058](../../docs/decisions/0058-timestamps-are-shown-in-utc-with-an-explicit-suffix.md)), and *Web UI* lists
no known gaps to remove.

## Scenarios

Layout terms (header, *Details* panel, main column, panel meta, flush table) are those of
[Detail pages](../../docs/areas/detail-pages.md); timestamps are `yyyy-MM-dd HH:mm UTC`; status and severity chips
take their tone from the shared mapping ([Web UI](../../docs/areas/web-ui.md#shared-display)).

- S1: Given an own image, when the user opens `/my-images/{id}`, then the header shows the breadcrumb
  `My Images / {name}` (the first part a link to `/my-images`), the image name as the title, beside it the
  vulnerability chips as in the [vulnerability cell](../../docs/areas/list-pages.md#vulnerability-cell) (the highest
  active severity, plus the status chip when the status is not `Findings detected`; without active findings the status
  chip alone), and the line `{image reference} · {scan status indicator} {start of the latest scan}`. The browser tab
  still reads `My Image Details`. No generic title, eyebrow label, section description or summary card appears.
- S2: Given an observed image, when the user opens `/observed-images/{id}`, then the header is the same with
  `Observed Images / {name}` linking to `/observed-images`, and before the vulnerability chips a neutral chip
  `Own image from Docker account` or `Manual image`. The tab still reads `Observed Image Detail`.
- S3: On both image pages the *Details* panel lists, in this order, with a muted label, a semibold value and muted
  lines, separated by hairlines:
  1. *Image*: the reference; the description below it when there is one.
  2. *Latest scan*: the scan status indicator, the start time of the latest scan, and its message as stored.
  3. *Base runtime*, only with a derived-runtime alert: the chip `Runtime warning` (warning tone) for an own image, else
     `Runtime hint` (info tone) — on both pages by the image's source, so a manual image opened under `/my-images/{id}`
     now shows `Runtime hint` — then the summary and the details when present.
  4. *Vulnerabilities*: the assessment as on the Runtime Container detail page — status, severities, source and count,
     `Checked {time}` when the image was checked, the stored message — and the text button `Rescan`, announced as
     `Rescan vulnerabilities`.
  5. *Base image vulnerabilities*, only when base images have active findings: the chip `Findings detected` (warning
     tone) and the summary.
- S4: Given the user clicks `Rescan` on an image page, then the button shows progress, the current image version is
  rescanned as by the per-image rescan of the lists ([Web UI](../../docs/areas/web-ui.md#actions)), and the page
  reloads its data.
- S5: On both image pages the main column holds these panels in this order, without description lines, each under
  today's condition:
  1. *Running containers* — on Observed Image detail only for an own image: columns `Container` (a link to the
     container's detail page, its observation time muted below), `Instance`, `Status` (a status chip) and `Image`; with
     none, today's text (`This image is currently not linked to a running container.`, on Observed Image detail
     `This own image is currently not linked to a running container.`).
  2. *Update findings*: the chip `Updating may resolve up to {n} of {m} active findings` (info tone) under today's
     condition, then `Type`, `Summary`, `Recommended`, `Tag candidates`; with none, `No update findings are currently
     stored.`.
  3. *Vulnerability findings* — on My Image detail only when there are findings, on Observed Image detail always — with
     the meta `{n} active · checked {time}` (`{n} active` when never checked) and the findings table flush in the panel.
  4. *Base image chain*: `Depth`, `Base image`, `Source`, `Vulnerabilities` (status chip, severity chips,
     `{n} active · {source}`); with none, today's text (`… for this image.`, on Observed Image detail `… for this
     observed image.`).
  5. *Scan history*, on My Image detail only and only when runs exist: the 20 most recent scan runs of the image, newest
     first, with `Status` (scan status indicator), `Trigger`, `Started` and `Error`.
- S6: Given a window below 960 px, the image pages show one column with *Details* directly after the header; from
  960 px the main column stands left and *Details* right, as on the Runtime Container detail page.
- S7: Given a Docker instance, when the user opens `/docker-instances/{id}`, then the header shows the breadcrumb
  `Docker Instances / {name}`, the instance name as the title, no chips, and the line `{endpoint, masked} · {connection
  kind}`; below it one panel `Containers` with the meta `{n} containers` (`1 container`) and the containers currently
  observed on the instance: `Container` (as in the Runtime Containers list: a link to the container, the tag as `{tag} ({resolved version})` when an alias resolves — today's
  `{tag} · {resolved version}` takes the list's separator — and `Own image · {name}` linking to the image when one is linked), `CPU`, `Memory` and
  `Network` with today's values. There is no *Details* column and no resource usage panel. The tab still reads
  `Docker Instance Detail`.
- S8: Given a request that fails or an unknown route, when `/error` or `/not-found` renders, then one panel, centered,
  at most 560 px wide and 96 px below the header, shows an `h1` in the display font at 28 px with `Unexpected error` or
  `Page not found`, the existing text muted (`The current request could not be completed.`, `The requested page could
  not be found.`), and on the not-found page `Back to dashboard` as a secondary button to `/`; no icon, eyebrow label or
  colored background. Tab titles, routes and when each page appears do not change.

## Errors and edge cases

- E1: An image never scanned: the indicator shows `NotScanned`, without a time, in the header line and in *Latest scan*.
- E2: A latest scan with status `Running`: the indicator shows `Running` with the start time; no completion is implied.
- E3: No description, no scan message, no runtime alert details: the line is left out, no empty line remains.
- E4: A rescan fails: `Vulnerability rescan failed: {reason}` appears under the assessment, the page stays usable,
  and the failure is logged as `VulnerabilityRescan` ([Web UI](../../docs/areas/web-ui.md#limits-and-errors)).
- E5: The route changes to another image while a rescan runs: its outcome or error is not shown on the new image
  ([0060](../../docs/decisions/0060-a-detail-page-acts-only-on-the-state-of-its-current-route.md)).
- E6: Long names, references, endpoints or messages wrap; no page scrolls sideways.
- E7: An unknown identifier: the header shows the tab title as page title (`My Image Details`, `Observed Image Detail`,
  `Docker Instance Detail`) and the breadcrumb link alone, no chips and no description line, then today's not-found
  note with its link back (`This image does not exist.`, `This observed image does not exist.`, `This Docker instance
  does not exist.`); no columns.
- E8: A failed load: the same header and today's alert (`Loading the image failed: {reason}` and the others of
  [Web UI](../../docs/areas/web-ui.md#limits-and-errors)), logged as today.
- E9: While loading: a skeleton of the header and of both columns (image pages) or of the header and the
  *Containers* panel (Docker Instance detail).
- E10: An instance without current containers: the meta `0 containers` and the note `No containers are currently
  observed on this Docker instance.` instead of an empty table.
- E11: A route change to another identifier clears the shown record at once and shows the skeleton, as
  [Web UI](../../docs/areas/web-ui.md#general) states for every detail page.

## Non-functional requirements

- N1: Every page, in both themes, at 390, 768 and 1280 px: no horizontal overflow.
- N2: Text contrast of at least 4.5:1 (3:1 from 24 px) against its background in both themes, chips, muted text and
  links on the subtle surface included; every interactive element reachable by keyboard, with a visible focus outline,
  an accessible name; primary and secondary buttons and fields at least 44 px high, as
  [Web UI](../../docs/areas/web-ui.md#shared-display) states.
- N3: No gradient, blur or elevation shadow anywhere; `app.css` keeps only rules whose classes the application's
  markup or code uses (MudBlazor's own classes excepted).
- N4: No change to routes, persisted state, data loaded or computed, run and sample counts, timestamp format, load and
  error messages and their logging, beyond the additions S1–S4, S7 and E10 name.
- N5: The masked endpoint is shown as the view service delivers it today; no unmasked URL reaches the page.

## Acceptance criteria

- AC1: My Image detail shows the header of S1 — breadcrumb, title, vulnerability chips and the description line with
  the indicator and the latest scan's start time — and no eyebrow, generic title, section description or summary card
  (S1, E1, E2).
- AC2: Observed Image detail shows the header of S2 with the neutral source chip in today's wording (S2).
- AC3: Both image pages show the *Details* panel of S3 with its entries in order, each conditional entry only under
  its condition, and the base runtime chip chosen by own or manual image (S3, E3).
- AC4: The *Vulnerabilities* entry offers `Rescan`, announced as `Rescan vulnerabilities`; a rescan reloads the page,
  a failure shows and logs the message of E4, and an outcome of an earlier route is not shown (S4, E4, E5).
- AC5: Both image pages show the main-column panels of S5 in order, each under its condition, with the columns, meta
  texts, empty texts and the 20-run scan history stated there (S5).
- AC6: The image pages lay out *Details* and the main column as S6 states (S6, E6).
- AC7: The three detail pages show, for an unknown identifier, a failed load and while loading, the header, note,
  alert or skeleton of E7–E9, and clear on a route change as E11 states (E7, E8, E9, E11).
- AC8: Docker Instance detail shows the header and the *Containers* panel of S7, with the empty note of E10, and no
  *Details* column or resource usage panel (S7, E10, N5).
- AC9: The error and not-found pages show S8's panel with their existing titles, texts and link, and no icon or
  eyebrow (S8).
- AC10: `app.css` has no rule or token for `.hero-panel`, `.hero-description`, `.hero-meta-card`, `.metric-card*`,
  `.metric-label`, `.metric-value`, `.summary-card` (the bare class), `.summary-grid`, `.summary-label`, `.summary-value`,
  `.page-eyebrow`, `.section-eyebrow`, `.details-grid` or `--dug-surface-solid`, and every other class
  it styles is used by the application (MudBlazor's own excepted; `.summary-card__detail-toggle`, `.summary-card__detail`
  and `.summary-remediation*` stay, as the assessment card uses them); `ScanStatusDisplayFormatter`,
  `VulnerabilityDisplayFormatter`, the detail pages' private color helpers and the assessment card's framed variant
  are gone, as is any other component no page uses (N3).
- AC11: A check of every page in both themes at 390, 768 and 1280 px finds no horizontal overflow, no text below the
  contrast rule, no interactive element without keyboard focus outline or accessible name, no
  primary or secondary button or field below 44 px, and no gradient, blur or
  elevation shadow; findings are fixed in this change (N1, N2, N3).
- AC12: *Web UI*, *Detail pages*, section 9 of `docs/ARCHITECTURE.md` and `docs/ui-concept/flat-refresh/README.md`
  describe the interface as built (N4).

## Out of scope

- New sections or values beyond those S1–S4 and S7 name; a resource usage panel for the Docker instance (the page
  shows no instance usage today).
- A not-found HTTP status for detail routes and browser-local timestamps (#40 and #36 are closed with an inline note
  and UTC times; both stay as they are).
- Changing the Runtime Container detail page, the list pages or the dashboard beyond removing what AC10 names.

## Open questions

- One shared component with two routes, or two pages sharing panels? Answered: two pages. Routes, tab titles, not-found
  texts, load messages, persisted state and section conditions differ (S5, E7, E8); what they show identically is built once and used by
  both. The shared pieces are the plan's.
- The issue asks for content today's pages do not show (the latest scan's time, the rescan with its `Checked` line on
  the image pages, the connection kind) and also says what the pages show must not change and new content is out of
  scope. Answered: the explicitly named items of the issue's *Scope* are in, nothing else (N4). The time is the start
  of the latest observed-image scan run, the run whose status and message the page already shows (its completion may
  be missing while it runs).
- My Image *Scan history* shows today `Type`, `Status` with the error below, `Trigger`, `Started`, `Completed`; the issue
  lists `Status`, `Trigger`, `Started`, `Error`. Answered: the issue's columns, as on the Runtime Container detail page.
  `Type` is always the observed-image scan (only those runs reference an image); the completion time is dropped — the
  one value of today that this page loses, named here for the Product Manager's approval.
- *Resource usage* on Docker Instance detail "when the page shows usage for the instance today"? Answered: it does
  not, so no panel (the view service still loads the instance's history; whether to drop that load is the plan's).
- Where does the own-image link go on Docker Instance detail? Answered: in the container cell as in the Runtime Containers list (S7),
  replacing today's separate `Own image` column and its `No own image link` text.

## Area documents

- `docs/areas/detail-pages.md`: scope widens to all four detail pages; new sections *Image detail header*, *Image
  details panel* and *Image main column* (S1–S6, E1–E3) beside the Runtime Container ones, *Docker Instance detail* (S7,
  E10), and the shared not-found, failure and loading states (E7–E9); *Not here* loses "the other detail pages".
- `docs/areas/web-ui.md`: the route rows of the three detail pages point to *Detail pages*; the error and not-found rows
  describe S8; the *General* section reads as one description of the refreshed interface and drops the bullet on the
  old scan status chip colors of the image detail pages; *Rescan (per image)* lists My Image and Observed Image detail.
  At 4777 words it is near `AREA_MAX_WORDS`, so detail moves to *Detail pages*.
- `docs/ARCHITECTURE.md` section 9 and `docs/ui-concept/flat-refresh/README.md` (a note that the concept is
  implemented and what the implementation decided differently) are documentation updates, not area documents.

## Challenge

- MAJOR 1 (AC10 forbids `.summary-card*`, but `.summary-card__detail-toggle` and `.summary-card__detail` are used by
  the assessment card): accepted. AC10 names the bare `.summary-card` and states that those two classes and
  `.summary-remediation*` stay.
- MINOR 1 (base runtime chip changes on My Image detail): accepted. S3 states that both pages choose the chip by the
  image's source, so a manual image under `/my-images/{id}` now shows `Runtime hint`.
- MINOR 2 (tag format in S7 ambiguous): accepted. S7 names the list's `{tag} ({resolved version})` and records the
  separator change from today's `·`.
- MINOR 3 (N2 widens the 44 px rule; AC11 lacks a height check): accepted. N2 follows *Web UI* (primary and secondary
  buttons and fields), and AC11 checks that height.
- MINOR 4 (E10's note missing from N4's additions): accepted. N4 lists E10.
