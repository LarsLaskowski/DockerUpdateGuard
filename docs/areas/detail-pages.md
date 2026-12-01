# Detail pages

## Scope

The layout and contents of the detail pages, so far the Runtime Container detail: its header, the details column, the
panels of the main column in order and the resource history charts. Operators rely on it to find a container's state
at a glance.

## Behavior

### Runtime Container detail header

- The header shows the breadcrumb `Runtime Containers / {container name}`, the first part linking to
  `/runtime-containers`, and the container name as the page title. Beside the title stand two status chips: the
  runtime status and the update state, the latter as `{state} · {available version}` when an available version is
  known and as the state alone otherwise. Both take their tone from the shared mapping
  ([Web UI](web-ui.md#shared-display)), so a status without a tone, such as `Exited` or `Not evaluated`, is neutral.
- Under the title, the line `{instance name} · observed {date and time}` links the instance name to its page.
  The browser tab reads `Runtime Container Detail`.
- A page whose container is unknown or whose load failed shows the title `Runtime Container Detail` and the
  breadcrumb link `Runtime Containers` only, with the not-found note of [Web UI](web-ui.md#general) or the load alert of [Web UI](web-ui.md#limits-and-errors), no chips,
  no description line and no columns. While loading, the page shows a skeleton of the header and of both columns.

### Layout

- Below 960 px the page is one column, the *Details* panel directly after the header and before every other panel.
  From 960 px the main column stands left and the *Details* panel right, 320 px wide and top-aligned, 24 px apart; the
  main column is at least 560 px wide. In the markup the *Details* panel always precedes the main column. Both columns
  may shrink below their content, so wide values wrap instead of overflowing the page.
- Below 960 px the tables show as cards and the three usage cells stack.

### Details panel

The panel lists these entries in order, each with a muted label, a semibold value and muted lines, separated by
hairlines:

1. *Runtime image*: the image reference; for an alias tag `{tag} · {resolved version}`; the short digest
   `@sha256:…` in a monospace font, with the full digest as its tooltip.
2. *Compose project and service*, only when the project, stack or service is known:
   `{project, else stack, else Standalone} · {service, else No service label}`.
3. *Observed own image*: a link to the own image, else `No linked own image`.
4. *Update assessment*: the update state like the header chip, and the update message when there is one.
5. *Base runtime*, only with a base runtime alert: the chip `Runtime warning` (warning tone) for a container linked to
   an own image, else `Runtime hint` (info tone), then the summary and the details when present.
6. *Vulnerabilities*: the vulnerability assessment as [Vulnerabilities](vulnerabilities.md) defines it, with one
   `Checked {date and time}` line when the image was checked and none otherwise, and the text button `Rescan`,
   announced as `Rescan vulnerabilities`. A rescan refreshes the container's current image version and reloads the page;
   a failure shows `Vulnerability rescan failed: {reason}` under the assessment.
7. *Base image vulnerabilities*, only when base images have active findings: the chip `Findings detected` in the
   warning tone and the summary.

### Main column

The panels follow in this order, without description lines except where stated:

1. *Container actions*, only when [Web UI](web-ui.md#container-actions-section) shows it, with its description as a
   muted line.
2. *Resource usage*, meta text `Current value and the last 24 hours`: three cells `CPU`, `Memory` and `Network`, each
   with the current value (`n/a` without a current sample) in 24 px type and, with samples, a chart. Without samples
   the cells show no chart and the panel says `No resource history is currently stored for this container.`
3. *Available tag candidates*: a muted line `Manual tag preference: none.` or `Manual tag preference: {image}, saved
   {date and time}.` followed by `Selecting a tag stores a preference; it does not change or redeploy the container.`;
   `Clear selection` in the panel header with a stored preference; the info chip `Updating may resolve up to {n} of
   {m} active findings` when updating can fix findings; the table `Tag`, `Digest`, `Reason`, `Published` (`—` when
   unknown) and `Action`. A candidate the update assessment recommends carries the chip `Recommended` (success
   tone), the stored preference the chip `Selected` (info tone) and the button `Saved` instead of `Select`.
4. *Update findings*.
5. *Vulnerability findings*, meta text `{n} active · checked {date and time}`, or `{n} active` when never checked, with
   the findings table flush in the panel.
6. *Base image chain* with `Depth`, `Base image`, `Source` and `Vulnerabilities` (status chip, severity chips and
   `{n} active · {source}`).
7. *Scan history*, the scans of the 20 most recent snapshots, the status as the scan status indicator.

Without candidates, update findings or base image chain the panel says `No tag candidates are currently stored for this container.`, `No update findings are currently stored for this container.` or `No base image chain is currently stored for this runtime image.`

### Resource history charts

- A chart shows the stored samples of the last 24 hours, at most 48, oldest at the left, 72 px high and without axes.
  CPU and memory draw a line over an area fill, network two lines (received, sent) on one scale. Each chart is
  announced as an image named `CPU history, last 24 hours`, `Memory history, last 24 hours` or `Network history, last
  24 hours`.
- One sample, or samples that are all equal, draw a flat line at mid-height; the same holds for the sparklines of the
  Runtime Containers list, whose series keep their own scales. The stroke is 1.5 px wide whatever the chart's width, and
  the colors come from the chart tokens of both themes.
- Under each chart one muted line gives the range of the period: `Min {cpu} · max {cpu}`, `Min {memory} · max {memory}`
  (memory used, without the limit) and `Max {received} ↓ / {sent} ↑`.

## Limits and errors

- Saving or clearing a tag preference and the container actions report failures as [Web UI](web-ui.md) states; a
  result or error of an earlier route is not shown on a new one.
- The page shows the 20 most recent scan snapshots and the 20 most recent action runs, and at most 48 samples per chart.

## Related decisions

- [`decisions/0083-resource-histories-are-drawn-as-svg-sparklines-from-one-shared-path-builder.md`](../decisions/0083-resource-histories-are-drawn-as-svg-sparklines-from-one-shared-path-builder.md)
  — the charts and the list's sparklines share one path builder.
- [`decisions/0059-a-detail-page-shows-a-missing-record-or-a-failed-load-inline.md`](../decisions/0059-a-detail-page-shows-a-missing-record-or-a-failed-load-inline.md)
  — a missing record or a failed load shows inline under the page header.

## Not here

- Routes, the actions table, shared display and error behavior in [Web UI](web-ui.md).
- How update states, tag candidates, vulnerability values and resource values are computed in
  [Update detection](update-detection.md), [Vulnerabilities](vulnerabilities.md) and
  [Docker instances](docker-instances.md).
- The other detail pages, which join this area when they are converted.
