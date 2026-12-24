# List pages

## Scope

The layout and contents of the list pages My Images, Observed Images, Base Images, Docker Instances, Scan History and
Vulnerabilities: header, panels, columns and cell variants, the registration form, the memory meter, the single-instance
panel, the shared vulnerability cell and the cards up to 960 px. Runtime Containers uses the shared cell too and has
the pin marker. Users
rely on them to see what is running, what was scanned and what needs attention.

## Behavior

### All list pages

- Each page shows the page header with its title and one sentence, without an eyebrow, then one panel per list with
  its title and a muted meta text on the right, and no description line. The table fills its panel to the edges.
  Column heads are sentence case. Names that lead to a detail page are semibold links.
- Every scan status is a dot with its status text in the shared tone (`Succeeded` green, `Partial` orange, `Failed`
  red, `Running` blue); any other status, such as `NotScanned`, is neutral. Every other state is a chip.
- While a page loads, its panel shows the table skeleton with the panel title. A list without items shows its empty-state
  text in a panel, with no meta text and no table. A failed first load shows the alert of
  [Web UI](web-ui.md#limits-and-errors) in place of the skeleton.
- A count in a meta text is singular for one (`1 image`, `1 container`).

### Runtime Containers

- The *Update* column holds the update status chip, then the chip `Pinned` (info tone) when the container's
  [pin](update-detection.md#pinned-tag) belongs to the repository of its current image, whatever the latest scan found,
  then the available version when one is known.

### My Images

- Header `My Images`: `Own images discovered from the configured Docker Hub account; running ones come first.`. The panel
  title is the configured Docker Hub user name, trimmed, or `Images from Docker account` without one, also on the
  skeleton. The meta reads `{n} images · {r} running`, where `r` counts the images with at least one running container.
- Columns: *Name* (link to the image, the description muted below it when there is one), *Image* (the reference),
  [*Status*](#status-column), *Latest
  scan* (indicator, the scan message muted below it when there is one), *Running* (`{n} containers`, `1 container`, or
  muted `Not running`), *Base runtime* (the alert summary in semibold high-severity text, or muted `No runtime
  warning`) and *Vulnerabilities* ([shared cell](#vulnerability-cell)).
- With ignored images, also when the list is empty, a collapsed section `Ignored repositories ({n})` follows with the
  columns *Name*, *Repository* (`registry/repository`), *Ignored* (the time in UTC) and *Action* (*Restore*), ordered
  by name.

### Observed Images

- Header `Observed Images`: `Manually tracked images. Register a registry reference to scan it right away.`.
- The panel `Register image` shows a label above each of the fields `Name`, `Image reference` (placeholder
  `registry/repository:tag`) and `Description` (with a muted `(optional)` on the label's line), and the primary button `Register and scan`
  in one row from 960 px, in the proportions 1 : 2 : 2 : auto. Each label is tied to its input. The button is offset by
  the label height, so a validation message under a field lengthens only that field. Below 960 px the fields stack,
  below 600 px the button takes the full width. The formats hint stands muted below the row. Validation, the busy
  button, the error alert with its `Open own image` link and the move to the new image's page are described in
  [Web UI](web-ui.md#actions).
- The panel `Manual images` has the meta `{n} images`. Its columns are *Name*, *Image*, *Status* and *Latest scan*
  as on My Images, *Updates* (the number of active update findings in medium weight, or `—`), *Base runtime* (the hint summary
  muted, or `—`) and *Vulnerabilities* (shared cell). An empty list or a failed load shows its text (without a frame of its own)
  or alert inside this panel, and the form stays usable.

### Status column

- The cell holds the chip `Enabled` (green), `Disabled` (neutral) or `Missing from account` (orange) and below it the
  buttons: *Disable* on an enabled row, else *Enable*, and *Delete* in the error color; they wrap in one row and are
  announced with the image name (`Disable web`). Ignored images are not listed.
- *Delete* asks first in a dialog titled `Delete image?` with `Delete` and `Cancel`: for a manual image `Delete
  '<name>'? Its scan history stays, findings are deactivated. This cannot be undone.`, for an own image `Delete
  '<name>'? It will be ignored by the Docker Hub account discovery until you restore it.` Without the confirmation
  nothing runs; a confirmed delete runs also when the list was reloaded while the dialog was open.
- *Disable* shows the snackbar `'<name>' is disabled and will no longer be scanned`. Names are rendered as text.
- While an action runs, all state buttons of the page, and on Observed Images the registration button, are disabled.
- A failure shows `<Disabling|Enabling|Deleting|Restoring> the image failed: <fixed reason>` in an error alert above
  the panels (on Observed Images the registration form's alert, without the `Open own image` link), and the data is
  reloaded. A failed reload keeps that message; after a successful action it shows the page's load message instead
  ([Web UI](web-ui.md#limits-and-errors)).

### Base Images

- Header `Base Images`: `Base images shared by two or more enabled images or containers, with the images built on
  them, the containers that run them and their vulnerability status.`; the browser tab reads `Base Images`. The panel
  `Base image overview` has the meta `{n} base images`.
- Columns: *Base image* (semibold), *Parent images* (one plain reference per line, no links, or muted `No parent image
  recorded`), *Runtime containers* (one link per line to the container's page with the instance name muted beside it,
  or muted `No linked container`), *Observed images* (the count) and *Vulnerabilities*: the chips of the shared cell,
  below them the muted line `{count} active · {source}` and the assessment message when there is one. This cell has no
  rescan button and no per-severity counts.

### Docker Instances

- Header `Docker Instances`: `Configured Docker endpoints with their connection, latest runtime scan and current
  resource usage.`. The panel `Configured instances` has the meta `{n} instances · {c} containers`, `c` being the sum of
  the instances' container counts.
- Columns: *Name* (link), *Endpoint* (masked as in [Web UI](web-ui.md), 13 px monospace, breaks anywhere), *Connection*,
  *Latest scan* (indicator, the completion time in UTC muted below it; none for an instance never scanned), *CPU*,
  *Memory*, *Network* (each rate on one line; the two rates break at the separator when the column is too narrow for both) and *Containers*.
- *Memory* shows the value, and below it a meter 6 px high and at most 140 px wide announced as `{p} percent of host
  memory`, only when the usage and a host memory total above 0 are known. `p` is the share rounded to a whole percent,
  half away from zero; above 100 the bar is full and `p` stays real. Without a total the cell shows the bytes alone, and
  `n/a` without usage.
- With exactly one instance whose detail has loaded, a panel above the table has the instance name as title and its
  endpoint as meta, and shows the cells `CPU`, `Memory` and `Network` with their current value and history chart; the
  table then hides those three columns; the cells are laid out as on the
  [detail pages](detail-pages.md#layout). Without stored history the cells show no chart and the text `No resource
  history is currently stored for this Docker instance.` stands below them.

### Scan History

- Header `Scan History`: `Image, runtime container and vulnerability scan runs with trigger, target and outcome.`. The
  panel `Latest 20 runs` has as meta the counts above 0 of the listed runs in the order succeeded, running, pending,
  partial, failed, joined by ` · ` (`17 succeeded · 1 running · 1 partial · 1 failed`); runs with another status are not
  counted.
- Columns: *Type*, *Status* (indicator), *Trigger* (muted), *Target*, *Started* (muted, tabular figures) and *Error*:
  the stored message, red for a `Failed` run and muted otherwise.
- While vulnerability scanning is enabled the header holds the primary button `Refresh vulnerabilities` (`Refreshing
  vulnerabilities...` while busy), with `Next scheduled vulnerability refresh: {value}` in 13 px muted text to its left
  when scanning is scheduled. A failed refresh shows an error alert between header and panel.

### Vulnerability cell

- One component serves Runtime Containers, My Images and Observed Images. With active findings it shows a chip of the
  highest active severity, beside it a chip of the status when that is not `Findings detected`, and below the line
  `{count} active · {n} critical, …` in the order critical, high, medium, low, unknown (`Unknown` is in the low tone).
  Without active findings only the status chip shows, in the tone of its status.
- Then follow `Checked {UTC time}` or `Never scanned`, the rescan error when there is one, and the chip `Base images
  affected` with its summary when base images have active findings. The rescan icon button stands on the right.
- The stored assessment message is not shown in this cell; the detail pages show it.

### Vulnerabilities page header and panel

- The page header shows the title `Vulnerabilities` and the description `Active advisories across all images, with the
  images and running containers each one affects.`, without an eyebrow. One panel `Active advisories` follows; it has
  no description line.
- The panel title is followed by a muted count: `{n}` for the number of advisories, or `{matching} of {all}` while a
  filter hides some of them. A filter that hides nothing shows `{n}`.
- Under the title the severity bar and its legend show every active advisory once, at its highest severity; an
  advisory without a known severity counts as low. The bar is at most 360 px wide and does not follow the filters.
- On the right of the panel header stand the field `Filter` (placeholder `Advisory, title or package`, clearable) and
  the select `Severity` (`All`, `Critical`, `High`, `Medium`, `Low`), each with its label above. The filter field
  matches the advisory identifier, the title and the packages, case-insensitively. The severity select lists an
  advisory under the option the bar counts it in: one without a known severity is listed under `Low`, so each legend
  count is what its option lists.
- Without any active advisory the page shows the empty panel `No active vulnerability findings have been recorded
  yet.` with no count and no bar. While loading it shows the table skeleton of the panel; a failed load shows the
  alert of [Web UI](web-ui.md#limits-and-errors).

### Table

- A row shows the expand button; the advisory identifier in semibold, as a link that opens in a new tab only when the
  reference is an absolute `http` or `https` address, with the title below it when there is one; the severity as a
  chip in the tone of the severity, with `CVSS {score}` (one decimal) below it when a score exists; the packages and
  the fixed versions joined with a comma, or `—`; the number of affected images and of running containers. An advisory
  without a known severity reads `Unknown` in the low tone. One row stands for all active findings whose identifiers
  differ only in letter case: it shows the identifier of its highest-severity (then highest-score) finding and the
  values of all of them. Rows carry no colored rail.
- The expand button shows a downward chevron and is announced as `Show affected images` with `aria-expanded` false.
  Activated, the row and a detail below it take the subtle surface background; the detail, indented to the start of the
  *Advisory* column, shows the label `Affected images` and one image reference per line, linked to the image's detail
  page when the image is an observed image and plain text otherwise. The button then shows an upward chevron and is
  announced as `Hide affected images` with `aria-expanded` true. A row that a filter hides stays expanded when it shows
  again.
- A filter without a match shows `No advisories match the current filter.`, a count `0 of {all}` and no pager.

### Paging

- The pager shows only when more than 25 advisories match. It stands right-aligned below a hairline: `Rows per page`
  with a select (25, 50, 100), the range (`1–25 of 31`, with an en dash) and the two buttons `Previous page` and
  `Next page`. A button that cannot move is
  announced as unavailable, does nothing when activated and keeps the focus, with a muted icon and its border. The
  range is announced politely when it changes, and the select shows the shared focus outline.
- A change of the filter text, the severity or the rows per page shows the first page. A page size the client sends
  that is not 25, 50 or 100 is ignored. The chosen size stays when the pager hides and returns.
- The vulnerability findings table of the [detail pages](detail-pages.md#vulnerability-findings-table) uses the same
  pager.

### Layout

- Up to 960 px each row of every list is a card with a label before each value; the label stands at the card's
  start edge and a one-line value at its end, while multi-line cells (name, scan, base runtime, vulnerabilities,
  parent images, containers, memory; on Runtime Containers the container and update cells) stack their lines under
  the label, starting at the same edge, and the rescan control of the
  vulnerability cell takes the full width of its card. On Runtime Containers a resource sparkline is at most 96 px
  wide in the table; in a card it fills the room beside its value, and where less than 96 px remain it takes its own
  line at the card's width. On Vulnerabilities the card keeps its expand button, and below
  960 px the filter field and the severity select each take the full width of the panel header. Above 960 px the
  tables of My Images, Observed Images, Base Images, Docker Instances and Scan History are fixed-layout and never
  wider than their panel, with the columns in fixed shares; from 960 px the Vulnerabilities field is 260 px and the
  select 150 px wide.
- The shares, in column order, are: My Images 13 / 17 / 12.5 / 13 / 10 / 9 / 25.5 %; Observed Images 13 / 18 / 12.5 /
  13 / 8 / 10 / 25.5 %; Base Images 19 / 28.2 / 23.7 / 11.1 / 18 %; Docker Instances 10 / 13.5 / 12.5 / 14 / 10 / 10 / 18 / 12 %
  (single instance 18 / 30 / 14 / 22 / 16 %); Scan History 18 / 14 / 11.5 / 16.5 / 13 / 27 %. Every column is at
  least as wide as its head's longest word and its longest fixed value at a 961 px window, outer padding included, so
  the shares differ from the proportions of #458 on all five tables. Between 960.02 and 1199.98 px the inner cell
  padding of My Images and Observed Images is 8 px.
- Long values, such as a package name, an image reference with a digest, a stored error or an endpoint, break anywhere
  and wrap inside their cell or card instead of widening the page. Heads and values of these tables break anywhere at every width instead of overlapping
  the next cell; only chips and each Docker Instances network rate stay on one line, except the status chip of the two image lists,
  which may wrap at its spaces.

## Limits and errors

- Paging is done on the page, not by the table component: the table is given only the rows of the shown page.
- The page shows the error and empty states above and no other.

## Related decisions

- [`decisions/0110-the-image-lists-hold-the-status-and-its-actions-in-one-column-and-narrow-the-cell-padding-below-1200-px.md`](../decisions/0110-the-image-lists-hold-the-status-and-its-actions-in-one-column-and-narrow-the-cell-padding-below-1200-px.md)
  — one status column holds the chip and its actions, with narrower padding below 1200 px.
- [`decisions/0088-list-table-columns-are-sized-for-their-longest-fixed-value-at-a-961-px-window.md`](../decisions/0088-list-table-columns-are-sized-for-their-longest-fixed-value-at-a-961-px-window.md)
  — the column shares follow the longest head word and fixed value, not #458's proportions.
- [`decisions/0082-the-runtime-container-list-names-the-highest-active-severity-and-keeps-a-failed-checks-status-beside-it.md`](../decisions/0082-the-runtime-container-list-names-the-highest-active-severity-and-keeps-a-failed-checks-status-beside-it.md)
  — the shared cell names the highest active severity and keeps a failed check's status beside it.
- [`decisions/0084-the-vulnerabilities-page-pages-its-advisories-itself-and-draws-its-own-pager.md`](../decisions/0084-the-vulnerabilities-page-pages-its-advisories-itself-and-draws-its-own-pager.md)
  — the page keeps the page index and size and draws its own pager.
- [`decisions/0091-the-pagers-end-buttons-are-marked-unavailable-and-keep-the-focus.md`](../decisions/0091-the-pagers-end-buttons-are-marked-unavailable-and-keep-the-focus.md)
  — the end buttons are marked unavailable instead of disabled, so they keep the focus.
- [`decisions/0099-the-vulnerability-findings-table-pages-with-the-vulnerabilities-pages-pager.md`](../decisions/0099-the-vulnerability-findings-table-pages-with-the-vulnerabilities-pages-pager.md)
  — the detail pages' findings table uses this pager.
- [`decisions/0098-the-low-severity-filter-lists-advisories-without-a-known-severity-as-the-bar-counts-them.md`](../decisions/0098-the-low-severity-filter-lists-advisories-without-a-known-severity-as-the-bar-counts-them.md)
  — the severity select lists an advisory without a known severity under `Low`, as the bar counts it.

## Not here

- Routes, the actions table, shared display and error behavior in [Web UI](web-ui.md).
- How severities, CVSS scores and fix status are computed in [Vulnerabilities](vulnerabilities.md).
- The detail pages in [Detail pages](detail-pages.md).