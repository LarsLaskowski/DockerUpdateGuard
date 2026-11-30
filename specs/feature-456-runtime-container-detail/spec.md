# Spec: Runtime Container detail with a details column

Source: Issue #456 (part of #450; builds on #451 tokens and #452 shared components)
Status: Draft

## Problem

The Runtime Container detail page opens with a generic title, spreads the container's facts over up to seven summary
cards of equal weight and pushes candidates and findings below three 280 px charts (issue #456, *Problem*; mockup
`docs/ui-concept/flat-refresh/preview-runtime-container-detail.png`). What the page shows and how its values are
computed stays as today ([Web UI](../../docs/areas/web-ui.md)). Facts checked against the code that differ from the
issue:

- The page has **no vulnerability rescan** today; the per-image rescan exists on Observed Images, My Images and Runtime
  Containers only. The *Rescan* in the *Details* column is new on this page (S5).
- The *Container actions* section of #280 has landed; it keeps its texts and behavior and takes the panel style (S7).
- A route with an unknown identifier already shows a not-found note with a link back
  ([decision 0059](../../docs/decisions/0059-a-detail-page-shows-a-missing-record-or-a-failed-load-inline.md)); #40 is
  closed. That behavior stays.
- The stored preference is shown today as a full image reference with its save time; candidate rows today read
  `Saved` instead of `Select` on the stored preference, and the candidates panel shows the chip `Updating may resolve
  up to {n} of {m} active findings`. These stay (S6).

## Scenarios

- S1: Given a known container, when the operator opens its page, then the header shows the breadcrumb
  `Runtime Containers / {container name}` (the first part a link to `/runtime-containers`), the container name as the
  page title, beside it the runtime status as a status chip and the update state as a status chip in its tone with
  ` · {available version}` when an available version is known (`Update available · v3.2.0`), and under it the line
  `{instance name} · observed {date and time}` whose instance name links to `/docker-instances/{instanceId}`. The
  browser tab still reads `Runtime Container Detail`.
- S2: Given a wide window, then the page shows a main column and, to its right, a *Details* panel; given a window too
  narrow for both, the *Details* panel comes directly after the header, before every other panel.
- S3: The *Details* panel lists, each with a muted label, a semibold value and optional muted lines, separated by
  hairlines, in this order:
  - *Runtime image*: the image reference (breaks anywhere); for an alias tag `{tag} · {resolved version}`; the short
    digest `@sha256:…` in a monospace font with the full digest as tooltip (`title`).
  - *Compose project and service*: `{project, else stack, else Standalone} · {service, else No service label}`, only
    when project, stack or service is known.
  - *Observed own image*: the linked own image as a link to `/observed-images/{id}`, else `No linked own image`.
  - *Update assessment*: the update state, ` · {available version}` when known, and the update message below it when
    there is one.
  - *Base runtime*: only with a base runtime alert — chip `Runtime warning` (warning tone) for a container linked to
    an own image, else `Runtime hint` (info tone), the summary, and the details when present.
  - *Vulnerabilities*: everything the vulnerability assessment shows today (remediation hint, status chip, compact
    severity chips, the details toggle with full severity chips and the `+n since last scan` / `−n fixed since last
    scan` chips, `{source} · {n} active`, `Checked {date and time}` when checked) and, at the right, a secondary
    button `Rescan` (S5).
  - *Base image vulnerabilities*: only when base images have active findings — chip `Findings detected` (warning
    tone) and the summary.
- S4: The *Resource usage* panel (meta text `Current value and the last 24 hours`) shows three cells `CPU`, `Memory`
  and `Network`, each with the current value in the formats of today (`n/a` without a current sample; network
  `{rx} ↓ / {tx} ↑`) and, when samples exist, a 72 px chart without axes of the stored samples of the last 24 hours
  (at most 48), oldest left: CPU and memory a line over an area fill, network two lines (received, sent) on one scale.
  Each chart is announced as an image named `CPU history, last 24 hours`, `Memory history, last 24 hours` or `Network
  history, last 24 hours`. Under each chart one muted line gives the range of the period: `Min {cpu} · max {cpu}`,
  `Min {memory} · max {memory}` (memory used, without the limit), `Max {rx} ↓ / {tx} ↑`.
- S5: When the operator presses *Rescan* in the *Details* panel, the vulnerability refresh of the container's current
  image version runs as the per-image rescan does on the list pages; the button is disabled while it runs, is announced
  as `Rescan vulnerabilities`, and afterwards the page reloads the container so the *Vulnerabilities* entry and the
  *Vulnerability findings* panel show the new result.
