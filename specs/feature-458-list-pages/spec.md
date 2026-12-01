# Spec: Flat refresh 8/9 — list pages My Images, Observed Images, Base Images, Docker Instances and Scan History

Source: Issue #458
Status: Approved by Lead

## Problem

Five list pages still have the old look: an eyebrow, a section description repeating the page's, per-page chip
colors, and a hand-built vulnerability cell that differs per image page. Runtime Containers and Vulnerabilities are
already flat (#455, #457), so the same state reads differently across pages. On Docker Instances the latest scan is
grey text under the name, so a `Partial` or `Failed` scan does not stand out.

Two claims of the issue are stale: #274 (scan status colors) and #278 (Scan History description) are fixed on `main`;
this feature keeps them fixed. Layout and texts follow the issue's *Scope* and the mockups in
`docs/ui-concept/flat-refresh/`; where the issue and the code disagree, *Open questions* decides.

## Scenarios

- S1: Given any of the five pages, when it loads, then it shows the page header (`PageHeader`) with its title and one
  sentence and no eyebrow, then one panel (`SectionPanel`) per list, with its title and a muted meta text on the
  right and no description line. The table fills the panel to its edges, with sentence-case column heads in the
  stated order. Names that lead to a detail page are semibold links. Every scan status is a dot with its status text
  (`ScanStatusIndicator`) in the shared tone (`Succeeded` green, `Partial` orange, `Failed` red, `Running` blue).
  Every other state is a `StatusChip`. While a page loads, its panel shows the table skeleton with the panel title.
- S2: Given My Images, then the header reads `My Images` — `Own images discovered from the configured Docker Hub
  account; running ones come first.`. The panel title, also on the loading skeleton, is the configured Docker Hub user name, or `Images from Docker
  account` without one (today `Images from Docker account ({user name})`). The meta reads
  `{n} images · {r} running` (`1 image`), where `r` counts the images with at least one running container. The columns
  are *Name*, *Image*, *Latest scan*, *Running*, *Base runtime* and *Vulnerabilities*:
  - *Name*: a link to `/my-images/{id}`, with the description muted below it.
  - *Image*: the reference, which breaks anywhere.
  - *Latest scan*: the indicator, with the scan message muted below it.
  - *Running*: `{n} containers`, or `1 container`, as plain text, or `Not running` in muted text. No chip.
  - *Base runtime*: the alert summary, semibold in the high-severity text color, or `No runtime warning` in muted
    text. No chip.
  - *Vulnerabilities*: the shared cell (S7).
- S3: Given Observed Images, then the header reads `Observed Images` — `Manually tracked images. Register a registry
  reference to scan it right away.`. A panel `Register image` shows the labels above three fields in one row: `Name`;
  `Image reference`, wider, with the placeholder `registry/repository:tag`; and `Description` with a muted
  `(optional)`. The primary button `Register and scan` ends the row, aligned with the fields. Below the row stays the
  muted formats hint of today. A panel `Manual images` follows, with the meta `{n} images` (`1 image`). Its columns
  are *Name*, *Image*, *Latest scan*, *Updates*, *Base runtime* and *Vulnerabilities*:
  - *Name*, *Image* and *Latest scan*: as on My Images, with the link to `/observed-images/{id}`.
  - *Updates*: the number of active update findings in medium weight, or `—` for 0.
  - *Base runtime*: the runtime hint summary in muted text, or `—`. No chip.
  - *Vulnerabilities*: the shared cell.
- S4: Given an operator who fills in the registration form, when they submit it, then the required-field messages,
  the busy button, the error alert with its `Open own image` link and the move to the new image's detail page work as
  today.
- S5: Given Base Images, then the header reads `Base Images` — `Base images shared by two or more enabled images or
  containers, with the images built on them, the containers that run them and their vulnerability status.`. The
  browser tab title reads `Base Images`. A panel `Base image overview` follows, with the meta `{n} base images`
  (`1 base image`). Its columns are *Base image*, *Parent images*, *Runtime containers*, *Observed images* and
  *Vulnerabilities*:
  - *Base image*: the reference in semibold.
  - *Parent images*: one plain reference per line, or `No parent image recorded` in muted text.
  - *Runtime containers*: one link per line to the container's detail page, with the instance name muted beside it,
    or `No linked container` in muted text.
  - *Observed images*: the count.
  - *Vulnerabilities*: the chips of S7 (highest active severity, the status beside it when it is not `Findings
    detected`; the status alone without active findings). Below them, muted, the line `{count} active · {source}`,
    and the assessment message when there is one. No rescan button. The per-severity counts of today's compact chips
    leave this list.
- S6: Given Docker Instances with two or more instances, then the header reads `Docker Instances` — `Configured Docker
  endpoints with their connection, latest runtime scan and current resource usage.`. A panel `Configured instances`
  follows, with the meta `{n} instances · {c} containers` (`1 instance`, `1 container`), where `c` is the sum of the
  instances' container counts. Its columns are *Name*, *Endpoint*, *Connection*, *Latest scan*, *CPU*, *Memory*,
  *Network* and *Containers*:
  - *Name*: a link to `/docker-instances/{id}`.
  - *Endpoint*: the masked endpoint in a 13 px monospace font, which breaks anywhere.
  - *Latest scan*: the indicator, with the completion time below it, muted.
  - *CPU*, *Memory* and *Network*: the current values formatted as today. Network fits on one line.
  - *Memory* also has a meter below the value when the host memory total is known: 6 px high and at most 140 px wide,
    announced as `{p} percent of host memory`.
  - *Containers*: the count.
- S7: Given a row on My Images, Observed Images or Runtime Containers, then its vulnerability cell is one shared
  component that shows the same thing for the same values:
  - With active findings, a chip of the highest active severity. Beside it, a second chip with the status when the
    status is not `Findings detected`. Below the chips, the line `{count} active · {n} critical, …` in the order
    critical, high, medium, low and unknown.
  - Without active findings, a status chip only.
  - Then `Checked {UTC time}` or `Never scanned`, the rescan error when there is one, and the `Base images affected`
    chip with its summary when base images have active findings.
  - The rescan icon button on the right.
- S8: Given Docker Instances with exactly one instance whose detail has loaded (as today; without it the table keeps
  its usage columns and no panel shows), then a panel above the table has the instance name as its
  title and the endpoint as its meta. It shows three usage cells, `CPU`, `Memory` and `Network`, each with its current
  value and the history chart of #456. The table hides *CPU*, *Memory* and *Network* and keeps *Latest scan*. The
  summary cards and the *Usage history* section with its three large charts are gone.
- S9: Given Scan History, then the header reads `Scan History` — `Image, runtime container and vulnerability scan runs
  with trigger, target and outcome.`. A panel `Latest 20 runs` follows. Its meta lists the counts above 0 among the
  listed runs in the order succeeded, running, pending, partial, failed, joined by ` · `
  (`17 succeeded · 1 running · 1 partial · 1 failed`). Its columns are:
  - *Type*.
  - *Status*: the indicator.
  - *Trigger*: muted.
  - *Target*.
  - *Started*: muted, in tabular figures.
  - *Error*: the stored message, red for a `Failed` run and muted otherwise.
- S10: Given Scan History while vulnerability scanning is enabled, then the header's action is the primary button
  `Refresh vulnerabilities`, with `Next scheduled vulnerability refresh: {value}` to its left in 13 px muted text,
  under today's conditions. When the operator presses it, the button reads `Refreshing vulnerabilities...` while busy.
  A failure shows as an error alert between the header and the panel, with today's prefix.

## Errors and edge cases

- E1: A list without items shows its empty-state text of today (unchanged) in a panel, with no meta and no table.
- E2: A failed first load shows today's error alert, with today's prefix, in place of the skeleton. On Observed
  Images the alert stays inside *Manual images*, and the registration form stays usable.
- E3: A scan status that is not one of the five run statuses, such as `NotScanned` or `NotSet`, shows its text as
  today in the neutral tone.
- E4: My Images with no running image shows `… · 0 running`. Docker Instances with no containers shows
  `… · 0 containers`. On Scan History, runs whose status is not one of the five are left out of the meta.
- E5: The memory meter has no host total when the current usage is missing or its host memory total is 0. Then the
  cell shows today's value (`n/a` or the bytes alone) and no meter. The share is rounded to a whole percent. A usage
  above the total fills the bar and reads its real percentage.
- E6: The single instance has no stored history. Then the usage cells show their current values without a chart, and
  below them stands today's text `No resource history is currently stored for this Docker instance.`.
- E7: An image without a description shows nothing under its name. A scan without a message, or a run without an
  error, leaves that line or cell empty. A never-scanned Docker instance shows `NotScanned` in the neutral tone and no
  time line.
- E8: An endpoint stays masked in the table and the single-instance panel
  ([0005](../../docs/decisions/0005-urls-are-output-with-user-info-masked.md)).

## Non-functional requirements

- N1: No page has horizontal overflow at 390, 768 and 1280 px. Below 960 px each table row is a card. The form
  fields stack below 960 px, and the button takes the full width below 600 px. Long unbroken values (an image
  reference with a `@sha256:` digest, a long stored error or scan message, a long endpoint) wrap inside their cell or
  card on every page.
- N2: Colors come only from the theme tokens of #451, so the dark theme applies unchanged. No page keeps its own
  color helper (`GetVulnerabilityStatusColor`, MudBlazor `Color` mapping of a status).
- N3: What each page lists, in which order, and how its values are computed stay as they are, and so do the
  persistent component state and the 20-run limit. No new configuration, query or view-model field is needed for a
  value that is shown today.

## Acceptance criteria

- AC1: Each of the five pages shows one `PageHeader` with the stated title and sentence and no eyebrow, and one
  `SectionPanel` per list with the stated title and meta text, in singular and plural, and no description line. While
  loading it shows the table skeleton with the panel title, and an empty list shows its empty-state text in a panel
  (S1, S2, S3, S5, S6, S9, E1, E2, E4).
- AC2: Each table has the stated column heads in the stated order and the stated cell variants: running or not
  running, with or without a runtime warning or hint, with or without update findings, no parent image, no linked
  container, and a missing description, message or error. No value shown today is lost except where this spec says
  so (S2, S3, S5, S6, S9, E7, N3).
- AC3: Every scan status on the five pages is a `ScanStatusIndicator`. `Partial` takes the warning tone, `Succeeded`
  the success tone, and an unknown status the neutral tone (S1, S2, S3, S6, S9, E3).
- AC4: My Images, Observed Images and Runtime Containers render their vulnerability cell with one shared component in
  `Components/Common`, with the content of S7. The pages keep no vulnerability color helper of their own (S7, N2).
- AC5: Base Images shows the chips of S7, the count and source line and any message, and no rescan button (S5).
- AC6: The registration form shows its labels, the three fields and the button in the stated row. Its validation,
  busy state, error alert and navigation behave as before (S3, S4, N1).
- AC7: Docker Instances shows the latest scan in its own column, and the memory meter with its `aria-label` only when
  a host total is known (S6, E5, E8).
- AC8: With exactly one instance, the usage panel shows the three cells with their history charts, or the
  empty-history text, in place of the summary cards and the *Usage history* section, and the table hides the usage
  columns (S8, E6).
- AC9: Scan History shows the stated description and the meta counts in the stated order. The error cell is red only
  for a `Failed` run. The refresh action, its schedule line and its error alert behave as before (S9, S10, E4).
- AC10: No page has horizontal overflow at 390, 768 and 1280 px, also with the long values of N1, and below 960 px
  each row is a card (N1).
- AC11: `docs/areas/list-pages.md` describes the five pages as built. `docs/areas/web-ui.md` points to it from their
  rows of *Pages and routes* and no longer names chips for their scan statuses (N3).

## Out of scope

- The detail pages (9/9) and the header navigation (#454).
- Length limits and the failure handler of the registration form (#343, #344).
- Paging, sorting or filtering of these lists.
- Links from parent images to an image's detail page (*Open questions*).

## Open questions

- Running count on My Images: bare figure or wording? Answered: the wording, as proposed, with a correct singular
  (`1 container`; today `1 containers`).
- Parent images on Base Images as links? Answered: no, plain text as proposed; the view model has no image id for a
  parent reference.
- Count line of the shared cell: the issue says `{count} active · {message}`, but also that the cell is the one #455
  built, which shows the severity breakdown. Answered: the #455 cell as it stands
  ([0082](../../docs/decisions/0082-the-runtime-container-list-names-the-highest-active-severity-and-keeps-a-failed-checks-status-beside-it.md),
  whose *Consequences* leave this to this issue): the breakdown replaces the compact severity chips, a failed check
  keeps its status chip, and the assessment message leaves the two image lists (it stays on their detail pages). The
  plan extends 0082.
- Base Images description: the issue's `Resolved base images …` is wrong, the page lists only shared ones.
  Answered: S5's wording.
- The formats hint under the form, omitted by issue and mockup. Answered: it stays.

## Area documents

- `docs/areas/list-pages.md`: one section per page (header, panels and meta, columns and cell variants, the form,
  the single-instance panel, the meter, the Scan History action), one for the shared vulnerability cell and the
  cards below 960 px; *Scope* and the README index row name all list pages.
- `docs/areas/web-ui.md` (near `AREA_MAX_WORDS`, must not grow): the five rows of *Pages and routes* shortened to a
  link to List pages; the runtime-container line of *Shared display* a pointer to the shared cell; the scan-status
  chip sentence without these pages; `Shared Base Images` renamed `Base Images`.

## Challenge

Devil's Advocate, 5 minor objections, all accepted:

1. Base Images chip hides a failed check, drops the breakdown silently: S5 and AC5 take S7's chips and say the counts
   leave; 0082 covers the page.
2. My Images panel title: S2 names both titles; the skeleton uses the same.
3. Docker Instances detail-null and never-scanned: S8 keeps today's condition; E7 adds the never-scanned instance.
4. `DockerInstancesRenderTests` asserts `dug-chart`: the plan has the Tester assert `dug-history-chart` instead.
5. AC10 on short data: N1 requires long unbroken values to wrap; AC10 and its manual check use them.
