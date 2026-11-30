# Spec: Runtime Containers list with separate update and vulnerability columns

Source: Issue #455
Status: Draft

## Problem

On `/runtime-containers` the last column, *Update State*, stacks the update state chip, the available version, a
*Runtime vulnerabilities* chip, compact severity chips, a count line, the last check with the rescan button and the
base image warning. Two unrelated questions — "is there an update?" and "is it vulnerable?" — share one cell, so rows
are tall and hard to scan. The own-image link is an icon explained only by a tooltip, and the page still has the old
header (eyebrow label, section description) instead of the flat components of #452. The target layout is the mockup
`docs/ui-concept/flat-refresh/preview-runtime-containers.png` (issue #455, *Scope*), refined by the decisions below.

## Scenarios

- S1: Given containers on two Docker instances, when the user opens Runtime Containers, then the page shows the header
  `Runtime Containers` with the description `Active containers with their images, update state, vulnerabilities and
  live resource usage.` and the primary button `Check image updates` on the right, and below it one panel
  `Container inventory` whose meta text reads `{n} containers on {m} Docker instances` (`1 container`, `1 Docker
  instance` in the singular; `m` is the number of distinct Docker instances in the list). The panel has no
  description line, no eyebrow label appears, and the table is flush with the panel.
- S2: The table has the column heads Container, Instance, CPU, Memory, Network, Update and Vulnerabilities, in this
  order; *Update State* no longer exists. Rows, their order and every value are those of today.
- S3: The Container cell shows the container name as a link to `/runtime-containers/{instanceId}/{containerId}`, below
  it the tag (`16`, or `16 (16.3)` when the tag is an alias that resolves to a version). The snapshot time is no
  longer shown in the list (Open questions).
- S4: For a container that runs an own image, the Container cell adds a third line `Own image · {own image name}` as a
  text link to `/observed-images/{id}`; the icon link with its tooltip is gone. Other containers have no third line.
- S5: The Update cell shows the update state as a status chip in its tone (`Update available` orange, `Up to date`
  green, `Manual review required` blue, `Failed` red, `No tag data`, `Not evaluated` and `Unsupported` neutral: *Shared
  display* of [Web UI](../../docs/areas/web-ui.md)) and below it the available version when one is known, whatever
  the state.
- S6: For a container whose image has active findings, the Vulnerabilities cell shows a chip with the highest severity
  present (`Critical`, `High`, `Medium`, `Low`) in that severity's tone, below it `{count} active · {breakdown}`, the
  breakdown listing the counts above 0 in the order critical, high, medium, low, unknown (`3 active · 1 critical, 2
  high`), then `Checked {time}`. The *Runtime vulnerabilities* chip and the compact severity chips are no longer shown.
- S7: For a container whose image has no active findings, the Vulnerabilities cell shows its vulnerability status as a
  chip (`No findings` green, `Failed` red, `Not scanned`, `Not configured`, `Unsupported`, `Unavailable` neutral) and
  below it `Checked {time}`, or `Never scanned` when the image was never checked; no count line.
- S8: When base images of the container's image have active findings, the Vulnerabilities cell adds a warning chip
  `Base images affected` and below it the base image summary (`4 active finding(s) across 1 base image`, as today);
  otherwise neither appears.
- S9: Every row's Vulnerabilities cell has the rescan icon button on its right, top-aligned, announced as `Rescan
  vulnerabilities`; it behaves as today (disabled while it runs, its error message next to it, then the list reloads
  and the refresh signal is sent).
- S10: The CPU, Memory and Network cells show the current value (`n/a` without one) and, below it, a sparkline of up
  to the 12 latest samples: CPU and memory one line each, network one line for received and one for sent. The network
  value reads `12.4 kB/s ↓ / 8.1 kB/s ↑` on one line.
- S11: Clicking `Check image updates` disables the button, which shows a progress indicator and `Checking image
  updates...`; when the scan ends the list reloads and the refresh signal is sent, as today.
- S12: Below 960 px each row is a card with a label in front of each value, the sparklines as wide as the card.

## Errors and edge cases

- E1: A failed update check shows `Update check failed: <reason>` as an error alert between the header and the panel,
  as today; the button is enabled again.
- E2: A failed first load shows `Loading the containers failed: <reason>` in place of the skeleton, as today.
- E3: While the first load runs, the page shows the table skeleton titled `Container inventory`.
- E4: Without containers, a panel shows `No runtime containers have been observed yet.`; no table, no meta text.
- E5: Active findings while the vulnerability status is not `Findings detected` (the last check failed or was
  unavailable, and findings of an earlier check stay active): the severity chip and count line as in S6, followed by
  the status chip in its tone (`Failed` red), so the failed check stays visible. Today the count line carries the
  failure message instead.
- E6: Active findings that all have an unknown severity: the chip reads `Unknown` in the low tone, the line
  `{count} active · {count} unknown`.
- E7: A container with fewer than two resource samples shows no sparkline; without a current value the cell shows
  `n/a`.
- E8: Between 960 px and a panel width of 1100 px the table scrolls horizontally inside the panel; the page itself
  never scrolls horizontally (390, 768 and 1280 px window width).
- E9: Container names, tags, own image names and summaries from Docker, registries and scanners are shown as text.

## Non-functional requirements

- N1: No change to which containers are listed, their order, or how update state, available update, vulnerability
  status, findings and resource values are computed ([Update detection](../../docs/areas/update-detection.md),
  [Vulnerabilities](../../docs/areas/vulnerabilities.md), [Docker instances](../../docs/areas/docker-instances.md)).
- N2: The prerendered list is still reused when the page becomes interactive (persistent component state).
- N3: Timestamps keep the UTC format `yyyy-MM-dd HH:mm UTC` of
  [decision 0058](../../docs/decisions/0058-timestamps-are-shown-in-utc-with-an-explicit-suffix.md); the mockup's
  local format is not taken over.
- N4: Sparklines are 22 px high, at most 96 px wide, a 1.6 px line of constant width without fill, hidden from screen
  readers, colored with the chart tokens (CPU `--dug-chart-cpu`, memory `--dug-chart-memory`, received
  `--dug-chart-net-rx`, sent `--dug-chart-net-tx`), in both themes. Column proportions 1.3 : 0.8 : 0.7 : 0.8 : 1.4 :
  1.05 : 1.5; the rescan button keeps its 44 × 44 px target.
- N5: The page uses the shared components and the tone mapping of #452 (decision 0079); its private chip-color helpers
  are removed.

## Acceptance criteria

- AC1: The page shows one header with title, description and the `Check image updates` action, and a panel
  `Container inventory` with the meta text `{n} container(s) on {m} Docker instance(s)` in singular and plural, without
  eyebrow label or section description (S1).
- AC2: The table heads are Container, Instance, CPU, Memory, Network, Update and Vulnerabilities in this order (S2).
- AC3: The Container cell shows the name linked to the detail route, the tag with the resolved version of an alias in
  parentheses, no snapshot time, and only for an own image `Own image · {name}` as a text link to
  `/observed-images/{id}` (S3, S4, E9).
- AC4: The Update cell shows the update state as a status chip in the tone of the shared mapping and the available
  version when one is known (S5).
- AC5: The Vulnerabilities cell shows, with active findings, the chip of the highest severity (`Unknown` in the low tone
  when only unknown severities are counted), the line `{count} active · {breakdown}` and the status chip when the
  status is not `Findings detected`; without active findings the status chip and no count line (S6, S7, E5, E6).
- AC6: The Vulnerabilities cell shows `Checked {time}` or `Never scanned` and the rescan button announced as `Rescan
  vulnerabilities`, and the `Base images affected` chip with the base image summary only when base images have active
  findings (S8, S9).
- AC7: CPU, Memory and Network show the current value or `n/a`, the network value on one line, and a sparkline in the
  chart tokens only with at least two samples (S10, E7, N4).
- AC8: *Check image updates* and *Rescan* behave as before: disabled with progress while running, the same error
  messages, the reload and the refresh signal; load error, skeleton, empty state and persistent state as before (S9,
  S11, E1–E4, N1, N2).
- AC9: Below 960 px the rows are labelled cards, and the page has no horizontal overflow at 390, 768 and 1280 px (S12,
  E8).
- AC10: `docs/areas/web-ui.md` describes the page's columns as built, and the page has no private chip-color helpers
  (N3, N5).

## Out of scope

- Sorting, filtering or paging of the list.
- Container actions through Portainer on the list (#280: they live on the detail page).
- The header navigation (#454) and the other pages of #450, including the Docker instance detail page's container
  table; the old formatters stay for the pages not yet converted (decision 0079).

## Open questions

- The container cell shows the snapshot time (`RecordedAtUtc`) today; keep it as a fourth line or remove it?
  Answered: removed (the issue's proposal). The detail page shows it (`Observed {time}`) one click away, and
  the time of the last vulnerability check stays in the row.
- The issue's count line example `3 active · 1 critical, 2 high` does not match today's line, which shows
  `{count} active · {assessment message}` (`The vulnerability provider reported 3 finding(s)`, or a failure message).
  Answered: the line shows the severity breakdown of the example (it replaces the removed severity chips, as the issue
  says); a failed last check is kept visible by its status chip (E5).
- Which chip shows when findings are active but the status is not `Findings detected`? Answered: E5.

## Area documents

- `docs/areas/web-ui.md`, *Pages and routes*: the Runtime Containers row names the seven columns and what each shows
  (container with tag, alias version and own-image link; instance; CPU, memory and network with trends of up to the 12
  latest samples; update state and available version; vulnerabilities with highest severity or status, count line,
  last check, rescan and base image warning), and the header's meta text. *Shared display* gains that a list's
  vulnerability chip shows the highest active severity (`Unknown` in the low tone) and the count line's breakdown
  order.
