# 0084: The Vulnerabilities page pages its advisories itself and draws its own pager

- **Status:** Accepted
- **Date:** 2026-12-01
- **Area:** List pages
- **Source:** Issue #457
- **Supersedes:** —

## Context

The flat refresh (#450) gives the Vulnerabilities page a pager with `Rows per page`, the range `1–25 of 31` (en dash)
and exactly two 44 × 44 px icon buttons named `Previous page` and `Next page` (#457). The page used MudBlazor's
`MudTablePager`, which in 9.14.0 documents the range format `{first_item}-{last_item} of {all_items}` (hyphen), has
first- and last-page buttons beside previous and next, and gives no documented way to name its buttons. MudTable's own
paging (`CurrentPage`, `RowsPerPage`) is documented as requiring a `MudTablePager` in `PagerContent`. A change of the
filter has to show the first page, which MudTable's paging does not promise.

## Options considered

1. **The page keeps the page index and size, hands MudTable only the rows of the current page and draws the pager
   itself** — texts, buttons and names are the page's own and testable; the first page after a filter change is the
   page's own rule. The paging arithmetic is new code, kept in one formatter other list pages can share.
2. **`MudTablePager` restyled** — a custom `InfoFormat` and `RowsPerPageString`, the first- and last-page buttons
   hidden by CSS — keeps MudBlazor's paging, but the buttons' accessible names and the reset to the first page rest on
   undocumented markup and behavior that a MudBlazor update can change.
3. **A custom pager inside `PagerContent` bound to MudTable's `CurrentPage` and `RowsPerPage`** — keeps MudTable's
   slicing, but relies on paging that is documented only together with `MudTablePager`.

## Decision

The Vulnerabilities page holds the page index and the page size, gives MudTable the rows of the current page only
and renders its own pager below the table; the range text and the last-page test come from one shared formatter in
`UI`. The resulting behavior is described in [List pages](../areas/list-pages.md).

## Consequences

- The page's pager no longer follows MudBlazor's pager; the vulnerability findings table of the detail pages uses it
  too ([0099](0099-the-vulnerability-findings-table-pages-with-the-vulnerabilities-pages-pager.md)).
- MudTable gets no `PagerContent` and renders every row it is given, as the Runtime Containers table already does.
- A page size the client sends that is not one of 25, 50 and 100 is ignored.