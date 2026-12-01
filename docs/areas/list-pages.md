# List pages

## Scope

The layout and contents of the list pages, so far the Vulnerabilities page: its header, the severity overview, the
filters, the table, the expanded rows and the pager. Users rely on it to see how the active advisories are spread
over the severities and to find the ones that matter.

## Behavior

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
  advisory without a known severity only under `All`.
- Without any active advisory the page shows the empty panel `No active vulnerability findings have been recorded
  yet.` with no count and no bar. While loading it shows the table skeleton of the panel; a failed load shows the
  alert of [Web UI](web-ui.md#limits-and-errors).

### Table

- A row shows the expand button; the advisory identifier in semibold, as a link that opens in a new tab only when the
  reference is an absolute `http` or `https` address, with the title below it when there is one; the severity as a
  chip in the tone of the severity, with `CVSS {score}` (one decimal) below it when a score exists; the packages and
  the fixed versions joined with a comma, or `—`; the number of affected images and of running containers. An advisory
  without a known severity reads `Unknown` in the low tone. Rows carry no colored rail.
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
  `Next page`. A button that cannot move is disabled and keeps a muted icon and its border.
- A change of the filter text, the severity or the rows per page shows the first page. A page size the client sends
  that is not 25, 50 or 100 is ignored. The chosen size stays when the pager hides and returns.

### Layout

- Below 960 px each row is a card that keeps its expand button, and the filter field and the severity select each
  take the full width of the panel header. Long values, such as a package name or an image reference, wrap
  inside the card instead of widening it. From 960 px the field is 260 px and the select 150 px wide.

## Limits and errors

- Paging is done on the page, not by the table component: the table is given only the rows of the shown page.
- The page shows the error and empty states above and no other.

## Related decisions

- [`decisions/0084-the-vulnerabilities-page-pages-its-advisories-itself-and-draws-its-own-pager.md`](../decisions/0084-the-vulnerabilities-page-pages-its-advisories-itself-and-draws-its-own-pager.md)
  — the page keeps the page index and size and draws its own pager.

## Not here

- Routes, the actions table, shared display and error behavior in [Web UI](web-ui.md).
- How severities, CVSS scores and fix status are computed in [Vulnerabilities](vulnerabilities.md).
- The detail pages in [Detail pages](detail-pages.md); the other list pages join this area when they are converted.