- S6: The *Available tag candidates* panel shows under its title the muted line `Manual tag preference: none.` or
  `Manual tag preference: {stored image reference}, saved {date and time}.`, followed by `Selecting a tag stores a
  preference; it does not change or redeploy the container.`; with a stored preference a secondary button `Clear
  selection` stands at the right of the panel header. Below, when update findings are active and fixable findings
  exist, the info chip `Updating may resolve up to {n} of {m} active findings`. The table has `Tag` (semibold, its
  resolved version below for an alias; a chip `Recommended` in the success tone on each candidate the update assessment
  recommends; a chip `Selected` in the info tone on the stored preference), `Digest` (short, monospace, muted, full
  digest as tooltip; `No digest` without one), `Reason`, `Published` (date, muted; `—` when unknown) and `Action` (a
  secondary button `Select`, `Saved` on the stored preference). *Select* and *Clear selection* store or remove the
  preference as today: all these buttons are disabled while one saves, the page reloads afterwards, and a failure shows
  `Saving the tag selection failed: {reason}` or `Clearing the tag selection failed: {reason}` on the page. The
  separate *Manual tag preference* section is gone.
- S7: The main column holds, in this order and as flat panels without the descriptions under their titles (the
  *Container actions* texts excepted): *Container actions* (only when shown today, with its description as a muted
  line, its note, buttons, outcome and action history unchanged), *Resource usage*, *Available tag candidates*,
  *Update findings* (`Type`, `Summary`, `Recommended`, `Tag candidates`, content unchanged), *Vulnerability findings*
  (meta text `{n} active · checked {date and time}`; the findings table with its filter and resolved-findings toggle,
  flush in the panel), *Base image chain* (`Depth`, `Base image`, `Source`, `Vulnerabilities` with the status as a
  status chip in its tone, the severity chips and `{n} active · {source}`), *Scan history* (`Status` as the scan status
  indicator, `Trigger`, `Started`, `Error`; the scans of the 20 most recent snapshots). Every table uses the shared
  table style.
- S8: While the container loads, the page shows a header skeleton and panel skeletons in the two-column shape.

## Errors and edge cases

- E1: A route whose container is unknown shows, as today, the note `This container is not known on this Docker
  instance.` with the link `Back to Runtime Containers`; a failed load shows the alert `Loading the container failed:
  {reason}`. In both the header shows the breadcrumb link `Runtime Containers` and the title `Runtime Container
  Detail` (decision 0059: the page keeps its header), no chips and no description line, and no columns.
- E2: Without resource samples a usage cell shows its current value (or `n/a`), no chart and no range line; the panel
  shows below the cells `No resource history is currently stored for this container.`
- E3: With one sample, or with samples that are all equal (all zero included), the chart draws a flat line at that
  value and the range line shows the same value for min and max.
- E4: Without an available version the update chip and the *Update assessment* value show the state alone, with no
  ` · `. An update state with no tone of its own (`Not evaluated`, `Unsupported`) and a runtime status other than
  `Running`, `Paused` or `Restarting` (`Exited`) show neutral chips.
- E5: A never checked image shows `{n} active` alone as the *Vulnerability findings* meta text and no `Checked` line in
  the *Vulnerabilities* entry; *Rescan* is still offered.
- E6: A failed rescan shows `Vulnerability rescan failed: {reason}` below the *Vulnerabilities* entry, is logged as
  user action `VulnerabilityRescan`, and leaves the page usable; the rescan can be started again.
- E7: Leaving the route while a rescan, a save or a clear runs drops its result for the new route (decision 0060); a
  rescan error of an earlier route is not shown on the new one.
- E8: A stored preference whose tag is not among the shown candidates still appears in the panel's muted line, and no
  row carries `Selected`.
- E9: No candidates: the panel keeps its muted line and shows `No tag candidates are currently stored for this
  container.`; no update findings, no base image chain: today's empty-state texts.
- E10: Long references, names or messages wrap inside their column.

## Non-functional requirements

- N1: No horizontal page overflow at window widths of 390, 768 and 1280 px; below 960 px the tables show as cards and
  the three usage cells stack.
- N2: The persistent component state of the page, the number of samples (48), snapshots (20) and action runs (20)
  shown, and the actions' error prefixes and logged actions stay as they are; the rescan adds no new prefix or logged
  action.
- N3: The chart is a shared component that another page can reuse (Docker Instances in 8/9); its stroke stays 1.5 px
  wide whatever the chart's width, and it takes its colors from the chart tokens `--dug-chart-cpu`/`-fill`,
  `--dug-chart-memory`/`-fill`, `--dug-chart-net-rx`, `--dug-chart-net-tx` in both themes.
