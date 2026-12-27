# Detail pages

## Scope

The layout and contents of the four detail pages: Runtime Container, My Image, Observed Image and Docker Instance
detail, with the error and not-found pages that share their panel pattern. For the Runtime Container detail it covers
the header, the details column, the panels of the main column in order and the resource history charts. Operators rely
on it to find the state of a container, an image or an instance at a glance.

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
  main column takes the width beside it and has no minimum. In the markup the *Details* panel always precedes the main
  column. Both columns may shrink below their content, so wide values wrap instead of overflowing the page.
  The info chip `Updating may resolve up to {n} of {m} active findings` wraps when its panel is narrower than the
  sentence; every other status chip stays on one line.
  Run, action and assessment messages break anywhere, so a long one grows its row or card, never the table or the page.
  From 1200 px the time column of *Scan history* and *Check history* keeps its time on one line beside a long message.
  The action history of *Container actions* stays inside its panel from 961 px too; a long requester name breaks
  inside its cell. The dates of all date columns
  (*Requested*, *Completed*, *Published*, *Recorded* and the observation time of *Running containers*) break only at a
  space, never at a hyphen.
- Above 960 px image references, tags and container names in *Base image chain*, *Running containers*, *Update
  findings*, *Available tag candidates* and the containers table of the Docker Instance detail break anywhere inside
  their cell. The tag chips of *Update findings* wrap onto further lines, each candidate's chip and resolved version
  in one group. So these tables stay inside their panel while heads, chips and dates stay whole; a tag chip longer than
  about 19 characters at a 961 px window (about 41 from 1200 px) or a long unbroken instance name still makes its table
  scroll. From 961 px to below 1200 px every table of the main column has 6 px horizontal cell padding, the outer 20 px
  stay.
- Up to 960 px the tables show as cards; above 960 px every table shows as a table with its head. In the cards of
  *Base image chain* the chips of *Vulnerabilities* wrap inside the card; a chip row too wide to stand beside the
  label starts below it.
- The three usage cells (`CPU`, `Memory`, `Network`) stand in one row with vertical hairlines from 960 px when the
  three have 660 px together, otherwise they stack with a horizontal hairline between the rows; on the Runtime Container
  detail that is up to a window width of about 1110 px
  ([decision 0089](../decisions/0089-the-usage-cells-stand-in-one-row-only-when-the-wide-layout-gives-them-room-for-all-three.md)).

### Details panel

The panel lists these entries in order, each with a muted label, a semibold value and muted lines, separated by
hairlines:

1. *Runtime image*: the image reference; for an alias tag `{tag} · {resolved version}`; the short digest
   `@sha256:…` in a monospace font, with the full digest as its tooltip.
2. *Compose project and service*, only when the project, stack or service is known:
   `{project, else stack, else Standalone} · {service, else No service label}`.
