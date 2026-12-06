# 0091: The pager's end buttons are marked unavailable and keep the focus

- **Status:** Proposed
- **Date:** 2026-12-06
- **Area:** List pages
- **Source:** Issue #637
- **Supersedes:** —

## Context

The Vulnerabilities page draws its own pager ([0084](0084-the-vulnerabilities-page-pages-its-advisories-itself-and-draws-its-own-pager.md)).
Its `Previous page` and `Next page` buttons were disabled on the first and the last page. Pressing `Next page` onto the
last page disabled the focused button in the same render, and browsers then move the focus to the document body: a
keyboard user loses their place (#637). The page's paging handlers already do nothing at the ends.

## Options considered

1. **Mark the button that cannot move as unavailable (`aria-disabled`) instead of disabling it (chosen)** — the focus
   stays on the button the user pressed, screen readers still announce it as unavailable, a repeated press is
   harmless because the handlers already ignore it; no script. The button stays in the tab order and receives clicks,
   so its muted look comes from the attribute instead of `:disabled`.
2. **Keep `disabled` and move the focus to the other pager button** — the disabled state stays native, but it needs a
   focus call after the render, the focus jumps to a control the user did not press, and paging from the last page
   back to the first moves it twice.
3. **Keep `disabled` as it was** — loses the focus, the defect itself.

## Decision

A pager button that cannot move carries `aria-disabled="true"` and is not disabled; activating it changes nothing. The
resulting behavior is described in [List pages](../areas/list-pages.md#paging).

## Consequences

- The stylesheet styles the unavailable pager button by its `aria-disabled` attribute, not by `:disabled`.
- A pager another list page gets later follows the same rule, or this record is revisited.