# Spec: Vulnerabilities page with a severity bar and without row rails

Source: Issue #457
Status: Approved by Lead

## Problem

On the Vulnerabilities page (`/vulnerabilities`) every advisory row has a colored rail on its left edge as well as the
severity chip in the row: the same information twice, in a style the flat refresh (#450) drops. The page gives no
overview of how the advisories are distributed over the severities, so a user has to page through the table or
filter four times to find out. The button that expands a row has no accessible name or state, so a screen reader
announces an unnamed button. The header still has an eyebrow label, and the panel repeats the page description.
The target layout, the column table and the texts are the issue's (#457, *Scope*); this spec links to them rather
than restating every pixel value.

## Scenarios

- S1: Given active advisories, when the user opens `/vulnerabilities`, then the page header shows `Vulnerabilities`
  with the description `Active advisories across all images, with the images and running containers each one
  affects.` (no eyebrow), followed by one panel. Its header shows, on the left, `Active advisories · {n}` (the
  ` · {n}` muted) and under it the severity bar with its legend, at most 360 px wide; on the right, the field
  `Filter` (placeholder `Advisory, title or package`, clearable) and the select `Severity` (`All`, `Critical`, `High`,
  `Medium`, `Low`), each with its label above. The panel has no description line under its title.
- S2: Given 31 active advisories, when the user types into `Filter` or picks a severity so that only 4 match, then the
  title reads `Active advisories · 4 of 31`, the table lists the 4, and the severity bar and its legend still show all
  31. When the filter is cleared the title reads `Active advisories · 31` again.
- S3: Given the table, then each row shows, without a colored rail: the expand button; the advisory identifier
  (semibold; a link that opens in a new tab when the reference is an absolute `http` or `https` address) with the
  title below it when there is one; the severity as a chip in the tone of its severity (an advisory without a known
  severity reads `Unknown`) with `CVSS 9.8` below it when a score exists; the packages and the fixed versions joined with a comma, or `—`; the number of affected images and
  of running containers.
- S4: Given a collapsed row, then its expand button shows a downward chevron and is announced as `Show affected
  images`, collapsed (`aria-expanded="false"`). When the user activates it, the row and a detail below it take the
  subtle surface background; the detail, indented to the start of the *Advisory* column, shows the label `Affected
  images` and one image reference per line, linked to the image's detail page when the image is an observed image
  and plain text otherwise. The button now shows an upward chevron and is announced as `Hide affected images`,
  expanded (`aria-expanded="true"`). Activating it again collapses the row.
- S5: Given more than 25 matching advisories, then the bottom of the panel shows, right-aligned below a hairline,
  `Rows per page` with a select (25, 50, 100), the range (`1–25 of 31`) and only the two buttons `Previous page` and
  `Next page`; a button that cannot move is disabled with a muted icon. Given 25 or fewer matches, no pager is shown.
- S6: Given a window narrower than 960 px, then each row is a card in which the expand button can still be reached,
  and the filter field and the severity select each take the full width of the panel header.
- S7: While the advisories load, the page shows the table skeleton of the panel `Active advisories`.

## Errors and edge cases

- E1: The filter matches no advisory: the table shows `No advisories match the current filter.`, the title reads
  `Active advisories · 0 of {n}`, the bar still shows all advisories, and no pager is shown.
- E2: An advisory has no known severity (`NotSet`): the bar counts it as low, as the shared severity bar does
  ([Web UI](../../docs/areas/web-ui.md), *Shared display*), its chip reads `Unknown` in the low tone (as on the
  runtime container list), and, as today, the severity select lists it only under `All` — so the bar's low count may
  exceed what `Low` lists.
- E3: No active advisory at all: the page shows today's empty panel `No active vulnerability findings have been
  recorded yet.` with no count and no bar.
- E4: Loading fails: the page shows today's error alert in place of the skeleton.
- E5: A filter is set but hides nothing (every advisory matches): the title reads `Active advisories · {n}`, not
  `{n} of {n}`.
- E6: An expanded row that a filter hides stays expanded when it shows again, as today.
- E7: A user on a later page changes the filter text, the severity or the rows per page: the table lists the matching
  advisories from their first page, never an empty page beside a match count above 0.

## Non-functional requirements

- N1: The page has no horizontal overflow at window widths of 390, 768 and 1280 px.
- N2: The expand button and the pager buttons are 44 × 44 px; the filter field and the severity select are at least
  44 px high.
- N3: The page keeps its persistent component state: the prerendered advisories are reused by the interactive render
  without a second load.

## Acceptance criteria

- AC1: The page shows the shared page header with the title and description of S1 and no eyebrow, and one panel
  `Active advisories` without a description line whose header holds the count, the severity bar with its legend, the
  labelled `Filter` field with its placeholder and the `Severity` select with its five options (S1, S6).
- AC2: The panel title reads `Active advisories · {all}` when no advisory is hidden and `Active advisories ·
  {matching} of {all}` when the filter or the severity select hides at least one (S2, E1, E5).
- AC3: The severity bar shows the distribution of all active advisories regardless of the filter, an advisory without
  a known severity counted as low (S2, E1, E2).
- AC4: No table row carries a severity rail class, `app.css` has no `.dug-rail-*` rule, and each row shows the cells of
  S3 with the severity as a chip in its severity's tone, `Unknown` in the low tone for an advisory without a known
  severity (S3, E2).
- AC5: The expand button carries `aria-label` `Show affected images` and `aria-expanded="false"` when collapsed and
  `Hide affected images` and `aria-expanded="true"` when expanded; an expanded row and its detail have the subtle
  background, and the detail shows the label `Affected images` with each observed image linked to its detail page and
  every other image as plain text (S4, E6).
- AC6: The advisories listed, their order, the free-text and severity filter rules, the page sizes, the advisory link
  rule, the empty-filter text, the empty and error states and the persistent component state behave as before (S2,
  S3, E1, E3, E4, N3).
- AC7: The pager is shown only when more than 25 advisories match, with `Rows per page`, the range and only the two
  buttons labelled `Previous page` and `Next page`, disabled on the first and the last page; a change of the filter
  text, the severity or the rows per page shows the first page (S5, E1, E7).
- AC8: Below 960 px the rows are cards with a reachable expand button and the filter and select take the full width,
  the expand and pager buttons are 44 × 44 px and the fields at least 44 px high (stylesheet and render tests); at 390,
  768 and 1280 px the page has no horizontal overflow (checked by hand in a browser) (S6, N1, N2).
- AC9: The area documents describe the page's severity overview (one advisory counted once, at its highest
  severity, regardless of the filter), the count in the panel title, the pager and the expand button's accessible
  name (S1–S5, E7).

## Out of scope

- A deep link that opens the page with a filter set.
- Sorting by clicking a column head.
- The header navigation of the target image (#454).
- Changing which severities the severity select offers or how it matches an advisory without a known severity (E2).
- S7's skeleton needs no criterion: the page already shows `TableSkeleton` for `Active advisories` while loading.

## Open questions

- Does the issue's "including those of the mobile card layout" name rail rules that exist? Answered: no — `app.css`
  has exactly four `.dug-rail-*` rules (critical, high, medium, low), none in a media query; `Vulnerabilities.razor.cs`
  is their only user (`GetSeverityRailClass`), and `VulnerabilitiesTests` asserts `dug-rail-critical`.
- Does today's page link only `http`/`https` references, as the issue says "as today"? Answered: yes — the view
  service passes the reference through `VulnerabilityViewMapper.SanitizeHttpUrl`, which returns null for anything but
  an absolute `http` or `https` address, and the page links only a non-blank reference.
- Which severity texts can an advisory carry? Answered: the highest `VulnerabilitySeverity` of its findings as text —
  `Critical`, `High`, `Medium`, `Low` or `NotSet`; `NotSet` is the "other" severity of AC3 and E2.
- Does a severity summary for all advisories exist? Answered: no — the dashboard's summary counts only advisories of
  running containers; the page's bar counts the page's own advisory list (a plan decision how).
- Are the pager texts MudBlazor's defaults? Answered: no — `MudTablePager` 9.14.0 documents the range format
  `{first_item}-{last_item} of {all_items}` (hyphen) and has first- and last-page buttons; the page draws its own pager
  (plan, *Approach*), so the texts and the two buttons are the page's own.
- Which text does the chip of an advisory without a known severity show? Answered: `Unknown` (Challenge 1).

## Area documents

- `docs/areas/web-ui.md` is at 4,994 of its 5,000 words, so the page's layout goes into a new area document
  `docs/areas/list-pages.md` (*List pages*: the layout and contents of the list pages, so far the Vulnerabilities
  page — panel header with count and severity bar, filters, columns, expandable rows, pager), beside *Detail pages*.
  The Vulnerabilities bullet of *Pages and routes* (filters, page sizes, link rule) moves there; the `/vulnerabilities`
  route row stays in *Web UI*, adds the severity overview and links to *List pages*.
- `docs/areas/list-pages.md` states the count `{n}` / `{matching} of {all}`, the bar of all advisories (one per
  advisory at its highest severity, unknown as low, regardless of the filter), the `Unknown` chip, the expand
  button's names, the detail's linking rule and the pager (shown above 25 matches, first page after a filter or size
  change).

## Challenge

Devil's Advocate, mode `spec`: 0 major, 6 minor objections.

1. *Chip text for `NotSet` unspecified.* Accepted: the chip reads `Unknown` in the low tone, as the runtime container
   list and `VulnerabilitySeverityChips` already show it; S3, E2 and AC4 say so. The severity filter still compares the
   stored text, so such an advisory stays under `All` only (E2).
2. *`SectionPanel` cannot render the count and the bar in its header.* Accepted: the plan extends `SectionPanel` with
   two optional fragments beside and below the title; a panel that sets neither renders exactly as before (a
   `SectionPanelTests` case pins it). The `h2` holds `Active advisories` only; the count stands beside it, outside the
   heading, so the heading keeps a stable name.
3. *The pager may show first- and last-page buttons.* Accepted: `MudTablePager` 9.14.0 has `FirstIcon` and `LastIcon`
   and a hyphen range format; the page draws its own pager, and S5 and AC7 now say "only the two buttons".
4. *Filtering while on a later page.* Accepted as E7 and in AC7: a change of the filter text, the severity or the rows
   per page shows the first page. The page keeps the page index itself, so the behavior does not rest on MudTable.
5. *AC8 needs a browser.* Accepted: AC8 is split into the parts a stylesheet or render test checks and the overflow at
   390, 768 and 1280 px, which the Product Manager checks by hand on a local run of the branch head (plan, *Tests per
   criterion*).
6. *Dead helper and AC9 wording.* Accepted: `VulnerabilityDisplayFormatter.GetSeverityColor` and its test are removed
   (plan); AC9 says the bar counts one advisory once, at its highest severity.