3. *Observed own image*: a link to the own image, named `linked image` when the image has no name, else `No linked own image`.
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
3. *Available tag candidates*: in the panel header `Pin current tag` when the running digest is known and not exactly
   this tag and digest are pinned for the current repository, then `Clear pin` with a stored pin, also one of another
   repository. A muted line `Pinned target: none.` or `Pinned target: {image}, pinned {date and time}.` followed by
   `Pinning a tag takes effect with the next runtime scan; it does not change or redeploy the container.`; with a pin a
   chip with its [state](update-detection.md#pinned-tag): `Pin applies` (info tone), `Pinned tag moved` or `Pinned tag
   missing` (warning tone), `Pin does not apply` or `Pin not checked yet` (neutral); for a pin of another repository
   the muted line `Pin for {registry/repository} does not apply to the current image`; the info chip `Updating may
   resolve up to {n} of {m} active findings` when updating can fix findings; the table `Tag`, `Digest`, `Reason`,
   `Published` (`—` when unknown) and `Action`. Candidates older than the running image are hidden, except the
   recommended one when the latest scan evaluated with a pin or it has the tag of the pin for the current repository. A
   recommended candidate carries the chip `Recommended` (success tone). The candidate with the tag of the pin for the
   current repository and its digest (the tag alone for a pin without a digest) carries the chip `Pinned` (info tone)
   and the button `Pinned`; every other candidate has `Pin`.
4. *Update findings*: the table of item 2 of the image detail pages, without the info chip; without findings `No update findings are currently stored for this container.`
5. *Vulnerability findings*, meta text `{n} active · checked {date and time}`, or `{n} active` when never checked, with
   the findings table flush in the panel.
6. *Base image chain* with `Depth`, `Base image`, `Source` and `Vulnerabilities` (status chip, severity chips and
   `{n} active · {source}`).
7. *Check history*, the 20 most recent snapshots of the container on its Docker instance, newest first, with `Recorded`,
   `Update status` (status chip of the snapshot's own update assessment), `Trigger` (name of the trigger source of the
   snapshot's scan run, `—` without a stored run) and `Message` (the snapshot's update assessment message). Status and
   error message of the scan run are not shown, since a run covers every container of the instance.

Without candidates, update findings or base image chain the panel says `No tag candidates are currently stored for this container.` (followed by `Clear the pin to see newer tags after the next runtime scan.` while the pin belongs to the current repository), `No update findings are currently stored for this container.` or `No base image chain is currently stored for this runtime image.`

### Image detail pages

My Image detail (`/my-images/{id}`, tab `My Image Details`) and Observed Image detail (`/observed-images/{id}`, tab
`Observed Image Detail`) are one shared view of the same image data, laid out as the Runtime Container detail
(*Layout* above); the differences are listed under *Differences between the image pages*.

- **Header.** The breadcrumb `My Images / {image name}` or `Observed Images / {image name}`, the first part linking to
  the list; the image name as the title; beside it the status chip of
  [List pages](list-pages.md#status-column) and the vulnerability chips of the
  [vulnerability cell](list-pages.md#vulnerability-cell). The header's actions hold the state buttons of that column,
  with the same confirmation and snackbar. Under the title the line `{image reference} · {scan status
  indicator}` follows with the start time of the latest scan (`yyyy-MM-dd HH:mm UTC`) when there is one: a never scanned
  image shows `NotScanned` without a time, a running scan its start time. There is no eyebrow, generic title, section
  description or summary card.
- **State actions.** While one runs, the state buttons are disabled. After a delete the page opens the list of the
  image's source (`/my-images` for an own image, `/observed-images` for a manual one), whichever address it was opened
  under; otherwise it reloads. A failure shows `<Disabling|Enabling|Deleting|Restoring> the image failed: <fixed
  reason>` in an error alert below the header. A failed reload keeps that message; after a successful action it shows
  `Loading the image failed: <fixed reason>`, on both pages. An outcome that arrives for an earlier route neither
  navigates nor shows an error.
- **Details panel**, entries in order, an entry without a value left out:
  1. *Image*: the reference without digest and, as a muted line, the description when there is one.
  2. *Latest scan*: the scan status indicator, then muted lines with the start time and the stored scan message, each
     only when set. When a line of the scan message reports a timeout of the
     [image configuration lookup](registries.md#limits-and-errors), one further muted line follows directly below it:
     `Increase DockerUpdateGuard:DockerHub:RequestTimeoutSeconds (applies after a restart) or check the connection to
     the registry and its token service.` No other message gets it: a tag lookup timeout in the same scan message shows
     none of its own.
  3. *Base runtime*, only with a base runtime alert: the chip `Runtime warning` (warning tone) for an own image, else
     `Runtime hint` (info tone) on both pages, then the summary and the details when present.
  4. *Vulnerabilities*: the assessment as on the Runtime Container detail with one `Checked {date and time}` line
     when the image was checked, and the text button `Rescan`, announced as `Rescan vulnerabilities`. A rescan
     refreshes the image's current version and reloads the page; a failure shows `Vulnerability rescan failed:
     {reason}` under the assessment, and the outcome of an earlier route is not shown on a new one.
  5. *Base image vulnerabilities*, only when base images have active findings: the chip `Findings detected` (warning
     tone) and the summary.
- **Main column** panels, in this order, without description lines:
  1. *Running containers*: `Container` (a link to the container, the observation time muted below), `Instance`,
     `Status` (a status chip) and `Image`; without containers `This image is currently not linked to a running
     container.`, on Observed Image detail `This own image is currently not linked to a running container.`
  2. *Update findings*: the info chip `Updating may resolve up to {n} of {m} active findings` when active update
     findings exist and findings are fixable, then `Type`, `Summary`, `Recommended` and `Tag candidates` (each candidate a chip without tooltip, its reason being
     the finding's summary on these pages, which have no pins; a pinned container's finding has candidates with reasons
     of their own, shown under *Available tag candidates*); without
     findings `No update findings are currently stored.`
  3. *Vulnerability findings*, meta text `{n} active · checked {date and time}` (`{n} active` when never checked),
     the findings table flush in the panel.
  4. *Base image chain* with `Depth`, `Base image`, `Source` and `Vulnerabilities`; without a chain `No base image
     chain is currently stored for this image.`, on Observed Image detail `… for this observed image.`
  5. *Scan history*: `Status` (scan status indicator), `Trigger`, `Started` and `Error` of the 20 most recent scan runs
     of the image, newest first.

#### Differences between the image pages

| | My Image detail | Observed Image detail |
| --- | --- | --- |
| Breadcrumb | `My Images` | `Observed Images` |
| Source chip before the status chip | none | neutral `Own image from Docker account` or `Manual image` |
| *Running containers* | always | own images only |
| *Vulnerability findings* | only with findings | always |
| *Scan history* | only with scan runs | never |

### Docker Instance detail

`/docker-instances/{id}` (tab `Docker Instance Detail`) shows the breadcrumb `Docker Instances / {instance name}`, the
name as the title, no chips, and the line `{endpoint} · {connection kind}` with the endpoint masked as
[Web UI](web-ui.md#secrets) states. The panel *Resource usage* follows, with the meta text `Current value and the last 24
hours` and the three cells of the Runtime Container detail (`CPU`, `Memory`, `Network`: the instance's current value,
`n/a` without a current sample, and with samples its chart); without samples the cells show no chart and the panel says
`No resource history is currently stored for this Docker instance.` Then the panel `Containers` follows, with the meta text `{n} containers` (`1
container`, `0 containers`) and the table `Container`, `CPU`, `Memory` and `Network`. The container cell is that of
the Runtime Containers list: the link to the container, the tag as `{tag} ({resolved version})` when an alias
resolves, and `Own image · {name}` linking to the image when one is linked (`Own image · linked image` when the image has no name). Without containers the panel says `No
containers are currently observed on this Docker instance.` There is no *Details* column.

### Missing record, failed load and loading

On the four detail pages, an unknown identifier or a failed load shows the page's generic title (`Runtime Container
Detail`, `My Image Details`, `Observed Image Detail` or `Docker Instance Detail`) with the breadcrumb link to its list
alone, no chips, no description line and no columns, then the not-found note with its link back or the load alert
([Web UI](web-ui.md#limits-and-errors)). While loading the page shows a skeleton of the header and of both columns, or
of the header and one panel on Docker Instance detail.

### Error and not-found pages

`/error` and `/not-found` show one panel, centered, at most 560 px wide and 96 px below the header, with the title in
the display font at 28 px (`Unexpected error`, `Page not found`) and the text muted below it (`The current request
could not be completed.`, `The requested page could not be found.`). The not-found page adds the secondary button
`Back to dashboard` to `/`, 16 px below the text. Neither page shows an icon, eyebrow or colored background.

### Vulnerability findings table

- The table above the *Base image chain* of both detail pages has a filter field (`Filter by advisory, package, or
  title`), the switch `Show resolved` only when the findings include a resolved one and the switch
  `Fix available` only when they include an active one with a fixed version; each switch is at least 44 px high in
  its hit area. It lists the active
  findings, without a match it says `No vulnerability findings match the current filter.`
- Above 25 matching findings it pages with the pager of [List pages](list-pages.md#paging). A change of the filter
  text, of a switch or of the rows per page shows the first page, and so does any reload of the detail page's data (a
  rescan, a pin change or a container action); a re-render that leaves the findings as they are keeps the shown
  page.
- Above 960 px the table has a fixed layout and the width of its panel, so it never scrolls horizontally; text
  without another break opportunity breaks anywhere. From 1200 px *Severity* is 104 px wide, *Fixed version* 15 %,
  *First seen* 128 px and *Status* 122 px; below 1200 px they are 84 px, 11.5 %, 108 px and 112 px, and the horizontal
  cell padding shrinks to 6 px (the table's outer 20 px stay). *Advisory* and *Package* share the rest and are narrower
  at 1200 px than at 1199 px. From 961 px no head word, chip or date breaks.

### Resource history charts

- A chart shows the stored samples of the last 24 hours, at most 48, oldest at the left, 72 px high and without axes.
  CPU and memory draw a line over an area fill, network two lines (received, sent) on one scale. Each chart is
  announced as an image named `CPU history, last 24 hours`, `Memory history, last 24 hours` or `Network history, last
  24 hours`.
- A series whose samples are all zero draws its line on the bottom line, where a series with a range draws its smallest
  value. One sample, or samples that are all equal and not zero, draw a flat line at mid-height; the same holds for the
  sparklines of the Runtime Containers list, whose series keep their own scales. The stroke is 1.5 px wide whatever the chart's width, and
  the colors come from the chart tokens of both themes. The sent line of the network chart and of the list's network
  sparklines is dashed, so the two lines differ by more than their color.
- Under each chart one muted line gives the range of the period: `Min {cpu} · max {cpu}`, `Min {memory} · max {memory}`
  (memory used, without the limit) and `Max {received} ↓ / {sent} ↑`. Under the range line of a network chart a legend
  reads `↓ received` and `↑ sent`, each with a solid and a dashed swatch in the color of its line; the CPU and memory
  charts have none.

## Limits and errors

- Saving or clearing a pin and the container actions report failures as [Web UI](web-ui.md) states; a
  result or error of an earlier route is not shown on a new one.
- The page shows the 20 most recent scan snapshots and the 20 most recent action runs, and at most 48 samples per chart.

## Related decisions

- [`decisions/0083-resource-histories-are-drawn-as-svg-sparklines-from-one-shared-path-builder.md`](../decisions/0083-resource-histories-are-drawn-as-svg-sparklines-from-one-shared-path-builder.md)
  — the charts and the list's sparklines share one path builder.
- [`decisions/0059-a-detail-page-shows-a-missing-record-or-a-failed-load-inline.md`](../decisions/0059-a-detail-page-shows-a-missing-record-or-a-failed-load-inline.md)
  — a missing record or a failed load shows inline under the page header.
- [`decisions/0085-the-two-image-detail-pages-render-one-shared-view-and-keep-their-own-routes.md`](../decisions/0085-the-two-image-detail-pages-render-one-shared-view-and-keep-their-own-routes.md)
  — the two image pages render one shared view and keep their own routes.
- [`decisions/0089-the-usage-cells-stand-in-one-row-only-when-the-wide-layout-gives-them-room-for-all-three.md`](../decisions/0089-the-usage-cells-stand-in-one-row-only-when-the-wide-layout-gives-them-room-for-all-three.md)
  — the usage cells stand in one row only when the wide layout gives them room for all three.
- [`decisions/0092-tag-candidate-chips-carry-no-tooltip-because-their-reason-is-the-findings-summary.md`](../decisions/0092-tag-candidate-chips-carry-no-tooltip-because-their-reason-is-the-findings-summary.md)
  — a candidate chip carries no tooltip, its reason being the finding's summary (amended by 0114).
- [`decisions/0114-a-pinned-findings-other-candidates-show-their-reason-only-in-the-available-tag-candidates-panel.md`](../decisions/0114-a-pinned-findings-other-candidates-show-their-reason-only-in-the-available-tag-candidates-panel.md)
  — a pinned finding's candidates can have their own reason, shown only in the *Available tag candidates* panel.
- [`decisions/0099-the-vulnerability-findings-table-pages-with-the-vulnerabilities-pages-pager.md`](../decisions/0099-the-vulnerability-findings-table-pages-with-the-vulnerabilities-pages-pager.md)
  — the findings table pages with the same pager as the Vulnerabilities page.
- [`decisions/0106-the-vulnerability-findings-table-sizes-its-fixed-values-in-pixels.md`](../decisions/0106-the-vulnerability-findings-table-sizes-its-fixed-values-in-pixels.md)
  — the findings table has a fixed layout with pixel widths for its fixed values.
- [`decisions/0107-the-detail-pages-reference-tables-keep-the-auto-layout-and-break-only-their-references.md`](../decisions/0107-the-detail-pages-reference-tables-keep-the-auto-layout-and-break-only-their-references.md)
  — the reference tables keep the auto layout and break only their references.
- [`decisions/0108-the-action-history-names-the-requester-under-the-request-time-to-fit-its-panel.md`](../decisions/0108-the-action-history-names-the-requester-under-the-request-time-to-fit-its-panel.md)
  — the action history names the requester under the request time, so it fits its panel.

## Not here

- Routes, the actions table, shared display and error behavior in [Web UI](web-ui.md).
- How update states, tag candidates, vulnerability values and resource values are computed in
  [Update detection](update-detection.md), [Vulnerabilities](vulnerabilities.md) and
  [Docker instances](docker-instances.md).
- Which pages exist and the shared states of every page in [Web UI](web-ui.md); how the vulnerability cell and the
  list columns look in [List pages](list-pages.md).