- N4: The page has no color helpers of its own for statuses any more: every status chip and indicator on it takes its
  tone from the shared mapping (Web UI, *Shared display*).

## Acceptance criteria

- AC1: For a known container the header shows the breadcrumb with its link to `/runtime-containers`, the container
  name as the title, the runtime status chip and the update chip (with ` · {version}` only when an available version is
  known), and the line `{instance name} · observed {date and time}` with the instance link; the tab title stays
  `Runtime Container Detail` (S1, E4).
- AC2: An unknown container and a failed load keep today's note or alert under a header with the breadcrumb link and
  the title `Runtime Container Detail`, without chips, description line or columns (E1).
- AC3: The *Details* panel shows its seven entries in the order of S3 with today's contents; *Compose project and
  service*, *Base runtime* and *Base image vulnerabilities* appear only under today's conditions, *Base runtime* with
  the chip and tone that depend on a linked own image (S3).
- AC4: The *Rescan* button of the *Vulnerabilities* entry runs the vulnerability refresh of the container's current
  image version, is disabled while it runs, is announced as `Rescan vulnerabilities`, reloads the page's container
  afterwards, and on failure shows `Vulnerability rescan failed: {reason}` and logs `VulnerabilityRescan` (S5, E5, E6,
  E7).
- AC5: *Resource usage* shows the three cells with today's current values, and per cell with samples a chart announced
  as `{CPU|Memory|Network} history, last 24 hours` of at most 48 samples oldest first plus its range line; without
  samples no chart, no range line and the empty-state text (S4, E2, E3).
- AC6: The shared chart component draws one line over an area fill, or two lines on one scale, 72 px high, without
  axes, with `role="img"` and the given label; one value or equal values give a flat line (S4, E3, N3).
- AC7: The *Available tag candidates* panel shows what S6 lists, `Clear selection` only with a stored preference,
  `Recommended` on every recommended candidate and `Selected` on the stored preference; its buttons save, reload and
  report failures as today; no *Manual tag preference* section remains (S6, E8, E9).
- AC8: The main column shows its panels in the order of S7, *Container actions* only when shown today and with its
  texts unchanged; no panel has a description line other than those S6 and S7 name; *Vulnerability findings* has the
  meta text `{n} active · checked {date and time}` (`{n} active` when never checked); *Scan history* shows the status
  as the scan status indicator (S7, E5, E9).
- AC9: In the page's markup the *Details* panel precedes the main column's panels, and in a narrow window it is shown
  directly after the header (S2).
- AC10: No horizontal overflow at 390, 768 and 1280 px, tables as cards and stacked usage cells below 960 px, and the
  loading state shows header and panel skeletons in the two-column shape — checked by hand on a build (S8, N1, E10).
- AC11: The page's status chips take their tones from the shared mapping and the page defines no status color helper;
  persistent state, shown counts, error prefixes and logged actions are unchanged (N2, N4).
- AC12: `docs/areas/web-ui.md` describes the page as built (*Area documents*) (N2).

## Out of scope

- Container actions beyond today's (#280 follow-ups) and a change of what a manual tag selection means (#291); if #291
  lands first, the preference sentence follows the behavior then in force.
- The other detail pages (9/9) and the Docker Instances charts (8/9), which reuse the chart later.
- Links on base images of the chain (drawn in the mockup, absent today); an HTTP 404 for an unknown container.

## Open questions

- Axes of the histories. Answered: the charts have no axes, as drawn; each gets one muted range line under it (the
  issue's proposal), in the formats of the current values (S4).
- Can the page tell the recommended candidate? Answered: yes. Every candidate carries the recommendation the update
  evaluation stored with it (the candidate whose tag is the evaluation's recommended tag), and the page marks it today
  by chip color; the available update version is derived from that same candidate. It gets a `Recommended` chip in the
  success tone (S6).
- Should the instance name in the description line link to the instance's page? Answered: yes, to
  `/docker-instances/{instanceId}` (S1), as the issue proposes.
- Is the rescan new on this page? Answered: yes (see *Problem*); the issue's *Scope* §3 asks for it, and it reuses the
  per-image rescan's behavior, error text and log entry (S5).

## Area documents

- `docs/areas/web-ui.md`: the *Pages and routes* row of the Runtime Container detail (header, *Details* column and its
  entries, the main column's panels in order, the chart without axes and its range line); the actions table (*Rescan
  (per image)* also on Runtime Container detail); *Container actions section* (first panel of the main column instead
  of "directly after the container summary"); *Shared display* (the shared resource chart). The document holds 4977
  words of its 5000-word limit, so the plan decides a split (for example the detail pages into their own area
  document) before it grows.
